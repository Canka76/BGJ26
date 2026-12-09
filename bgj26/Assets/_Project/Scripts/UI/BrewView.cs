using System;
using System.Collections.Generic;
using BGJ26.Potion;
using BGJ26.Story;
using UnityEngine;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// Button-driven brewing panel. Built entirely in code via UiFactory.
    /// Call Setup(brew, runtime) each time the brewing phase is entered.
    /// </summary>
    public sealed class BrewView : MonoBehaviour
    {
        private const float PanelHalfSize = 100f; // half-size of radar square in pixels

        private BrewController _brew;
        private DialogueRuntime _runtime;

        // Radar
        private RectTransform _cursorKnob;
        private readonly List<RectTransform> _emotionKnobs = new List<RectTransform>();

        // Readout labels
        private Text _tempLabel;
        private Text _flawLabel;

        // Debug emotion list holder (rebuilt on Setup)
        private Transform _debugRow;

        // Track subscription to avoid leaks
        private Action _changedHandler;
        private Canvas _canvas;


        private void Awake()
        {
            _canvas = UiFactory.CreateCanvas("BrewCanvas", new Vector2(1920f, 1080f));
            _canvas.sortingOrder = 20;
            _canvas.transform.SetParent(transform, false);
            var root = _canvas.transform;

            var main = UiFactory.CreateVLayout(root, "BrewMain", 8f);
            var mrt = main.GetComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0f, 0f);
            mrt.anchorMax = new Vector2(1f, 1f);
            mrt.offsetMin = new Vector2(16f, 16f);
            mrt.offsetMax = new Vector2(-16f, -16f);

            var mainT = main.transform;

            // --- Radar ---
            var radarPanel = UiFactory.CreateImage(mainT, "Radar",
                UiFactory.GetKnobSprite(),
                new Color(0.15f, 0.15f, 0.15f, 1f),
                new Vector2(PanelHalfSize * 2f, PanelHalfSize * 2f));
            radarPanel.type = Image.Type.Sliced;

            // Cursor knob (created once; emotion knobs created per Setup)
            _cursorKnob = CreateKnob(radarPanel.transform, "Cursor", Color.white, 20f);

            // --- Herb buttons ---
            var herbRow = UiFactory.CreateHLayout(mainT, "HerbRow", 6f);

            // Herb buttons added in Setup since they depend on Config
            // But Config is available after Awake if BrewController is on same GO.
            // We defer herb/grind setup to Setup() since Config may not be ready here.

            // Grind selector row (labels fixed)
            var grindRow = UiFactory.CreateHLayout(mainT, "GrindRow", 4f);
            // Actual grind buttons need Config.tuning values → built in Setup

            // Temperature row
            var tempRow = UiFactory.CreateHLayout(mainT, "TempRow", 4f);
            // Temp buttons also deferred

            // Readout
            _tempLabel = UiFactory.CreateLabel(mainT, "TempLabel", "", 15);
            _flawLabel = UiFactory.CreateLabel(mainT, "FlawLabel", "", 15);
            _flawLabel.color = new Color(1f, 0.4f, 0.2f, 1f);

            // Serve / Reset row
            var serveRow = UiFactory.CreateHLayout(mainT, "ServeRow", 8f);
            var serveBtn = UiFactory.CreateButton(serveRow.transform, "Serve", "Servis Et", 15);
            serveBtn.onClick.AddListener(() =>
            {
                if (_brew != null && _runtime != null)
                    _brew.Serve(_runtime.CurrentTargetEmotions);
            });
            var resetBtn = UiFactory.CreateButton(serveRow.transform, "Reset", "Kükürt At", 15);
            resetBtn.onClick.AddListener(() => _brew?.ResetCauldron());

            // Debug row (rebuilt in Setup)
            _debugRow = UiFactory.CreateHLayout(mainT, "DebugRow", 4f).transform;
            UiFactory.CreateLabel(_debugRow, "DebugLabel", "DEBUG", 13);

            // Store layout containers for later use in Setup
            _herbRowTransform  = herbRow.transform;
            _grindRowTransform = grindRow.transform;
            _tempRowTransform  = tempRow.transform;
            _radarTransform    = radarPanel.transform;
        }

        // References set in Awake, used in Setup
        private Transform _herbRowTransform;
        private Transform _grindRowTransform;
        private Transform _tempRowTransform;
        private Transform _radarTransform;

        /// <summary>
        /// Wires this view to a BrewController and DialogueRuntime for the current brew node.
        /// Rebuilds dynamic widgets (emotion knobs, herb/grind/temp buttons, debug row).
        /// </summary>
        public void Setup(BrewController brew, DialogueRuntime runtime)
        {
            // Unsubscribe old handler
            if (_brew != null && _changedHandler != null)
                _brew.Changed -= _changedHandler;

            _brew    = brew;
            _runtime = runtime;

            var config = brew.Config;
            var tuning = config.tuning;

            // Rebuild herb buttons
            ClearChildren(_herbRowTransform);
            foreach (var herb in config.herbs)
            {
                string id = herb.id;
                Color color = ParseHex(herb.colorHex);
                var btn = UiFactory.CreateButton(_herbRowTransform, "Herb_" + id, herb.displayName, 13);
                btn.GetComponent<Image>().color = color;
                btn.onClick.AddListener(() => _brew.Drop(id));
            }

            // Rebuild grind buttons
            ClearChildren(_grindRowTransform);
            AddGrindButton("İnce 0.5x",  tuning.grindFine);
            AddGrindButton("Orta 1.0x",  tuning.grindMedium);
            AddGrindButton("Toz 2.0x",   tuning.grindPowder);

            // Rebuild temp buttons
            ClearChildren(_tempRowTransform);
            var heatBtn = UiFactory.CreateButton(_tempRowTransform, "HeatUp", "+10°C", 13);
            heatBtn.onClick.AddListener(() => _brew.Heat(10f));
            var coolBtn = UiFactory.CreateButton(_tempRowTransform, "HeatDown", "-10°C", 13);
            coolBtn.onClick.AddListener(() => _brew.Heat(-10f));

            // Rebuild emotion knobs on radar
            foreach (var knob in _emotionKnobs)
                if (knob != null) Destroy(knob.gameObject);
            _emotionKnobs.Clear();

            string[] targets = runtime.CurrentTargetEmotions;
            foreach (string eid in targets)
            {
                var node = config.Emotion(eid);
                if (node == null) continue;

                float px = PanelHalfSize / tuning.mapRadius;
                float size = node.radius * 2f * px;
                var knob = CreateKnob(_radarTransform, "Emotion_" + eid, new Color(0.3f, 0.7f, 1f, 0.7f), size);
                knob.anchoredPosition = node.Centre * px;
                // Label
                var labelGo = new GameObject("EmotionLabel");
                labelGo.transform.SetParent(knob, false);
                var lrt = labelGo.AddComponent<RectTransform>();
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = Vector2.zero;
                lrt.offsetMax = Vector2.zero;
                var ltxt = labelGo.AddComponent<Text>();
                ltxt.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                ltxt.fontSize  = 10;
                ltxt.text      = node.displayName;
                ltxt.color     = Color.white;
                ltxt.alignment = TextAnchor.MiddleCenter;
                ltxt.raycastTarget = false;
                _emotionKnobs.Add(knob);
            }

            // Rebuild debug row
            ClearChildren(_debugRow);
            UiFactory.CreateLabel(_debugRow, "DebugLabel", "DEBUG", 12);
            foreach (string eid in targets)
            {
                var node = config.Emotion(eid);
                if (node == null) continue;
                string capturedId = eid;
                Vector2 centre = node.Centre;
                string dispName = node.displayName;

                var forceBtn = UiFactory.CreateButton(_debugRow, "Force_" + eid,
                    $"→ {dispName} (tam isabet)", 11);
                forceBtn.onClick.AddListener(() =>
                    _brew.ForceResult(new BrewResult(capturedId, 1f, BrewFlaw.None)));

                var teleBtn = UiFactory.CreateButton(_debugRow, "Tele_" + eid,
                    $"→ Işınla ({dispName})", 11);
                teleBtn.onClick.AddListener(() =>
                {
                    _brew.Sim.SetPositionForTest(centre);
                    UpdateReadout();
                    UpdateCursorKnob();
                });
            }
            var missBtn = UiFactory.CreateButton(_debugRow, "ForceMiss", "→ Iskala", 11);
            missBtn.onClick.AddListener(() =>
                _brew.ForceResult(new BrewResult(string.Empty, 0f, BrewFlaw.None)));

            // Wire Changed event
            _changedHandler = OnChanged;
            _brew.Changed += _changedHandler;

            // Initial render
            OnChanged();
        }

        private void AddGrindButton(string label, float value)
        {
            var btn = UiFactory.CreateButton(_grindRowTransform, "Grind_" + label, label, 13);
            btn.onClick.AddListener(() => { if (_brew != null) _brew.CurrentGrind = value; });
        }

        private void OnChanged()
        {
            UpdateReadout();
            UpdateCursorKnob();
        }

        private void UpdateReadout()
        {
            if (_brew == null) return;
            var sim = _brew.Sim;
            _tempLabel.text = $"Sıcaklık: {sim.Temperature:F0}°C · Yarıçap: {sim.CursorRadius:F2} · Hareket: {sim.Mobility:F2}";
            _flawLabel.text = sim.CurrentFlaw switch
            {
                BrewFlaw.Overheated   => "Aşırı kaynama",
                BrewFlaw.Crystallized => "Kristalleşme",
                _                     => string.Empty
            };
        }

        private void UpdateCursorKnob()
        {
            if (_brew == null || _cursorKnob == null) return;
            var sim    = _brew.Sim;
            var tuning = _brew.Config.tuning;
            float px   = PanelHalfSize / tuning.mapRadius;
            float size = sim.CursorRadius * 2f * px;
            _cursorKnob.sizeDelta       = new Vector2(size, size);
            _cursorKnob.anchoredPosition = sim.Position * px;
        }

        public void Show() => _canvas.gameObject.SetActive(true);
        public void Hide() => _canvas.gameObject.SetActive(false);

        private static RectTransform CreateKnob(Transform parent, string name, Color color, float size)
        {
            var img = UiFactory.CreateImage(parent, name,
                UiFactory.GetKnobSprite(), color, new Vector2(size, size));
            var rt = img.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot     = new Vector2(0.5f, 0.5f);
            return rt;
        }

        private static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
                Destroy(t.GetChild(i).gameObject);
        }

        private static Color ParseHex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.white;
            if (ColorUtility.TryParseHtmlString(hex, out var c)) return c;
            return Color.white;
        }
    }
}
