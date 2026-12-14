using BGJ26.Audio;
using BGJ26.Bench;
using BGJ26.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BGJ26.Game
{
    /// <summary>
    /// Modal in-game pause menu: Resume, phase-sensitive Reset, and Back to Menu (the latter
    /// two gated by the shared confirm prompt), plus a persistent "Duraklat" icon that opens it
    /// without Esc. Hand-placed in the scene — this script only wires the buttons and owns the
    /// pause/reset/resume logic; the canvas, icon, panel, and buttons are built and styled in
    /// the Editor. ShopLoop/BenchStation are still resolved via FindFirstObjectByType.
    ///
    /// This component must sit on an always-active object, never on `_content` — `_content`
    /// must already be saved inactive in the scene. If the component lived on `_content`
    /// itself, Awake (and Esc/icon handling) would never run while it starts inactive.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] private KeyCode _toggleKey = KeyCode.Escape;

        [SerializeField] private Button _iconButton;
        [SerializeField] private GameObject _content;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _resetButton;
        [SerializeField] private TMP_Text _resetLabel;
        [SerializeField] private Button _menuButton;
        [SerializeField] private ConfirmDialog _confirm;
        [SerializeField] private BookView _book;

        private ShopLoop _loop;
        private BenchStation _bench;

        public bool IsPaused { get; private set; }

        private void Awake()
        {
            _loop  = FindFirstObjectByType<ShopLoop>(FindObjectsInactive.Include);
            _bench = FindFirstObjectByType<BenchStation>(FindObjectsInactive.Include);

            static void PlayClick() => ShopAudio.PlayEffect("GeneralButtonPress");

            // The icon's canvas may draw above the book's (sorting order, not screen coverage),
            // so a click can still land on it while the book is open — gate it explicitly
            // rather than relying on z-order the way the icon-vs-content covering already does.
            _iconButton.onClick.AddListener(() =>
            {
                if (IsPaused || (_book != null && _book.IsOpen)) return;
                PlayClick();
                Pause();
            });

            _resumeButton.onClick.AddListener(PlayClick);
            _resetButton.onClick.AddListener(PlayClick);
            _menuButton.onClick.AddListener(PlayClick);
            _resumeButton.onClick.AddListener(Resume);
            _resetButton.onClick.AddListener(OnResetClicked);
            _menuButton.onClick.AddListener(() => _confirm.Show(
                "Ana menüye dönülsün mü? Bu bölümdeki ilerleme kaybolacak.", "Ana Menü", GoToMenu));
        }

        private void Update()
        {
            if (!Input.GetKeyDown(_toggleKey)) return;
            if (_confirm.IsOpen) { _confirm.Hide(); return; } // Esc backs out of the prompt, stays paused
            if (!IsPaused && _book != null && _book.IsOpen) { _book.Hide(); return; } // Esc closes the book first
            if (IsPaused) Resume(); else Pause();
        }

        private void Pause()
        {
            IsPaused = true;
            Time.timeScale = 0f;
            BenchHand.InputLocked = true;
            RefreshResetButton();
            _content.SetActive(true);
            Debug.Log($"[PauseMenu] Paused (phase={(_loop != null ? _loop.Phase.ToString() : "none")}, timeScale={Time.timeScale})");
        }

        private void Resume()
        {
            _confirm.Hide();
            _content.SetActive(false);
            BenchHand.InputLocked = false;
            Time.timeScale = 1f;
            IsPaused = false;
            Debug.Log("[PauseMenu] Resumed");
        }

        private void OnResetClicked()
        {
            if (_loop == null) return;

            switch (_loop.Phase)
            {
                case ShopPhase.Brewing:
                    if (_bench == null) return;
                    _confirm.Show("Tezgâh sıfırlansın mı? Otlar, imbik ve kazan boşalacak.", "Sıfırla", () =>
                    {
                        _bench.ResetBench();
                        Debug.Log("[PauseMenu] Bench reset");
                        Resume();
                    });
                    break;

                case ShopPhase.Dialogue:
                case ShopPhase.ChapterStart:
                case ShopPhase.ChapterEnd:
                case ShopPhase.Boot:
                    _confirm.Show("Bu müşteri baştan başlasın mı?", "Baştan Başlat", () =>
                    {
                        _loop.RestartCurrentChapter();
                        Resume();
                    });
                    break;

                default:
                    break;
            }
        }

        private void RefreshResetButton()
        {
            if (_loop == null)
            {
                _resetLabel.text = "Sıfırla";
                _resetButton.interactable = false;
                return;
            }

            switch (_loop.Phase)
            {
                case ShopPhase.Brewing:
                    _resetLabel.text = "Tezgâhı Sıfırla";
                    _resetButton.interactable = _bench != null;
                    break;

                case ShopPhase.Dialogue:
                case ShopPhase.ChapterStart:
                case ShopPhase.ChapterEnd:
                case ShopPhase.Boot:
                    _resetLabel.text = "Bölümü Baştan Başlat";
                    _resetButton.interactable = true;
                    break;

                default:
                    _resetLabel.text = "Sıfırla";
                    _resetButton.interactable = false;
                    break;
            }
        }

        private void GoToMenu()
        {
            _confirm.Hide();
            BenchHand.InputLocked = false;
            Time.timeScale = 1f;
            IsPaused = false;
            Debug.Log("[PauseMenu] Returning to menu");
            SceneManager.LoadScene(GameScenes.Menu);
        }

        private void OnDisable()
        {
            Time.timeScale = 1f;
            BenchHand.InputLocked = false;
        }
    }
}
