using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// While a leaf is being carried, it follows the cursor instead of falling — physics
    /// is switched off so the pestle/mortar colliders can't snag it mid-carry.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class CarriedFollow : MonoBehaviour, IBenchGrabbable
    {
        [SerializeField] private float _followSpeed = 25f;
        [SerializeField] private float _swayAmplitude = 0.05f;
        [SerializeField] private float _swaySpeed = 3f;

        private Rigidbody2D _body;
        private HerbLeaf _leaf;
        private Vector2 _lastPos;
        private bool _carrying;
        private int _grabFrame;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _leaf = GetComponent<HerbLeaf>();
        }

        public void OnGrabbed()
        {
            _carrying = true;
            _grabFrame = Time.frameCount;
            _body.simulated = false;
            _body.linearVelocity = Vector2.zero;
            _lastPos = transform.position;
        }

        public void OnReleased()
        {
            _carrying = false;
            _body.simulated = true;
            Vector2 velocity = ((Vector2)transform.position - _lastPos) / Mathf.Max(Time.deltaTime, 1e-4f);
            _body.linearVelocity = Vector2.ClampMagnitude(velocity, 6f);
        }

        private void Update()
        {
            if (BenchHand.InputLocked) return;
            if (!_carrying || BenchHand.Instance == null) return;

            Vector2 target = BenchHand.Instance.CursorWorld;
            target.y += Mathf.Sin(Time.time * _swaySpeed) * _swayAmplitude;

            float t = 1f - Mathf.Exp(-_followSpeed * Time.deltaTime);
            _lastPos = transform.position;
            transform.position = Vector2.Lerp(transform.position, target, t);

            // LMB releases the carry; RMB cancels it outright. Skip the grab frame
            // itself — OnMouseDown fires before Update, so GetMouseButtonDown(0) is
            // still true the instant we were claimed, which would otherwise drop us
            // on the same click that picked us up.
            if (Time.frameCount == _grabFrame) return;
            if (Input.GetMouseButtonDown(0) && !BenchHand.Blocked)
            {
                BenchHand.Instance.Release();
            }
            else if (Input.GetMouseButtonDown(1))
            {
                BenchHand.Instance.Release();
                if (_leaf != null) _leaf.Despawn();
            }
        }
    }
}
