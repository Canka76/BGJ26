using BGJ26.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// Start menu: header art slot (falls back to a text title), Play, and Exit (behind the
    /// shared confirm prompt). Builds its own canvas in Awake, same pattern as DialogueView.
    /// No Settings button — Settings is out of scope.
    /// </summary>
    public sealed class StartMenuView : MonoBehaviour
    {
        [SerializeField] private Sprite  _headerSprite;
        [SerializeField] private string  _titleText  = "bgj26";
        [SerializeField] private Vector2 _headerSize = new Vector2(900f, 260f);

        private Canvas _canvas;
        private ConfirmDialog _confirm;

        private void Awake()
        {
            _canvas = UiFactory.CreateCanvas("StartMenuCanvas", new Vector2(1920f, 1080f));
            _canvas.sortingOrder = 0;
            var root = _canvas.transform;

            var bgGo = UiFactory.CreatePanel(root, "Background", Vector2.zero, Vector2.one);
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.06f, 0.05f, 0.08f, 1f);

            BuildHeader(root);

            var buttons = UiFactory.CreateVLayout(root, "Buttons", 16f);
            var brt = buttons.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0.5f);
            brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(420f, 150f);
            brt.anchoredPosition = Vector2.zero;
            buttons.childAlignment = TextAnchor.MiddleCenter;
            buttons.childForceExpandWidth = true;

            var playButton = UiFactory.CreateButton(buttons.transform, "PlayButton", "Oyna", 24);
            UiFactory.AddLayoutElement(playButton.gameObject, minHeight: 64f, flexibleHeight: 0f);
            playButton.onClick.AddListener(() => SceneManager.LoadScene(GameScenes.Game));

            var exitButton = UiFactory.CreateButton(buttons.transform, "ExitButton", "Çıkış", 24);
            UiFactory.AddLayoutElement(exitButton.gameObject, minHeight: 64f, flexibleHeight: 0f);
            exitButton.onClick.AddListener(() => _confirm.Show("Oyundan çıkılsın mı?", "Çık", GameScenes.Quit));

            _confirm = new ConfirmDialog(root);

            _canvas.transform.SetParent(transform, false);
        }

        private void BuildHeader(Transform root)
        {
            if (_headerSprite != null)
            {
                var headerGo = new GameObject("Header");
                headerGo.transform.SetParent(root, false);
                var rt = headerGo.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.78f);
                rt.anchorMax = new Vector2(0.5f, 0.78f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = _headerSize;

                var img = headerGo.AddComponent<Image>();
                img.sprite = _headerSprite;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            else
            {
                var label = UiFactory.CreateLabel(root, "Header", _titleText, 72);
                label.alignment = TextAnchor.MiddleCenter;
                var rt = label.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.78f);
                rt.anchorMax = new Vector2(0.5f, 0.78f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = _headerSize;
            }
        }
    }
}
