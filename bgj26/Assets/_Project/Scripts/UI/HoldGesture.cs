using UnityEngine;
using UnityEngine.EventSystems;

namespace BGJ26.UI
{
    /// <summary>
    /// Reports whether the pointer is being held down on the widget, for the alembic
    /// drip control (see BREWING_DESIGN.md §2D). Holding longer drips more.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class HoldGesture : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        /// <summary>True between pointer down and pointer up on this widget.</summary>
        public bool IsHeld { get; private set; }

        public void OnPointerDown(PointerEventData eventData) => IsHeld = true;
        public void OnPointerUp(PointerEventData eventData)   => IsHeld = false;

        // The EventSystem delivers pointer-up to whoever received the press, even when
        // released off the widget, so the only latch risk left is being disabled mid-hold.
        private void OnDisable() => IsHeld = false;
    }
}
