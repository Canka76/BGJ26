using System;
using UnityEngine;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// Reusable yes/no confirm prompt. Plain C# (not a MonoBehaviour) built once through
    /// UiFactory and owned by whichever view shows it — same code-builds-its-own-uGUI
    /// approach as DialogueView, so nothing needs inspector wiring.
    /// </summary>
    public sealed class ConfirmDialog
    {
        private readonly GameObject _root;
        private readonly Text _message;
        private readonly Button _confirmButton;
        private readonly Text _confirmLabel;

        public bool IsOpen => _root.activeSelf;

        public ConfirmDialog(Transform parent)
        {
            _root = UiFactory.CreatePanel(parent, "ConfirmDialog", Vector2.zero, Vector2.one);
            var dim = _root.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.75f);
            dim.raycastTarget = true;

            var panelGo = UiFactory.CreatePanel(_root.transform, "Panel",
                                                new Vector2(0.3f, 0.38f), new Vector2(0.7f, 0.62f));
            var panelImg = panelGo.AddComponent<Image>();
            panelImg.color = new Color(0.08f, 0.08f, 0.08f, 0.97f);

            var vLayout = UiFactory.CreateVLayout(panelGo.transform, "Content", 16f);
            var vrt = vLayout.GetComponent<RectTransform>();
            vrt.anchorMin = Vector2.zero;
            vrt.anchorMax = Vector2.one;
            vrt.offsetMin = new Vector2(24f, 16f);
            vrt.offsetMax = new Vector2(-24f, -16f);
            vLayout.childAlignment = TextAnchor.MiddleCenter;
            vLayout.childForceExpandWidth = true;

            _message = UiFactory.CreateLabel(vLayout.transform, "Message", "", 24);
            _message.alignment = TextAnchor.MiddleCenter;
            UiFactory.AddLayoutElement(_message.gameObject, minHeight: 60f, flexibleHeight: 1f);

            _confirmButton = UiFactory.CreateButton(vLayout.transform, "ConfirmButton", "", 20);
            UiFactory.AddLayoutElement(_confirmButton.gameObject, minHeight: 54f, flexibleHeight: 0f);
            _confirmLabel = _confirmButton.GetComponentInChildren<Text>();

            var cancelButton = UiFactory.CreateButton(vLayout.transform, "CancelButton", "Vazgeç", 20);
            UiFactory.AddLayoutElement(cancelButton.gameObject, minHeight: 54f, flexibleHeight: 0f);
            cancelButton.onClick.AddListener(Hide);

            _root.SetActive(false);
        }

        /// <summary>Shows the prompt with the given message/confirm label, wiring onConfirm fresh each time.</summary>
        public void Show(string message, string confirmLabel, Action onConfirm)
        {
            _message.text = message;
            _confirmLabel.text = confirmLabel;
            _confirmButton.onClick.RemoveAllListeners();
            _confirmButton.onClick.AddListener(() => { Hide(); onConfirm?.Invoke(); });
            _root.SetActive(true);
        }

        public void Hide() => _root.SetActive(false);
    }
}
