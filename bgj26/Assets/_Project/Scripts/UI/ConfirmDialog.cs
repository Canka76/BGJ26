using System;
using BGJ26.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// Reusable yes/no confirm prompt. Hand-placed in the scene (root panel, message label,
    /// confirm button + its label, cancel button) and wired via the Inspector — one instance
    /// per view that needs it (StartMenuView, PauseMenu), since each view owns its own prompt
    /// placement/styling.
    ///
    /// This component must sit on an always-active object, never on the panel it references
    /// as `_root` — that panel must already be saved inactive in the scene. If the component
    /// lived on `_root` itself, Awake would never run while the panel starts inactive, so the
    /// cancel button would go unwired until the first Show() happened to activate it.
    /// </summary>
    public sealed class ConfirmDialog : MonoBehaviour
    {
        [SerializeField] private GameObject _root;
        [SerializeField] private TMP_Text _message;
        [SerializeField] private Button _confirmButton;
        [SerializeField] private TMP_Text _confirmLabel;
        [SerializeField] private Button _cancelButton;

        private Action _onConfirm;

        public bool IsOpen => _root != null && _root.activeSelf;

        private void Awake()
        {
            _cancelButton.onClick.AddListener(() => Dismiss(false));
        }

        /// <summary>Shows the prompt with the given message/confirm label, wiring onConfirm fresh each time.</summary>
        public void Show(string message, string confirmLabel, Action onConfirm)
        {
            _message.text = message;
            _confirmLabel.text = confirmLabel;
            _onConfirm = onConfirm;
            _confirmButton.onClick.RemoveAllListeners();
            _confirmButton.onClick.AddListener(() => Dismiss(true));
            if (_root != null) _root.SetActive(true);
        }

        private void Dismiss(bool confirmed)
        {
            ShopAudio.PlayEffect("GeneralButtonPress");
            Hide();
            if (confirmed) _onConfirm?.Invoke();
        }

        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
        }
    }
}
