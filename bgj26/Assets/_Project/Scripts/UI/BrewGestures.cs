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

    /// <summary>
    /// Drag source that reports the GameObject it was released over, so one widget can
    /// be tipped into another (herb jar into the mortar, mortar spout into the alembic).
    /// Fades the widget while dragging so the gesture reads as "carrying" something.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class DragSource : MonoBehaviour,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>Opaque payload handed back on drop; the view decides what it means.</summary>
        public string Payload = string.Empty;

        /// <summary>Raised on release with the payload and whatever was under the pointer.</summary>
        public event Action<string, GameObject> Dropped;

        private Graphic _graphic;
        private float   _restAlpha = 1f;

        private void Awake()
        {
            _graphic = GetComponent<Graphic>();
            if (_graphic != null) _restAlpha = _graphic.color.a;
        }

        public void OnBeginDrag(PointerEventData eventData) => SetAlpha(_restAlpha * 0.45f);

        // Required so the EventSystem routes begin/end drag to this component at all.
        public void OnDrag(PointerEventData eventData) { }

        public void OnEndDrag(PointerEventData eventData)
        {
            SetAlpha(_restAlpha);
            Dropped?.Invoke(Payload, eventData.pointerCurrentRaycast.gameObject);
        }

        private void SetAlpha(float a)
        {
            if (_graphic == null) return;
            var c = _graphic.color;
            _graphic.color = new Color(c.r, c.g, c.b, a);
        }
    }
}
