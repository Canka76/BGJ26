using System;
using System.Collections.Generic;
using BGJ26.Potion;
using BGJ26.Story;
using UnityEngine;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// Gesture-driven brewing panel, built entirely in code via UiFactory.
    /// Flow per BREWING_DESIGN.md: drag a herb jar into the mortar, swirl to grind it,
    /// tip the mortar spout into the alembic, then hold the alembic to drip into the
    /// cauldron while the flame controls heat. Buttons exist only in the F1 debug row.
    /// Call Setup(brew, runtime) each time the brewing phase is entered.
    /// </summary>
    public sealed class BrewView : MonoBehaviour
    {
        private const float PanelHalfSize        = 100f; // radar half-size in px
        private const float MortarSize           = 80f;  // brown swirl widget
        private const float AlembicWidth         = 60f;
        private const float AlembicHeight        = 70f;
        private const float FlameWidth           = 50f;  // orange heat widget
        private const float FlameHeight          = 80f;
        private const float GrindDegreesFullTurn = 1080f;
        private const float DegreesPerPixel      = 0.25f;
        private const float DripInterval         = 0.3f; // seconds between drops while held

        private BrewController _brew;
        private DialogueRuntime _runtime;

        // Radar
        private RectTransform _cursorKnob;
        private readonly List<RectTransform> _emotionKnobs = new List<RectTransform>();

        // Gesture components
        private DragGesture  _stirGesture;   // debug only, enabled with the debug row
        private DragGesture  _heatGesture;
        private SwirlGesture _grindGesture;
        private HoldGesture  _dripGesture;
        private DragSource   _spoutSource;
        private float        _dripTimer;

        // Drop targets, compared against whatever a DragSource was released over
        private GameObject _mortarTarget;
        private GameObject _alembicTarget;

        // Readout labels
        private Text _tempLabel;
        private Text _flawLabel;
        private Text _mortarLabel;
        private Text _alembicLabel;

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
                "▶ Fal Küresi — damlalar imleci buraya taşır", 13);
            radarHint.color = new Color(0.9f, 0.9f, 0.9f, 1f);
            LE(radarHint.gameObject, 220, 18);

            var radarPanel = UiFactory.CreateImage(leftT, "Radar",
                UiFactory.GetKnobSprite(),
                new Color(0.15f, 0.15f, 0.15f, 1f),
                new Vector2(PanelHalfSize * 2f, PanelHalfSize * 2f));
            radarPanel.type = Image.Type.Sliced;
            LE(radarPanel.gameObject, PanelHalfSize * 2f, PanelHalfSize * 2f);

            _cursorKnob  = CreateKnob(radarPanel.transform, "Cursor", Color.white, 20f);

            // Free dragging is a debug affordance only; it is switched on with the debug row.
            _stirGesture = radarPanel.gameObject.AddComponent<DragGesture>();
            _stirGesture.enabled = false;

            var herbHint = UiFactory.CreateLabel(leftT, "HerbHint",
                "▶ Bitkiyi havana sürükle", 13);
            herbHint.color = new Color(0.9f, 0.9f, 0.9f, 1f);
            LE(herbHint.gameObject, 220, 18);

            var herbRow = UiFactory.CreateHLayout(leftT, "HerbRow", 6f);
            herbRow.GetComponent<RectTransform>().sizeDelta = new Vector2(220f, 44f);
            LE(herbRow.gameObject, 220, 44);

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
            resetBtn.onClick.AddListener(() => _brew?.ResetCauldron());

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
                "▶ Havan — daire çizerek öğüt", 13);
            mortarHint.color = new Color(0.9f, 0.9f, 0.9f, 1f);
            LE(mortarHint.gameObject, 220, 18);

            var mortarWidget = UiFactory.CreateImage(rightT, "Mortar",
                UiFactory.GetKnobSprite(),
                new Color(0.35f, 0.28f, 0.2f, 1f),
                new Vector2(MortarSize, MortarSize));
            LE(mortarWidget.gameObject, MortarSize, MortarSize);
            _grindGesture = mortarWidget.gameObject.AddComponent<SwirlGesture>();
            _mortarTarget = mortarWidget.gameObject;

            _mortarLabel = UiFactory.CreateLabel(rightT, "MortarLabel", "", 13);
            LE(_mortarLabel.gameObject, 220, 18);

            // Spout: dragging it into the alembic pours the ground essence across.
            // It is a separate widget because the mortar itself already consumes drags
            // for the grinding swirl.
            var spout = UiFactory.CreateImage(rightT, "Spout",
                UiFactory.GetKnobSprite(),
                new Color(0.5f, 0.42f, 0.3f, 1f),
                new Vector2(220f, 22f));
            LE(spout.gameObject, 220, 22);
            var spoutText = UiFactory.CreateLabel(spout.transform, "SpoutLabel",
                "▼ havanın ağzını imbiğe sürükle", 11);
            spoutText.alignment     = TextAnchor.MiddleCenter;
            spoutText.raycastTarget = false;
            var spoutTextRt = spoutText.GetComponent<RectTransform>();
            spoutTextRt.anchorMin = Vector2.zero;
            spoutTextRt.anchorMax = Vector2.one;
            spoutTextRt.offsetMin = Vector2.zero;
            spoutTextRt.offsetMax = Vector2.zero;
            _spoutSource = spout.gameObject.AddComponent<DragSource>();

            var alembicHint = UiFactory.CreateLabel(rightT, "AlembicHint",
                "▶ İmbik — basılı tut: damlat", 13);
            alembicHint.color = new Color(0.9f, 0.9f, 0.9f, 1f);
            LE(alembicHint.gameObject, 220, 18);

            var alembicWidget = UiFactory.CreateImage(rightT, "Alembic",
                UiFactory.GetKnobSprite(),
                new Color(0.45f, 0.6f, 0.65f, 1f),
                new Vector2(AlembicWidth, AlembicHeight));
            LE(alembicWidget.gameObject, AlembicWidth, AlembicHeight);
            _dripGesture   = alembicWidget.gameObject.AddComponent<HoldGesture>();
            _alembicTarget = alembicWidget.gameObject;

            _alembicLabel = UiFactory.CreateLabel(rightT, "AlembicLabel", "", 13);
            LE(_alembicLabel.gameObject, 220, 18);

            var flameHint = UiFactory.CreateLabel(rightT, "FlameHint",
                "▶ Ateş — yukarı/aşağı sürükle: ısı", 13);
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

            // Grinding works in either direction — what matters is how much the pestle
            // has travelled, not which way round it went.
            _grindGesture.Swept += deg =>
            {
                if (_brew == null) return;
                _brew.GrindMortar(Mathf.Abs(deg) / GrindDegreesFullTurn);
            };

            _spoutSource.Dropped += (_, target) =>
            {
                if (_brew == null || target == null) return;
                if (target == _alembicTarget || target.transform.IsChildOf(_alembicTarget.transform))
                    _brew.PourIntoAlembic();
            };
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) ToggleDebug();

            if (_brew == null || _dripGesture == null) return;

            if (!_dripGesture.IsHeld || !_brew.Bench.AlembicLoaded)
            {
                // Next press should drip straight away rather than wait out a stale timer.
                _dripTimer = 0f;
                return;
            }

            _dripTimer -= Time.deltaTime;
            if (_dripTimer > 0f) return;

            _brew.Drip();
            _dripTimer = DripInterval;
        }

        /// <summary>Shows or hides the developer row, and with it the debug-only stir drag.</summary>
        private void ToggleDebug()
        {
            if (_debugRow == null) return;
            bool show = !_debugRow.gameObject.activeSelf;
            _debugRow.gameObject.SetActive(show);
            if (_stirGesture != null) _stirGesture.enabled = show;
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
        /// Rebuilds dynamic widgets (herb jars, emotion knobs, debug row).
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

            // Rebuild herb jars. Each one is dragged into the mortar rather than clicked —
            // clicking a herb straight into the cauldron is a debug path only.
            ClearChildren(_herbRowTransform);
            foreach (var herb in config.herbs)
            {
                string id = herb.id;
                var jar = UiFactory.CreateImage(_herbRowTransform, "Herb_" + id,
                    UiFactory.GetKnobSprite(), ParseHex(herb.colorHex), new Vector2(50f, 44f));
                LE(jar.gameObject, 50, 44);

                var jarText = UiFactory.CreateLabel(jar.transform, "JarLabel", herb.displayName, 10);
                jarText.alignment     = TextAnchor.MiddleCenter;
                jarText.raycastTarget = false;
                var jarRt = jarText.GetComponent<RectTransform>();
                jarRt.anchorMin = Vector2.zero;
                jarRt.anchorMax = Vector2.one;
                jarRt.offsetMin = Vector2.zero;
                jarRt.offsetMax = Vector2.zero;

                var source = jar.gameObject.AddComponent<DragSource>();
                source.Payload = id;
                source.Dropped += (payload, target) =>
                {
                    if (_brew == null || target == null || _mortarTarget == null) return;
                    if (target == _mortarTarget || target.transform.IsChildOf(_mortarTarget.transform))
                        _brew.LoadMortar(payload);
                };
            }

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
            UiFactory.CreateLabel(_debugRow, "DebugLabel", "[F1] GELISTIRICI", 12);

            // Button-driven dropping lives here and nowhere else: it skips the mortar and
            // alembic entirely, which is exactly why it is a developer shortcut.
            foreach (var herb in config.herbs)
            {
                string id = herb.id;
                var dropBtn = UiFactory.CreateButton(_debugRow, "DebugHerb_" + id,
                    $"+ {herb.displayName}", 11);
                dropBtn.GetComponent<Image>().color = ParseHex(herb.colorHex);
                dropBtn.onClick.AddListener(() => _brew.Drop(id));
            }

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

            // The mortar and alembic keep whatever was in them; only the cauldron is
            // tied to the brew node.
            _brew.CurrentGrind = tuning.grindMedium;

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
            var bench = _brew.Bench;
            _mortarLabel.text = bench.MortarLoaded
                ? $"Havan: {HerbName(bench.MortarHerbId)} · {bench.MortarGrind:F2}x"
                : "Havan boş — bitki sürükle";
            _alembicLabel.text = bench.AlembicLoaded
                ? $"İmbik: {HerbName(bench.AlembicHerbId)} · {bench.AlembicGrind:F2}x"
                : "İmbik boş — havanı dök";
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

        /// <summary>Display name for a herb id, falling back to the raw id.</summary>
        private string HerbName(string herbId)
        {
            var herb = _brew?.Config?.Herb(herbId);
            return herb != null ? herb.displayName : herbId;
        }


        private static Color ParseHex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.white;
            if (ColorUtility.TryParseHtmlString(hex, out var c)) return c;
            return Color.white;
        }
    }
}
