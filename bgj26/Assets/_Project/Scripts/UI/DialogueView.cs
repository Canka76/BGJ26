using System;
using System.Collections.Generic;
using BGJ26.Audio;
using BGJ26.Story;
using UnityEngine;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// Renders dialogue using the scene's authored canvas and its fixed pool of four
    /// choice buttons. The hierarchy and layout are edited outside Play Mode.
    /// </summary>
    public sealed class DialogueView : MonoBehaviour
    {
        private const int ChoicePoolSize = 4;

        public event Action OnAdvance;
        public event Action<int> OnChoose;

        [SerializeField] private Text _speakerLabel;
        [SerializeField] private Text _bodyLabel;
        [SerializeField] private Button _continueButton;
        [SerializeField] private Button[] _choiceButtons;
        [SerializeField] private Text[] _choiceLabels;
        [SerializeField] private Canvas _canvas;

        [SerializeField] private GameObject _gazetePanel;
        [SerializeField] private Image _gazeteImage;
        [SerializeField] private Button _gazeteTapButton;
        private Dictionary<string, Sprite> _gazeteSprites;

        private void Awake()
        {
            UnityEngine.Events.UnityAction advance = () =>
            {
                ShopAudio.PlayEffect("DefaultClick");
                OnAdvance?.Invoke();
            };
            _continueButton.onClick.AddListener(advance);
            _gazeteTapButton.onClick.AddListener(advance);
            for (int i = 0; i < ChoicePoolSize; i++)
            {
                int index = i;
                _choiceButtons[i].onClick.AddListener(() =>
                {
                    ShopAudio.PlayEffect("DefaultClick");
                    OnChoose?.Invoke(index);
                });
            }

            _gazeteSprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            foreach (var s in Resources.LoadAll<Sprite>("Newspapers"))
                _gazeteSprites[s.name] = s;
        }

        /// <summary>Populates the view from the runtime state without allocating.</summary>
        public void Render(DialogueRuntime rt)
        {
            if (rt?.Current == null) return;

            if (rt.Current.kindEnum == NodeKind.Gazete)
            {
                ShowGazete(rt.Current);
                return;
            }
            HideGazete();

            _speakerLabel.text = string.IsNullOrEmpty(rt.Current.speaker)
                ? string.Empty
                : rt.Current.speaker + ":";
            _bodyLabel.text = rt.Current.text ?? string.Empty;

            if (rt.CanAdvance)
            {
                _continueButton.gameObject.SetActive(true);
                for (int i = 0; i < ChoicePoolSize; i++)
                    _choiceButtons[i].gameObject.SetActive(false);
                return;
            }

            _continueButton.gameObject.SetActive(false);
            int count = rt.VisibleChoices.Count;
            for (int i = 0; i < ChoicePoolSize; i++)
            {
                bool show = i < count;
                _choiceButtons[i].gameObject.SetActive(show);
                if (show) _choiceLabels[i].text = rt.VisibleChoices[i].text ?? string.Empty;
            }
        }

        /// <summary>Full-screen newspaper: hides the normal dialogue panel, shows the named
        /// sprite (looked up by <see cref="StoryNode.gazete"/> id), tap-anywhere advances.</summary>
        private void ShowGazete(StoryNode node)
        {
            _continueButton.gameObject.SetActive(false);
            for (int i = 0; i < ChoicePoolSize; i++)
                _choiceButtons[i].gameObject.SetActive(false);

            Sprite sp = null;
            bool hasSprite = !string.IsNullOrEmpty(node.gazete) && _gazeteSprites.TryGetValue(node.gazete, out sp);
            _gazeteImage.enabled = hasSprite;
            if (hasSprite) _gazeteImage.sprite = sp;
            _gazetePanel.SetActive(true);
        }

        private void HideGazete() => _gazetePanel.SetActive(false);

        public void Show() => _canvas.gameObject.SetActive(true);
        public void Hide() => _canvas.gameObject.SetActive(false);

    }
}
