using System;
using System.Collections.Generic;
using BGJ26.Audio;
using BGJ26.Bench;
using BGJ26.Potion;
using BGJ26.Story;
using UnityEngine;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// Readout + flame + serve/reset panel. The layout is hand-built in the editor (see
    /// the setup notes in BREWING_DESIGN.md); this component only wires behaviour onto
    /// whatever is assigned in the inspector — it never creates UI itself.
    ///
    /// The mortar/pestle/alembic/herb jars are physical, world-space objects owned by
    /// BenchStation (see Assets/_Project/Scripts/Bench). This panel only keeps the
    /// radar readout, the flame drag, hold-to-drip on the alembic, and serve/reset.
    ///
    /// Call Setup(brew, runtime) each time the brewing phase is entered.
    /// </summary>
    public sealed class BrewView : MonoBehaviour
    {
        [Header("Visibility")]
        [Tooltip("Objects to hide during dialogue and show again when brewing. Leave the canvas itself out.")]
        [SerializeField] private GameObject[] _hideOutsideBrewing = Array.Empty<GameObject>();

        [Header("Radar (scrying sphere)")]
        [SerializeField] private RectTransform _radar;
        [SerializeField] private RectTransform _cursorKnob;
        [Tooltip("Optional. Its rect centre is the simulation origin (0,0) for both the cursor " +
                 "knob and the emotion rings. Falls back to the radar when left empty.")]
        [SerializeField] private RectTransform _mapOrigin;
        [SerializeField] private EmotionKnob _emotionKnobPrefab;

        [Header("World-space bench (mortar, pestle, alembic, herb jars)")]
        [SerializeField] private BenchStation _bench;

        [Header("Alembic drip input")]
        [SerializeField] private HoldGesture _alembic;

        [Header("Flame")]
        [SerializeField] private DragGesture _flame;

        [Header("Readout labels")]
        [SerializeField] private Text _tempLabel;
        [SerializeField] private Text _flawLabel;
        [SerializeField] private Text _alembicLabel;

        [Header("Serve / reset")]
        [SerializeField] private Button _serveButton;
        [SerializeField] private Button _resetButton;

        [Header("Debug row (F1)")]
        [SerializeField] private GameObject _debugRow;
        [SerializeField] private DragGesture _stirGesture; // free-drag the cursor; debug only
        [SerializeField] private Button _debugHerbButtonPrefab;
        [SerializeField] private RectTransform _debugHerbContainer;
        [SerializeField] private Button _debugActionButtonPrefab;
        [SerializeField] private RectTransform _debugEmotionContainer;
        [SerializeField] private Button _debugMissButton;

        [Header("Tuning")]
        [SerializeField] private float _degreesPerPixel = 0.25f;
        [SerializeField] private float _dripInterval     = 0.3f;

        private BrewController _brew;
        private DialogueRuntime _runtime;

        /// <summary>Where simulation position (0,0) is drawn: the cursor knob's parent and the
        /// emotion rings' parent. Both must share one frame or the rings and the cursor would
        /// disagree about what "overlapping" means.</summary>
        private RectTransform MapOrigin => _mapOrigin != null ? _mapOrigin : _radar;

        private readonly List<GameObject> _emotionKnobs = new List<GameObject>();
        private readonly List<GameObject> _debugButtons = new List<GameObject>();

        private float  _dripTimer;
        private Action _changedHandler;
        private bool   _wired;        // true once Awake has confirmed every core inspector reference
        private bool   _contentWired; // true if the emotion knob prefab is also wired
        private bool   _debugWired;   // true only if the F1 debug row is also fully wired

        private void Awake()
        {
            _wired = ValidateCoreReferences();
            if (!_wired) { enabled = false; return; }

            _contentWired = ValidateContentReferences();
            _debugWired   = ValidateDebugReferences();
            if (_debugWired)
            {
                _stirGesture.enabled = false; // debug-only; switched on with the debug row
                _debugRow.SetActive(false);
                _debugMissButton.onClick.AddListener(OnDebugMissClicked);
            }

            _flame.Dragged += OnFlameDragged;

            _serveButton.onClick.AddListener(OnServeClicked);
            _resetButton.onClick.AddListener(OnResetClicked);
        }

        private void Update()
        {
            if (_brew == null) return;

            if (_debugWired && Input.GetKeyDown(KeyCode.F1)) ToggleDebug();

            if (!_alembic.IsHeld || !_brew.Bench.AlembicLoaded)
            {
                // Next press should drip straight away rather than wait out a stale timer.
                _dripTimer = 0f;
                return;
            }

            _dripTimer -= Time.deltaTime;
            if (_dripTimer > 0f) return;

            _brew.Drip();
            _dripTimer = _dripInterval;
        }

        /// <summary>
        /// Wires this view to a BrewController and DialogueRuntime for the current brew
        /// node. Rebuilds the data-driven pieces: the world herb jars, emotion knobs,
        /// debug buttons.
        /// </summary>
        public void Setup(BrewController brew, DialogueRuntime runtime)
        {
            if (!_wired) return; // misconfigured prefab/scene object; already reported in Awake

            if (_brew != null && _changedHandler != null)
                _brew.Changed -= _changedHandler;

            _brew    = brew;
            _runtime = runtime;

            var config = brew.Config;
            var tuning = config.tuning;

            // Randomize only this chapter's own target emotions' positions — chapters never
            // show each other's circles at once, so scoping the layout avoids unrelated
            // chapters' recipes/catch-alls fighting over the same map space (see
            // EmotionLayout.Randomize).
            BGJ26.Potion.EmotionLayout.Randomize(config, new System.Random(), runtime.CurrentTargetEmotions);

            _bench.Setup(brew, config);
            if (_contentWired) RebuildEmotionKnobs(config, runtime.CurrentTargetEmotions, tuning);
            if (_debugWired) RebuildDebugButtons(config, runtime.CurrentTargetEmotions);

            _changedHandler = OnChanged;
            _brew.Changed += _changedHandler;

            // The debug drop shortcut's concentration is reset per node.
            _brew.CurrentGrind = tuning.grindWhole;

            var origin = MapOrigin;
            if (_cursorKnob.parent != origin) _cursorKnob.SetParent(origin, false);

            _cursorKnob.anchorMin = _cursorKnob.anchorMax = _cursorKnob.pivot = new Vector2(0.5f, 0.5f);

            // Each brewing session starts neutral: cursor back at the map origin, temperature at
            // tuning.tempNeutral, flaw cleared. Grains already queued in the alembic are physical
            // material and deliberately survive — BrewBench is untouched by this reset.
            _brew.ResetCauldron();
        }

        public void Show() => SetBrewingObjectsActive(true);

        public void Hide()
        {
            if (_brew != null)
                _brew.Changed -= _changedHandler;
            _brew = null;
            _runtime = null;
            _dripTimer = 0f;
            SetBrewingObjectsActive(false);
        }

        private void SetBrewingObjectsActive(bool active)
        {
            if (!_wired) return;
            foreach (var target in _hideOutsideBrewing)
                if (target != null) target.SetActive(active);
        }

        // ── Gesture handlers ──────────────────────────────────────────────────

        private void OnFlameDragged(Vector2 delta)
        {
            if (_brew == null) return;
            if (Mathf.Abs(delta.y) > 0f) _brew.Heat(delta.y * _degreesPerPixel);
        }

        private void OnServeClicked()
        {
            if (_brew == null || _runtime == null) return;
            ShopAudio.PlayEffect("BrewCompleted");
            _brew.Serve(_runtime.CurrentTargetEmotions);
        }

        private void OnResetClicked()
        {
            if (_brew == null) return;
            ShopAudio.PlayEffect("GeneralButtonPress");
            _brew.ResetCauldron();
        }

        private void OnDebugMissClicked() =>
            _brew?.ForceResult(new BrewResult(string.Empty, 0f, BrewFlaw.None));

        /// <summary>Shows or hides the developer row, and with it the debug-only stir drag.</summary>
        private void ToggleDebug()
        {
            bool show = !_debugRow.activeSelf;
            _debugRow.SetActive(show);
            _stirGesture.enabled = show;
        }

        // ── Data-driven rebuilds ──────────────────────────────────────────────

        private void RebuildEmotionKnobs(BrewConfig config, string[] targets, BrewTuning tuning)
        {
            ClearSpawned(_emotionKnobs);
            float px = (_radar.rect.width * 0.5f) / tuning.mapRadius;

            foreach (string eid in targets)
            {
                var node = config.Emotion(eid);
                if (node == null) continue;

                var knob = Instantiate(_emotionKnobPrefab, MapOrigin);
                knob.Bind(node.displayName, node.Centre * px, node.radius * 2f * px);
                _emotionKnobs.Add(knob.gameObject);
            }
        }

        private void RebuildDebugButtons(BrewConfig config, string[] targets)
        {
            ClearSpawned(_debugButtons);

            foreach (var herb in config.herbs)
            {
                string id = herb.id;
                var btn = Instantiate(_debugHerbButtonPrefab, _debugHerbContainer);
                btn.GetComponentInChildren<Text>().text = $"+ {herb.displayName}";
                var img = btn.GetComponent<Image>();
                if (img != null) img.color = ParseHex(herb.colorHex);
                btn.onClick.AddListener(() => _brew?.Drop(id));
                _debugButtons.Add(btn.gameObject);
            }

            foreach (string eid in targets)
            {
                var node = config.Emotion(eid);
                if (node == null) continue;
                string capturedId = eid;
                Vector2 centre = node.Centre;
                string dispName = node.displayName;

                var forceBtn = Instantiate(_debugActionButtonPrefab, _debugEmotionContainer);
                forceBtn.GetComponentInChildren<Text>().text = $"→ {dispName} (tam isabet)";
                forceBtn.onClick.AddListener(() =>
                    _brew?.ForceResult(new BrewResult(capturedId, 1f, BrewFlaw.None)));
                _debugButtons.Add(forceBtn.gameObject);

                var teleBtn = Instantiate(_debugActionButtonPrefab, _debugEmotionContainer);
                teleBtn.GetComponentInChildren<Text>().text = $"→ Işınla ({dispName})";
                teleBtn.onClick.AddListener(() =>
                {
                    if (_brew == null) return;
                    _brew.Sim.SetPositionForTest(centre);
                    OnChanged();
                });
                _debugButtons.Add(teleBtn.gameObject);
            }
        }

        private static void ClearSpawned(List<GameObject> spawned)
        {
            foreach (var go in spawned)
                if (go != null) Destroy(go);
            spawned.Clear();
        }

        // ── Readout ───────────────────────────────────────────────────────────

        private void OnChanged()
        {
            UpdateReadout();
            UpdateCursorKnob();
            UpdateServeInteractable();
        }

        /// <summary>
        /// The Serve button is only pressable while the cursor overlaps one of the
        /// current target emotion circles — matches the bench's physical "line it up"
        /// framing instead of allowing an always-available miss/serve.
        /// </summary>
        private void UpdateServeInteractable()
        {
            if (_brew == null || _runtime == null) return;
            var result = _brew.Sim.Resolve(_runtime.CurrentTargetEmotions);
            _serveButton.interactable = !string.IsNullOrEmpty(result.EmotionId);
        }

        private void UpdateReadout()
        {
            if (_brew == null) return;
            var sim   = _brew.Sim;
            var bench = _brew.Bench;

            _tempLabel.text = $"Sıcaklık: {sim.Temperature:F0}°C · Yarıçap: {sim.CursorRadius:F2} · Hareket: {sim.Mobility:F2}";
            _flawLabel.text = sim.CurrentFlaw switch
            {
                BrewFlaw.Overheated   => "Aşırı kaynama",
                BrewFlaw.Crystallized => "Kristalleşme",
                _                     => string.Empty
            };
            _alembicLabel.text = bench.AlembicLoaded
                ? $"İmbik: {bench.Count} tane"
                : "İmbik boş — bitki dök";
        }

        private void UpdateCursorKnob()
        {
            if (_brew == null) return;
            var sim    = _brew.Sim;
            var tuning = _brew.Config.tuning;
            float px   = (_radar.rect.width * 0.5f) / tuning.mapRadius;
            float size = sim.CursorRadius * 2f * px;
            _cursorKnob.sizeDelta        = new Vector2(size, size);
            _cursorKnob.anchoredPosition = sim.Position * px;
        }

        private static Color ParseHex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.white;
            if (ColorUtility.TryParseHtmlString(hex, out var c)) return c;
            return Color.white;
        }

        // ── Inspector wiring validation ───────────────────────────────────────

        private bool ValidateCoreReferences()
        {
            var missing = new List<string>();
            void Need(UnityEngine.Object o, string name) { if (o == null) missing.Add(name); }

            Need(_radar, nameof(_radar));
            Need(_cursorKnob, nameof(_cursorKnob));
            Need(_bench, nameof(_bench));
            Need(_alembic, nameof(_alembic));
            Need(_flame, nameof(_flame));
            Need(_tempLabel, nameof(_tempLabel));
            Need(_flawLabel, nameof(_flawLabel));
            Need(_alembicLabel, nameof(_alembicLabel));
            Need(_serveButton, nameof(_serveButton));
            Need(_resetButton, nameof(_resetButton));

            if (missing.Count == 0) return true;

            Debug.LogError($"[BrewView] Missing core inspector references, panel disabled: {string.Join(", ", missing)}");
            return false;
        }

        /// <summary>
        /// Emotion knobs need their prefab before Setup can spawn them. Optional like the
        /// debug row: a panel without it still brews, it just starts with an unmarked radar
        /// until the prefab is wired in.
        /// </summary>
        private bool ValidateContentReferences()
        {
            var missing = new List<string>();
            void Need(UnityEngine.Object o, string name) { if (o == null) missing.Add(name); }

            Need(_emotionKnobPrefab, nameof(_emotionKnobPrefab));

            if (missing.Count == 0) return true;

            Debug.LogWarning($"[BrewView] Emotion knob prefab left out, missing: {string.Join(", ", missing)}");
            return false;
        }

        /// <summary>
        /// The F1 debug row (herb/force/teleport/miss buttons and the free stir drag) is
        /// optional: a panel without it still brews normally, it just has no developer
        /// shortcuts. Missing pieces only warn, they never disable the panel.
        /// </summary>
        private bool ValidateDebugReferences()
        {
            var missing = new List<string>();
            void Need(UnityEngine.Object o, string name) { if (o == null) missing.Add(name); }

            Need(_debugRow, nameof(_debugRow));
            Need(_stirGesture, nameof(_stirGesture));
            Need(_debugHerbButtonPrefab, nameof(_debugHerbButtonPrefab));
            Need(_debugHerbContainer, nameof(_debugHerbContainer));
            Need(_debugActionButtonPrefab, nameof(_debugActionButtonPrefab));
            Need(_debugEmotionContainer, nameof(_debugEmotionContainer));
            Need(_debugMissButton, nameof(_debugMissButton));

            if (missing.Count == 0) return true;

            Debug.LogWarning($"[BrewView] F1 debug row left out, missing: {string.Join(", ", missing)}");
            return false;
        }
    }
}
