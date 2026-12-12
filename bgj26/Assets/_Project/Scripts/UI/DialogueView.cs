using System;
using System.Collections.Generic;
using BGJ26.Story;
using UnityEngine;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// Builds its own uGUI hierarchy in Awake. Speaker label, body text, one continue button,
    /// and a fixed pool of four choice buttons (enabled/disabled per Render call, never rebuilt).
    /// </summary>
    public sealed class DialogueView : MonoBehaviour
    {
        private const int ChoicePoolSize = 4;

        public event Action OnAdvance;
        public event Action<int> OnChoose;

        private Text     _speakerLabel;
        private Text     _bodyLabel;
        private Button   _continueButton;
        private Button[] _choiceButtons;
        private Text[]   _choiceLabels;
        private Canvas   _canvas;

        private GameObject _gazetePanel;
        private Image      _gazeteImage;
        private Button     _gazeteTapButton;
        private Dictionary<string, Sprite> _gazeteSprites;

        private void Awake()
        {
            _canvas = UiFactory.CreateCanvas("DialogueCanvas", new Vector2(1920f, 1080f));
            _canvas.sortingOrder = 10;
            var root = _canvas.transform;

            // Background panel — bottom 42% of screen, full width
            var panel = UiFactory.CreatePanel(root, "DialoguePanel",
                                              new Vector2(0f, 0f), new Vector2(1f, 0.42f));
            var img = panel.AddComponent<Image>();
            img.color = new Color(0.05f, 0.05f, 0.05f, 0.88f);

            // Content layout inside the panel
            var vLayout = UiFactory.CreateVLayout(panel.transform, "Content", 10f);
            var vl = vLayout.GetComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(40, 40, 20, 20);
            vl.childForceExpandWidth  = true;
            vl.childForceExpandHeight = false;
            vl.childControlWidth      = true;
            vl.childControlHeight     = true;

            var vrt = vLayout.GetComponent<RectTransform>();
            vrt.anchorMin = Vector2.zero;
            vrt.anchorMax = Vector2.one;
            vrt.offsetMin = Vector2.zero;
            vrt.offsetMax = Vector2.zero;

            // Speaker name
            _speakerLabel = UiFactory.CreateLabel(vLayout.transform, "Speaker", "", 26);
            _speakerLabel.fontStyle = FontStyle.Bold;
            _speakerLabel.color     = new Color(1f, 0.85f, 0.5f);
            AddLayoutElement(_speakerLabel.gameObject, minHeight: 36f, flexibleHeight: 0f);

            // Body text — flexible so it takes remaining space
            _bodyLabel = UiFactory.CreateLabel(vLayout.transform, "Body", "", 22);
            _bodyLabel.alignment = TextAnchor.UpperLeft;
            _bodyLabel.supportRichText = true;
            AddLayoutElement(_bodyLabel.gameObject, minHeight: 60f, flexibleHeight: 1f);

            // Continue button
            _continueButton = UiFactory.CreateButton(vLayout.transform, "ContinueButton", "▶  Devam", 20);
            AddLayoutElement(_continueButton.gameObject, minHeight: 54f, flexibleHeight: 0f);
            _continueButton.onClick.AddListener(() => OnAdvance?.Invoke());

            // Choice button pool
            _choiceButtons = new Button[ChoicePoolSize];
            _choiceLabels  = new Text[ChoicePoolSize];
            for (int i = 0; i < ChoicePoolSize; i++)
            {
                int idx = i;
                var btn = UiFactory.CreateButton(vLayout.transform, $"Choice{i}", "", 20);
                AddLayoutElement(btn.gameObject, minHeight: 54f, flexibleHeight: 0f);
                btn.onClick.AddListener(() => OnChoose?.Invoke(idx));
                _choiceButtons[i] = btn;
                _choiceLabels[i]  = btn.GetComponentInChildren<Text>();
                btn.gameObject.SetActive(false);
            }

            _canvas.transform.SetParent(transform, false);

            // Gazete panel — full-screen newspaper image + tap-anywhere-to-continue hint.
            // Built last so it renders on top of the dialogue panel while active.
            _gazetePanel = UiFactory.CreatePanel(root, "GazetePanel", Vector2.zero, Vector2.one);
            _gazeteImage = _gazetePanel.AddComponent<Image>();
            _gazeteImage.preserveAspect = true;

            _gazeteTapButton = UiFactory.CreateButton(_gazetePanel.transform, "TapCatcher", "", 0);
            var tapRt = _gazeteTapButton.GetComponent<RectTransform>();
            tapRt.anchorMin = Vector2.zero;
            tapRt.anchorMax = Vector2.one;
            tapRt.offsetMin = Vector2.zero;
            tapRt.offsetMax = Vector2.zero;
            var tapImg = _gazeteTapButton.GetComponent<Image>();
            tapImg.color = new Color(0f, 0f, 0f, 0f); // invisible, still a raycast target
            _gazeteTapButton.onClick.AddListener(() => OnAdvance?.Invoke());

            var gazeteHint = UiFactory.CreateLabel(_gazetePanel.transform, "Hint", "Geçmek için tıklayın →", 18);
            gazeteHint.alignment = TextAnchor.LowerRight;
            var hintRt = gazeteHint.GetComponent<RectTransform>();
            hintRt.anchorMin = new Vector2(1f, 0f);
            hintRt.anchorMax = new Vector2(1f, 0f);
            hintRt.pivot     = new Vector2(1f, 0f);
            hintRt.sizeDelta = new Vector2(280f, 36f);
            hintRt.anchoredPosition = new Vector2(-20f, 20f);

            _gazetePanel.SetActive(false);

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

        private static void AddLayoutElement(GameObject go, float minHeight, float flexibleHeight)
        {
            var le = go.AddComponent<LayoutElement>();
            le.minHeight      = minHeight;
            le.flexibleHeight = flexibleHeight;
            le.flexibleWidth  = 1f;
        }
    }
}
