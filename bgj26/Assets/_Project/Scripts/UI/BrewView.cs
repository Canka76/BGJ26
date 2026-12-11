using System;
using System.Collections.Generic;
using BGJ26.Potion;
using BGJ26.Story;
using UnityEngine;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// Gesture-driven brewing panel. The layout is hand-built in the editor (see the
    /// setup notes in BREWING_DESIGN.md); this component only wires behaviour onto
    /// whatever is assigned in the inspector — it never creates UI itself.
    ///
    /// Flow: drag a herb jar into the mortar, swirl the mortar to grind it, drag its
    /// spout into the alembic, then hold the alembic to drip into the cauldron while
    /// the flame controls heat. Buttons exist only in the F1 debug row.
    ///
    /// Call Setup(brew, runtime) each time the brewing phase is entered.
    /// </summary>
    public sealed class BrewView : MonoBehaviour
    {
        [Header("Panel root (toggled by Show/Hide)")]
        [SerializeField] private GameObject _panelRoot;

        [Header("Radar (scrying sphere)")]
        [SerializeField] private RectTransform _radar;
        [SerializeField] private RectTransform _cursorKnob;
        [SerializeField] private EmotionKnob _emotionKnobPrefab;

        [Header("Herbs")]
        [SerializeField] private HerbJar _herbJarPrefab;
        [SerializeField] private RectTransform _herbJarContainer;

        [Header("Mortar -> alembic")]
        [SerializeField] private SwirlGesture _mortar;
        [SerializeField] private DragSource _spout;
        [SerializeField] private HoldGesture _alembic;

        [Header("Flame")]
        [SerializeField] private DragGesture _flame;

        [Header("Readout labels")]
        [SerializeField] private Text _tempLabel;
        [SerializeField] private Text _flawLabel;
        [SerializeField] private Text _mortarLabel;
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
        [SerializeField] private float _grindDegreesFullTurn = 1080f;
        [SerializeField] private float _degreesPerPixel      = 0.25f;
        [SerializeField] private float _dripInterval         = 0.3f;

        private BrewController _brew;
        private DialogueRuntime _runtime;

        private readonly List<GameObject> _emotionKnobs = new List<GameObject>();
        private readonly List<GameObject> _herbJars     = new List<GameObject>();
        private readonly List<GameObject> _debugButtons = new List<GameObject>();

        private float  _dripTimer;
        private Action _changedHandler;
        private bool   _wired;        // true once Awake has confirmed every core inspector reference
        private bool   _contentWired; // true if herb jar / emotion knob prefabs are also wired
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

            _mortar.Swept += OnMortarSwept;
            _spout.Dropped += OnSpoutDropped;
            _flame.Dragged += OnFlameDragged;

            _serveButton.onClick.AddListener(OnServeClicked);
            _resetButton.onClick.AddListener(OnResetClicked);
        }

        private void Update()
        {
            if (_debugWired && Input.GetKeyDown(KeyCode.F1)) ToggleDebug();

            if (_brew == null) return;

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
        /// node. Rebuilds the data-driven pieces: herb jars, emotion knobs, debug buttons.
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

            if (_contentWired) RebuildHerbJars(config);
            if (_contentWired) RebuildEmotionKnobs(config, runtime.CurrentTargetEmotions, tuning);
            if (_debugWired) RebuildDebugButtons(config, runtime.CurrentTargetEmotions);

            _changedHandler = OnChanged;
            _brew.Changed += _changedHandler;

            // The mortar and alembic keep whatever was in them across nodes; only the
            // debug drop shortcut's concentration is reset per node.
            _brew.CurrentGrind = tuning.grindMedium;

            OnChanged();
        }

        public void Show() { if (_wired) _panelRoot.SetActive(true); }
        public void Hide() { if (_wired) _panelRoot.SetActive(false); }

        // ── Gesture handlers ──────────────────────────────────────────────────

        private void OnMortarSwept(float deg)
        {
            if (_brew == null) return;
            // Grinding works in either direction — what matters is how much the pestle
            // has travelled, not which way round it went.
            _brew.GrindMortar(Mathf.Abs(deg) / _grindDegreesFullTurn);
        }

        private void OnSpoutDropped(string payload, GameObject target)
        {
            if (_brew == null || target == null) return;
            if (target == _alembic.gameObject || target.transform.IsChildOf(_alembic.transform))
                _brew.PourIntoAlembic();
        }

        private void OnFlameDragged(Vector2 delta)
        {
            if (_brew == null) return;
            if (Mathf.Abs(delta.y) > 0f) _brew.Heat(delta.y * _degreesPerPixel);
        }

        private void OnServeClicked()
        {
            if (_brew != null && _runtime != null)
                _brew.Serve(_runtime.CurrentTargetEmotions);
        }

        private void OnResetClicked() => _brew?.ResetCauldron();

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

        private void RebuildHerbJars(BrewConfig config)
        {
            ClearSpawned(_herbJars);
            foreach (var herb in config.herbs)
            {
                var jar = Instantiate(_herbJarPrefab, _herbJarContainer);
                jar.Bind(herb.id, herb.displayName, ParseHex(herb.colorHex));

                if (jar.Source == null)
                {
                    Debug.LogWarning($"[BrewView] HerbJar prefab for '{herb.id}' has no DragSource wired — it cannot be dragged into the mortar.");
                    _herbJars.Add(jar.gameObject);
                    continue;
                }

                jar.Source.Dropped += (payload, target) =>
                {
                    if (_brew == null || target == null) return;
                    if (target == _mortar.gameObject || target.transform.IsChildOf(_mortar.transform))
                        _brew.LoadMortar(payload);
                };
                _herbJars.Add(jar.gameObject);
            }
        }

        private void RebuildEmotionKnobs(BrewConfig config, string[] targets, BrewTuning tuning)
        {
            ClearSpawned(_emotionKnobs);
            float px = (_radar.rect.width * 0.5f) / tuning.mapRadius;

            foreach (string eid in targets)
            {
                var node = config.Emotion(eid);
                if (node == null) continue;

                var knob = Instantiate(_emotionKnobPrefab, _radar);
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
                btn.onClick.AddListener(() => _brew.Drop(id));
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
                    _brew.ForceResult(new BrewResult(capturedId, 1f, BrewFlaw.None)));
                _debugButtons.Add(forceBtn.gameObject);

                var teleBtn = Instantiate(_debugActionButtonPrefab, _debugEmotionContainer);
                teleBtn.GetComponentInChildren<Text>().text = $"→ Işınla ({dispName})";
                teleBtn.onClick.AddListener(() =>
                {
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
            _mortarLabel.text = bench.MortarLoaded
                ? $"Havan: {HerbName(bench.MortarHerbId)} · {bench.MortarGrind:F2}x"
                : "Havan boş — bitki sürükle";
            _alembicLabel.text = bench.AlembicLoaded
                ? $"İmbik: {HerbName(bench.AlembicHerbId)} · {bench.AlembicGrind:F2}x"
                : "İmbik boş — havanı dök";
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

        // ── Inspector wiring validation ───────────────────────────────────────

        private bool ValidateCoreReferences()
        {
            var missing = new List<string>();
            void Need(UnityEngine.Object o, string name) { if (o == null) missing.Add(name); }

            Need(_panelRoot, nameof(_panelRoot));
            Need(_radar, nameof(_radar));
            Need(_cursorKnob, nameof(_cursorKnob));
            Need(_mortar, nameof(_mortar));
            Need(_spout, nameof(_spout));
            Need(_alembic, nameof(_alembic));
            Need(_flame, nameof(_flame));
            Need(_tempLabel, nameof(_tempLabel));
            Need(_flawLabel, nameof(_flawLabel));
            Need(_mortarLabel, nameof(_mortarLabel));
            Need(_alembicLabel, nameof(_alembicLabel));
            Need(_serveButton, nameof(_serveButton));
            Need(_resetButton, nameof(_resetButton));

            if (missing.Count == 0) return true;

            Debug.LogError($"[BrewView] Missing core inspector references, panel disabled: {string.Join(", ", missing)}");
            return false;
        }

        /// <summary>
        /// Herb jars and emotion knobs need their prefabs before Setup can spawn them.
        /// Optional like the debug row: a panel without them still brews, it just starts
        /// with an empty bench and an unmarked radar until the prefabs are wired in.
        /// </summary>
        private bool ValidateContentReferences()
        {
            var missing = new List<string>();
            void Need(UnityEngine.Object o, string name) { if (o == null) missing.Add(name); }

            Need(_herbJarPrefab, nameof(_herbJarPrefab));
            Need(_herbJarContainer, nameof(_herbJarContainer));
            Need(_emotionKnobPrefab, nameof(_emotionKnobPrefab));

            if (missing.Count == 0) return true;

            Debug.LogWarning($"[BrewView] Herb jars / emotion knobs left out, missing: {string.Join(", ", missing)}");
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
