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
        private const float PanelHalfSize        = 100f; // radar half-size in px
        private const float MortarSize           = 80f;  // brown swirl widget
        private const float FlameWidth           = 50f;  // orange heat widget
        private const float FlameHeight          = 80f;
        private const float GrindDegreesFullTurn = 1080f;
        private const float DegreesPerPixel      = 0.25f;

        private BrewController _brew;
        private DialogueRuntime _runtime;

        // Radar
        private RectTransform _cursorKnob;
        private readonly List<RectTransform> _emotionKnobs = new List<RectTransform>();

        // Gesture components
        private DragGesture  _stirGesture;
        private DragGesture  _heatGesture;
        private SwirlGesture _grindGesture;
        private float        _grindProgress;

        // Readout labels
        private Text _tempLabel;
        private Text _flawLabel;
        private Text _grindLabel;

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

            // ── Left panel: cauldron, herbs, serve/reset ──────────────────────
            var left = UiFactory.CreateVLayout(root, "LeftPanel", 8f);
            left.childControlHeight = true;  // VLG sets child heights from LE.preferredHeight
            left.childControlWidth  = false; // labels stretch to fill width via their anchors
            var leftRt = left.GetComponent<RectTransform>();
            leftRt.anchorMin        = new Vector2(0f, 0f);
            leftRt.anchorMax        = new Vector2(0f, 1f);
            leftRt.pivot            = new Vector2(0f, 0.5f);
            leftRt.anchoredPosition = new Vector2(16f, 0f);
            leftRt.sizeDelta        = new Vector2(220f, -32f);
            var leftT = left.transform;

            var radarHint = UiFactory.CreateLabel(leftT, "RadarHint",
                "▶ Çömlek — içine sürükle: karıştır", 13);
            radarHint.color = new Color(0.9f, 0.9f, 0.9f, 1f);
            LE(radarHint.gameObject, 220, 18);

            var radarPanel = UiFactory.CreateImage(leftT, "Radar",
                UiFactory.GetKnobSprite(),
                new Color(0.15f, 0.15f, 0.15f, 1f),
                new Vector2(PanelHalfSize * 2f, PanelHalfSize * 2f));
            radarPanel.type = Image.Type.Sliced;
            LE(radarPanel.gameObject, PanelHalfSize * 2f, PanelHalfSize * 2f);

            _cursorKnob  = CreateKnob(radarPanel.transform, "Cursor", Color.white, 20f);
            _stirGesture = radarPanel.gameObject.AddComponent<DragGesture>();

            var herbRow = UiFactory.CreateHLayout(leftT, "HerbRow", 6f);
            herbRow.GetComponent<RectTransform>().sizeDelta = new Vector2(220f, 36f);
            LE(herbRow.gameObject, 220, 36);

            var serveRow = UiFactory.CreateHLayout(leftT, "ServeRow", 8f);
            serveRow.GetComponent<RectTransform>().sizeDelta = new Vector2(220f, 36f);
            LE(serveRow.gameObject, 220, 36);
            var serveBtn = UiFactory.CreateButton(serveRow.transform, "Serve", "Servis Et", 14);
            serveBtn.onClick.AddListener(() =>
            {
                if (_brew != null && _runtime != null)
                    _brew.Serve(_runtime.CurrentTargetEmotions);
            });
            var resetBtn = UiFactory.CreateButton(serveRow.transform, "Reset", "Kükürt At", 14);
            resetBtn.onClick.AddListener(() =>
            {
                _brew?.ResetCauldron();
                _grindProgress = 0f;
                if (_brew != null) _brew.CurrentGrind = _brew.Config.tuning.grindFine;
            });

            // ── Right panel: tools and readout ────────────────────────────────
            var right = UiFactory.CreateVLayout(root, "RightPanel", 8f);
            right.childControlHeight = true;
            right.childControlWidth  = false;
            var rightRt = right.GetComponent<RectTransform>();
            rightRt.anchorMin        = new Vector2(0f, 0f);
            rightRt.anchorMax        = new Vector2(0f, 1f);
            rightRt.pivot            = new Vector2(0f, 0.5f);
            rightRt.anchoredPosition = new Vector2(248f, 0f); // 16 + 220 + 12
            rightRt.sizeDelta        = new Vector2(220f, -32f);
            var rightT = right.transform;

            var title = UiFactory.CreateLabel(rightT, "Title", "İKSİR YAP", 20);
            title.fontStyle = FontStyle.Bold;
            LE(title.gameObject, 220, 28);

            var mortarHint = UiFactory.CreateLabel(rightT, "MortarHint",
                "▶ Havan — döndür: öğüt", 13);
            mortarHint.color = new Color(0.9f, 0.9f, 0.9f, 1f);
            LE(mortarHint.gameObject, 220, 18);

            var mortarWidget = UiFactory.CreateImage(rightT, "Mortar",
                UiFactory.GetKnobSprite(),
                new Color(0.35f, 0.28f, 0.2f, 1f),
                new Vector2(MortarSize, MortarSize));
            LE(mortarWidget.gameObject, MortarSize, MortarSize);
            _grindGesture = mortarWidget.gameObject.AddComponent<SwirlGesture>();

            _grindLabel = UiFactory.CreateLabel(rightT, "GrindLabel", "", 13);
            LE(_grindLabel.gameObject, 220, 18);

            var flameHint = UiFactory.CreateLabel(rightT, "FlameHint",
                "▶ Ateş — yukari/asagi sürükle: isı", 13);
            flameHint.color = new Color(0.9f, 0.9f, 0.9f, 1f);
            LE(flameHint.gameObject, 220, 18);

            var flameWidget = UiFactory.CreateImage(rightT, "Flame",
                UiFactory.GetKnobSprite(),
                new Color(0.8f, 0.35f, 0.1f, 1f),
                new Vector2(FlameWidth, FlameHeight));
            LE(flameWidget.gameObject, FlameWidth, FlameHeight);
            _heatGesture = flameWidget.gameObject.AddComponent<DragGesture>();

            _tempLabel = UiFactory.CreateLabel(rightT, "TempLabel", "", 13);
            LE(_tempLabel.gameObject, 220, 18);
            _flawLabel = UiFactory.CreateLabel(rightT, "FlawLabel", "", 13);
            _flawLabel.color = new Color(1f, 0.4f, 0.2f, 1f);
            LE(_flawLabel.gameObject, 220, 18);

            // ── Debug row: anchored to bottom of canvas, full width ───────────
            var dbGo = new GameObject("DebugRow");
            dbGo.transform.SetParent(root, false);
            var dbRt = dbGo.AddComponent<RectTransform>();
            dbRt.anchorMin        = new Vector2(0f, 0f);
            dbRt.anchorMax        = new Vector2(1f, 0f);
            dbRt.pivot            = new Vector2(0f, 0f);
            dbRt.anchoredPosition = new Vector2(16f, 8f);
            dbRt.sizeDelta        = new Vector2(-32f, 36f);
            var dbHlg = dbGo.AddComponent<HorizontalLayoutGroup>();
            dbHlg.spacing               = 4f;
            dbHlg.childAlignment        = TextAnchor.MiddleLeft;
            dbHlg.childForceExpandWidth  = false;
            dbHlg.childForceExpandHeight = false;
            dbHlg.childControlWidth      = false;
            dbHlg.childControlHeight     = false;
            _debugRow = dbGo.transform;
            UiFactory.CreateLabel(_debugRow, "DebugLabel", "[F1] GELISTIRICI", 13);
            _debugRow.gameObject.SetActive(false); // hidden by default; F1 toggles

            // ── Store references for Setup ────────────────────────────────────
            _herbRowTransform = herbRow.transform;
            _radarTransform   = radarPanel.transform;

            // ── Gesture handlers (once only — not in Setup) ───────────────────
            _stirGesture.Dragged += d =>
            {
                if (_brew == null) return;
                float px = PanelHalfSize / _brew.Config.tuning.mapRadius;
                _brew.Stir(d / px);
            };

            _heatGesture.Dragged += d =>
            {
                if (_brew == null) return;
                if (Mathf.Abs(d.y) > 0f) _brew.Heat(d.y * DegreesPerPixel);
            };

            _grindGesture.Swept += deg =>
            {
                if (_brew == null) return;
                var t = _brew.Config.tuning;
                _grindProgress = Mathf.Clamp01(_grindProgress + deg / GrindDegreesFullTurn);
                _brew.CurrentGrind = Mathf.Lerp(t.grindFine, t.grindPowder, _grindProgress);
                UpdateReadout();
            };
        }

        /// <summary>Adds a LayoutElement with fixed preferred size; flexible = 0.</summary>
        private static void LE(GameObject go, float w, float h)
        {
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth  = w;
            le.preferredHeight = h;
            le.flexibleWidth   = 0f;
            le.flexibleHeight  = 0f;
        }

        // References set in Awake, used in Setup
        private Transform _herbRowTransform;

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

            // Grind and temperature are now gesture-driven; init state set below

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

            // Reset mortar to unground state for this brew node
            _grindProgress = 0f;
            _brew.CurrentGrind = brew.Config.tuning.grindFine;

            // Initial render
            OnChanged();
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
            _grindLabel.text = $"Öğütme: {_brew.CurrentGrind:F2}x";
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
            img.raycastTarget = false;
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
