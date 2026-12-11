using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// Reports pointer drag movement as local-space pixel deltas.
    /// Attach to any Image (raycastTarget=true) inside a Canvas.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class DragGesture : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        /// <summary>Local-space pixel delta since the previous pointer sample.</summary>
        public event Action<Vector2> Dragged;

        private RectTransform _rect;
        private Vector2 _last;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (ToLocal(eventData, out var p))
                _last = p;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!ToLocal(eventData, out var p)) return;
            Vector2 d = p - _last;
            _last = p;
            Dragged?.Invoke(d);
        }

        private bool ToLocal(PointerEventData e, out Vector2 p) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rect, e.position, e.pressEventCamera, out p);
    }
}
