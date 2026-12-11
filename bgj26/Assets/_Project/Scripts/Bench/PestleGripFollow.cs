using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// Alternative to <see cref="PestleHammer"/>: locks the grip point directly to the
    /// cursor with gravity and rotation disabled while held, restoring dynamic fall on release.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PestleGripFollow : MonoBehaviour, IBenchGrabbable
    {
        [SerializeField] private Collider2D _headCollider;
        [SerializeField] private Transform _grip;
        [SerializeField] private float _gravityScale = 3f;

        private Rigidbody2D _body;
        private bool _held;
        private int _grabFrame;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.useAutoMass = false;
            _body.mass = 1.2f;
            _body.angularDamping = 2f;
            _body.bodyType = RigidbodyType2D.Dynamic;
            _body.gravityScale = _gravityScale;

            if (_headCollider != null)
            {
                _body.centerOfMass = (Vector2)transform.InverseTransformPoint(
                    _headCollider.transform.TransformPoint(_headCollider.offset));
            }
        }

        private void OnMouseDown()
        {
            if (BenchHand.PointerOverUi) return;
            if (BenchHand.Instance == null || BenchHand.Instance.State != HandState.Empty) return;
            BenchHand.Instance.TryClaim(HandState.HoldingPestle, this);
        }

        public void OnGrabbed()
        {
            _held = true;
            _grabFrame = Time.frameCount;
            _body.gravityScale = 0f;
            _body.linearVelocity = Vector2.zero;
            _body.angularVelocity = 0f;
            _body.freezeRotation = true;
        }

        public void OnReleased()
        {
            _held = false;
            _body.gravityScale = _gravityScale;
            _body.freezeRotation = false;
        }

        private void Update()
        {
            if (_held && Time.frameCount != _grabFrame
                && Input.GetMouseButtonDown(0) && !BenchHand.PointerOverUi)
            {
                BenchHand.Instance.Release();
            }
        }

        private void FixedUpdate()
        {
            if (!_held || BenchHand.Instance == null || _grip == null) return;

            Vector2 delta = BenchHand.Instance.CursorWorld - (Vector2)_grip.position;
            _body.MovePosition(_body.position + delta);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            var leaf = collision.collider.GetComponent<HerbLeaf>();
            if (leaf == null || !leaf.InMortar) return;

            float impulse = 0f;
            for (int i = 0; i < collision.contactCount; i++)
                impulse += collision.GetContact(i).normalImpulse;

            leaf.TakeHit(impulse);
        }
    }
}
