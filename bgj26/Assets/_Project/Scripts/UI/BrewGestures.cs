using System;
using UnityEngine;
using UnityEngine.EventSystems;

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

    /// <summary>
    /// Reports absolute degrees swept around the widget centre, for a swirl/mortar gesture.
    /// Attach to any Image (raycastTarget=true) inside a Canvas.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SwirlGesture : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        /// <summary>Absolute degrees swept around the widget centre since the previous sample.</summary>
        public event Action<float> Swept;

        private const float DeadZonePixels = 12f;

        private RectTransform _rect;
        private Vector2 _lastDir;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _lastDir = Vector2.zero;
            if (ToLocal(eventData, out var p) && p.magnitude >= DeadZonePixels)
                _lastDir = p.normalized;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!ToLocal(eventData, out var p)) return;

            if (p.magnitude < DeadZonePixels)
            {
                _lastDir = Vector2.zero;
                return;
            }

            var dir = p.normalized;

            if (_lastDir == Vector2.zero)
            {
                _lastDir = dir;
                return;
            }

            float deg = Mathf.Abs(Vector2.SignedAngle(_lastDir, dir));
            _lastDir = dir;

            // Guard against 180-degree flip artefact
            if (deg > 90f) return;

            Swept?.Invoke(deg);
        }

        private bool ToLocal(PointerEventData e, out Vector2 p) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rect, e.position, e.pressEventCamera, out p);
    }
}
