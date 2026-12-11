using UnityEngine;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// One target emotion ring drawn on the scrying radar. Put this on the root of the
    /// emotion knob prefab. The root RectTransform must be centre-anchored (pivot and
    /// both anchors at 0.5) so BrewView can place it by anchoredPosition.
    /// </summary>
    public sealed class EmotionKnob : MonoBehaviour
    {
        [Tooltip("Ring image. Raycast Target must be off so it cannot eat radar drags.")]
        [SerializeField] private Image _ring;

        [Tooltip("Label showing the emotion name. Raycast Target off.")]
        [SerializeField] private Text _label;

        /// <summary>Places and labels the ring. diameterPx is already in canvas units.</summary>
        public void Bind(string displayName, Vector2 anchoredPosition, float diameterPx)
        {
            var rt = (RectTransform)transform;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta        = new Vector2(diameterPx, diameterPx);

            if (_label != null) _label.text = displayName;
            if (_ring  != null) _ring.raycastTarget = false;
        }
    }
}
