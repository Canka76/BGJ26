using BGJ26.Audio;
using BGJ26.Bench;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// Full-screen recipe/tutorial book: a fixed, static set of page sprites (no text
    /// rendering — pages are pre-made images) shown two at a time, like an open book spread,
    /// and flipped a spread at a time with Prev/Next. Opened via a persistent corner icon or
    /// the Tab hotkey; Esc closes it. Hand-placed in the scene — this script only wires the
    /// buttons/images and owns the page-flip logic; the canvas, icon, panel, and page images
    /// are built and styled in the Editor.
    ///
    /// Being full-screen, it pauses exactly like PauseMenu (Time.timeScale = 0,
    /// BenchHand.InputLocked = true). Opening also releases whatever BenchHand is holding,
    /// same as ResetBench — a held pestle/mortar must not be left dragging once input is locked.
    ///
    /// Mutual exclusion with PauseMenu: Show() refuses to open while something else already
    /// holds BenchHand.InputLocked (i.e. the pause menu is up) — Update's key checks run every
    /// frame regardless of which canvas is visually on top, so without this guard Tab could
    /// open the book behind the pause canvas and PauseMenu.Resume() would later clear the lock
    /// out from under it. PauseMenu itself treats an open book as the topmost overlay and
    /// closes it on Esc instead of pausing, and gates its own icon's click the same way.
    ///
    /// This component must sit on an always-active object, never on `_content` — `_content`
    /// must already be saved inactive in the scene. If the component lived on `_content`
    /// itself, Awake (and the Tab hotkey in Update) would never run while it starts inactive.
    /// </summary>
    public sealed class BookView : MonoBehaviour
    {
        [SerializeField] private KeyCode _toggleKey = KeyCode.Tab;
        [SerializeField] private Sprite[] _pages = System.Array.Empty<Sprite>();

        [SerializeField] private Button _iconButton;
        [SerializeField] private GameObject _content;
        [SerializeField] private Image _leftPage;
        [SerializeField] private Image _rightPage;
        [SerializeField] private TMP_Text _pageLabel;
        [SerializeField] private Button _prevButton;
        [SerializeField] private Button _nextButton;
        [SerializeField] private Button _closeButton;

        private int _spreadStart; // index of the left page of the current spread; always even

        public bool IsOpen => _content != null && _content.activeSelf;

        private void Awake()
        {
            _iconButton.onClick.AddListener(Toggle);
            _prevButton.onClick.AddListener(() => ChangeSpread(-2));
            _nextButton.onClick.AddListener(() => ChangeSpread(2));
            _closeButton.onClick.AddListener(Hide);
        }

        private void Update()
        {
            if (!Input.GetKeyDown(_toggleKey)) return;
            Toggle();
        }

        private void Toggle()
        {
            if (IsOpen) Hide(); else Show();
        }

        public void Show()
        {
            if (!IsOpen && BenchHand.InputLocked) return; // something else (the pause menu) owns the screen
            if (!IsOpen) ShopAudio.PlayEffect("BookButtonPress");

            if (BenchHand.Instance != null) BenchHand.Instance.Release();
            BenchHand.InputLocked = true;
            Time.timeScale = 0f;
            _spreadStart = 0;
            RefreshSpread();
            _content.SetActive(true);
        }

        public void Hide()
        {
            if (IsOpen) ShopAudio.PlayEffect("BookButtonPress");
            _content.SetActive(false);
            BenchHand.InputLocked = false;
            Time.timeScale = 1f;
        }

        private void ChangeSpread(int delta)
        {
            int lastSpreadStart = _pages.Length == 0 ? 0 : ((_pages.Length - 1) / 2) * 2;
            int nextSpreadStart = Mathf.Clamp(_spreadStart + delta, 0, lastSpreadStart);
            if (nextSpreadStart != _spreadStart) ShopAudio.PlayEffect("BookButtonPress");
            _spreadStart = nextSpreadStart;
            RefreshSpread();
        }

        private void RefreshSpread()
        {
            bool hasPages = _pages != null && _pages.Length > 0;
            Sprite left = hasPages && _spreadStart < _pages.Length ? _pages[_spreadStart] : null;
            Sprite right = hasPages && _spreadStart + 1 < _pages.Length ? _pages[_spreadStart + 1] : null;

            _leftPage.sprite = left;
            _leftPage.enabled = left != null;
            _rightPage.sprite = right;
            _rightPage.enabled = right != null;

            if (!hasPages)
            {
                _pageLabel.text = "—";
            }
            else
            {
                int lastShown = Mathf.Min(_spreadStart + 2, _pages.Length);
                _pageLabel.text = $"{_spreadStart + 1}-{lastShown} / {_pages.Length}";
            }

            _prevButton.interactable = hasPages && _spreadStart > 0;
            _nextButton.interactable = hasPages && _spreadStart + 2 < _pages.Length;
        }

        private void OnDisable()
        {
            if (!IsOpen) return;
            BenchHand.InputLocked = false;
            Time.timeScale = 1f;
        }
    }
}
