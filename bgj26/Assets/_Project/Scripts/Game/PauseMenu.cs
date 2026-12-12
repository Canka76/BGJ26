using BGJ26.Bench;
using BGJ26.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BGJ26.Game
{
    /// <summary>
    /// Modal in-game pause menu: Resume, phase-sensitive Reset, and Back to Menu (the latter
    /// two gated by the shared confirm prompt). Zero inspector wiring — resolves its
    /// collaborators via FindFirstObjectByType, same pattern ShopLoop itself uses.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] private KeyCode _toggleKey = KeyCode.Escape;

        private ShopLoop _loop;
        private BenchStation _bench;
        private Canvas _canvas;
        private ConfirmDialog _confirm;
        private Button _resetButton;
        private Text _resetLabel;

        public bool IsPaused { get; private set; }

        private void Awake()
        {
            _loop  = FindFirstObjectByType<ShopLoop>(FindObjectsInactive.Include);
            _bench = FindFirstObjectByType<BenchStation>(FindObjectsInactive.Include);

            _canvas = UiFactory.CreateCanvas("PauseCanvas", new Vector2(1920f, 1080f));
            _canvas.sortingOrder = 1000;
            var root = _canvas.transform;

            var dimGo = UiFactory.CreatePanel(root, "Dim", Vector2.zero, Vector2.one);
            var dimImg = dimGo.AddComponent<Image>();
            dimImg.color = new Color(0f, 0f, 0f, 0.65f);
            dimImg.raycastTarget = true;

            var buttons = UiFactory.CreateVLayout(root, "Buttons", 16f);
            var brt = buttons.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0.5f);
            brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(420f, 240f);
            brt.anchoredPosition = Vector2.zero;
            buttons.childAlignment = TextAnchor.MiddleCenter;
            buttons.childForceExpandWidth = true;

            var resumeButton = UiFactory.CreateButton(buttons.transform, "ResumeButton", "Devam Et", 22);
            UiFactory.AddLayoutElement(resumeButton.gameObject, minHeight: 64f, flexibleHeight: 0f);
            resumeButton.onClick.AddListener(Resume);

            _resetButton = UiFactory.CreateButton(buttons.transform, "ResetButton", "Sıfırla", 22);
            UiFactory.AddLayoutElement(_resetButton.gameObject, minHeight: 64f, flexibleHeight: 0f);
            _resetLabel = _resetButton.GetComponentInChildren<Text>();
            _resetButton.onClick.AddListener(OnResetClicked);

            var menuButton = UiFactory.CreateButton(buttons.transform, "MenuButton", "Ana Menü", 22);
            UiFactory.AddLayoutElement(menuButton.gameObject, minHeight: 64f, flexibleHeight: 0f);
            menuButton.onClick.AddListener(() => _confirm.Show(
                "Ana menüye dönülsün mü? Bu bölümdeki ilerleme kaybolacak.", "Ana Menü", GoToMenu));

            _confirm = new ConfirmDialog(root);

            _canvas.transform.SetParent(transform, false);
            _canvas.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!Input.GetKeyDown(_toggleKey)) return;
            if (_confirm.IsOpen) { _confirm.Hide(); return; } // Esc backs out of the prompt, stays paused
            if (IsPaused) Resume(); else Pause();
        }

        private void Pause()
        {
            IsPaused = true;
            Time.timeScale = 0f;
            BenchHand.InputLocked = true;
            RefreshResetButton();
            _canvas.gameObject.SetActive(true);
            Debug.Log($"[PauseMenu] Paused (phase={(_loop != null ? _loop.Phase.ToString() : "none")}, timeScale={Time.timeScale})");
        }

        private void Resume()
        {
            _confirm.Hide();
            _canvas.gameObject.SetActive(false);
            BenchHand.InputLocked = false;
            Time.timeScale = 1f;
            IsPaused = false;
            Debug.Log("[PauseMenu] Resumed");
        }

        private void OnResetClicked()
        {
            if (_loop == null) return;

            if (_loop.Phase == ShopPhase.Brewing)
            {
                if (_bench == null) return;
                _confirm.Show("Tezgâh sıfırlansın mı? Otlar, imbik ve kazan boşalacak.", "Sıfırla", () =>
                {
                    _bench.ResetBench();
                    Debug.Log("[PauseMenu] Bench reset");
                    Resume();
                });
            }
            else if (_loop.Phase != ShopPhase.Done)
            {
                _confirm.Show("Bu müşteri baştan başlasın mı?", "Baştan Başlat", () =>
                {
                    _loop.RestartCurrentChapter();
                    Resume();
                });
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

                default: // Done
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
