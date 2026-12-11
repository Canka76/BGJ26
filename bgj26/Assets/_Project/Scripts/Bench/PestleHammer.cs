using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// Grab the pestle by its top and swing it; a solid hit on a leaf resting in the
    /// mortar flips the leaf to ground. Released, it falls naturally and the sealed
    /// mortar lid keeps it from flying out mid-swing.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PestleHammer : MonoBehaviour, IBenchGrabbable
    {
        [SerializeField] private Collider2D _grabCollider;
        [SerializeField] private Collider2D _headCollider;
        [SerializeField] private Transform _grip;
        [SerializeField] private float _followStrength = 30f;
        [SerializeField] private float _maxSpeed = 8f;

        private Rigidbody2D _body;
        private bool _held;
        private int _grabFrame;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.mass = 1.2f;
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
        }

        public void OnReleased() => _held = false;

        private void Update()
        {
            // OnMouseDown fires before Update, so GetMouseButtonDown(0) is still true
            // the instant we were claimed; skip the release check on the grab frame.
            if (_held && Time.frameCount != _grabFrame
                && Input.GetMouseButtonDown(0) && !BenchHand.PointerOverUi)
                BenchHand.Instance.Release();
        }

        private void FixedUpdate()
        {
            if (!_held || BenchHand.Instance == null || _grip == null) return;

            Vector2 target = BenchHand.Instance.CursorWorld;
            Vector2 toTarget = target - (Vector2)_grip.position;
            Vector2 velocity = Vector2.ClampMagnitude(toTarget / Time.fixedDeltaTime * (_followStrength * Time.fixedDeltaTime), _maxSpeed);
            _body.linearVelocity = velocity;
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
