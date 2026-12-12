using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// Grab the pestle by its top and swing it; any hit on a leaf resting in the mortar
    /// crushes it to ground. Held, the body is Kinematic and follows the cursor
    /// directly (no force/spring to fight gravity or collisions); released, it becomes
    /// Dynamic again and falls under its own gravity. Rotation is frozen at all times —
    /// the pestle never tips over, held or falling.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PestleHammer : MonoBehaviour, IBenchGrabbable
    {
        [SerializeField] private Collider2D _grabCollider;
        [SerializeField] private Transform _grip;
        [SerializeField] private float _gravityScale = 3f;

        private Rigidbody2D _body;
        private bool _held;
        private int _grabFrame;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.gravityScale = _gravityScale;
            _body.constraints = RigidbodyConstraints2D.FreezeRotation;
        }

        private void OnMouseDown()
        {
            if (BenchHand.Blocked) return;
            if (BenchHand.Instance == null || BenchHand.Instance.State != HandState.Empty) return;
            BenchHand.Instance.TryClaim(HandState.HoldingPestle, this);
        }

        public void OnGrabbed()
        {
            _held = true;
            _grabFrame = Time.frameCount;
            _body.linearVelocity = Vector2.zero;
            _body.bodyType = RigidbodyType2D.Kinematic;
        }

        public void OnReleased()
        {
            _held = false;
            _body.bodyType = RigidbodyType2D.Dynamic;
        }

        private void Update()
        {
            // OnMouseDown fires before Update, so GetMouseButtonDown(0) is still true
            // the instant we were claimed; skip the release check on the grab frame.
            if (_held && Time.frameCount != _grabFrame
                && Input.GetMouseButtonDown(0) && !BenchHand.Blocked)
                BenchHand.Instance.Release();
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
