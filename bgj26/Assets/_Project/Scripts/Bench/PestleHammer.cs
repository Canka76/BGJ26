using PrimeTween;
using UnityEngine;
namespace BGJ26.Bench
{
    /// <summary>
    /// Grab the pestle by its top and swing it; any hit on a leaf resting in the mortar
    /// crushes it to ground. Held, the body is Kinematic and follows the cursor
    /// directly (no force/spring to fight gravity or collisions); released, it becomes
    /// Dynamic again and falls under its own gravity. While held, the mortar is pinned
    /// Kinematic too (so grinding doesn't knock it around) and any drift in the
    /// pestle's own rotation eases back to upright on all 3 axes.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PestleHammer : MonoBehaviour, IBenchGrabbable
    {
        [SerializeField] private Collider2D _grabCollider;
        [SerializeField] private Transform _grip;
        [SerializeField] private float _gravityScale = 3f;
        [SerializeField] private float _rotationResetDuration = 0.15f;

        private Rigidbody2D _body;
        private bool _held;
        private int _grabFrame;
        private Tween _rotationResetTween;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.gravityScale = _gravityScale;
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
            _body.linearVelocity = Vector2.zero;
            _body.angularVelocity = 0f;
            _body.bodyType = RigidbodyType2D.Kinematic;
            MortarHandling.Instance?.SetPinned(true);

            if (_rotationResetTween.isAlive) _rotationResetTween.Stop();

            // X/Y never matter to 2D physics, so they're safe to drive straight through
            // the transform; Z is the Rigidbody2D's own rotation, so it goes through
            // MoveRotation instead of being overwritten the next physics step.
            Vector3 startEuler = NormalizeEuler(transform.localEulerAngles);
            _rotationResetTween = Tween.Custom(this, 0f, 1f, _rotationResetDuration, (self, t) =>
            {
                Vector3 e = Vector3.LerpUnclamped(startEuler, Vector3.zero, t);
                Vector3 cur = self.transform.localEulerAngles;
                self.transform.localEulerAngles = new Vector3(e.x, e.y, cur.z);
                self._body.MoveRotation(e.z);
            }, Ease.OutQuad);
        }

        public void OnReleased()
        {
            _held = false;
            _body.bodyType = RigidbodyType2D.Dynamic;
            MortarHandling.Instance?.SetPinned(false);
            if (_rotationResetTween.isAlive) _rotationResetTween.Stop();
        }

        private static Vector3 NormalizeEuler(Vector3 euler)
        {
            euler.x = NormalizeAngle(euler.x);
            euler.y = NormalizeAngle(euler.y);
            euler.z = NormalizeAngle(euler.z);
            return euler;
        }

        private static float NormalizeAngle(float degrees)
        {
            degrees %= 360f;
            return degrees > 180f ? degrees - 360f : degrees;
        }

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

            Vector2 delta = BenchHand.Instance.CursorWorld - (Vector2)_grip.position;
            _body.MovePosition(_body.position + delta);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            var leaf = collision.collider.GetComponent<HerbLeaf>();
            if (leaf == null || !leaf.InMortar) return;
            leaf.TakeHit();
        }
    }
}
