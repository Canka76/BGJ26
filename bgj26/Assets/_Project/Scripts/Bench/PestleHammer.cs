using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// Grab the pestle by its top and swing it; a solid hit on a leaf resting in the
    /// mortar flips the leaf to ground. Released, the sealed mortar lid keeps it from
    /// flying out mid-swing.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PestleHammer : MonoBehaviour, IBenchGrabbable
    {
        [SerializeField] private Collider2D _grabCollider;
        [SerializeField] private Collider2D _headCollider;
        [SerializeField] private Transform _grip;
        [SerializeField] private float _followStrength = 120f;
        [SerializeField] private float _followDamping = 24f;
        [SerializeField] private float _maxForce = 600f;
        [SerializeField] private float _gravityScale = 3f;

        private Rigidbody2D _body;
        private bool _held;
        private int _grabFrame;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.useAutoMass = false; // auto mass would otherwise overwrite mass/centerOfMass below
            _body.mass = 1.2f;
            _body.angularDamping = 2f;

            // The pestle must always be a free-falling dynamic body: holding it is done
            // with forces, never by overriding bodyType/velocity, so gravity keeps
            // acting on it at every moment, both while held and after release.
            _body.bodyType = RigidbodyType2D.Dynamic;
            _body.gravityScale = _gravityScale;

            // Bias the center of mass toward the head. Combined with holding the grip
            // (top) in FixedUpdate via a force rather than teleporting it, this gives
            // gravity a torque arm while held, so the pestle hangs head-down like a
            // pendulum. It does nothing for orientation once released — gravity alone
            // never produces torque about the center of mass it acts through.
            if (_headCollider != null)
                _body.centerOfMass = (Vector2)transform.InverseTransformPoint(
                    _headCollider.transform.TransformPoint(_headCollider.offset));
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

            // Spring-damper force at the grip point (not the center of mass): this is
            // what gives gravity something to pull against, so the head-heavy body
            // rotates to hang below the grip instead of just translating in place.
            Vector2 target = BenchHand.Instance.CursorWorld;
            Vector2 toTarget = target - (Vector2)_grip.position;
            Vector2 gripVelocity = _body.GetPointVelocity(_grip.position);
            Vector2 force = toTarget * _followStrength - gripVelocity * _followDamping;

            // Cancel gravity's pull on the body (still applied at the grip, not the
            // center of mass) so the spring only has to correct drift, not also fight
            // the pestle's own weight — that weight keeps producing the righting
            // torque that swings the head down, it just no longer drags the grip
            // itself below the cursor.
            force -= Physics2D.gravity * (_body.gravityScale * _body.mass);

            force = Vector2.ClampMagnitude(force, _maxForce);
            _body.AddForceAtPosition(force, _grip.position, ForceMode2D.Force);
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
