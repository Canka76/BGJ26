using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// Grab the mortar by clicking its body; while held, hold RMB and move the mouse to
    /// tilt it opposite the drag. Past the opening threshold the sealed lid exposes the
    /// mouth and loose contents pour out under ordinary physics.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(MortarBowl))]
    public sealed class MortarHandling : MonoBehaviour, IBenchGrabbable
    {
        [SerializeField] private Collider2D _grabCollider;
        [SerializeField] private float _degreesPerPixel = 0.25f;
        [SerializeField] private float _maxTilt = 110f;
        [SerializeField] private float _tiltOpensAt = 60f;
        [SerializeField] private float _springBackSpeed = 6f;
        [SerializeField] private float _followSpeed = 20f;

        private Rigidbody2D _body;
        private MortarBowl _bowl;
        private Vector3 _restPosition;
        private float _tiltAccumX;
        private float _currentAngle;
        private Vector2 _localGrabOffset;
        private bool _held;
        private int _grabFrame;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _bowl = GetComponent<MortarBowl>();
            _restPosition = transform.position;
        }

        private void OnMouseDown()
        {
            if (BenchHand.Blocked) return;
            if (BenchHand.Instance == null || BenchHand.Instance.State != HandState.Empty) return;
            BenchHand.Instance.TryClaim(HandState.HoldingMortar, this);
        }

        public void OnGrabbed()
        {
            _held = true;
            _grabFrame = Time.frameCount;
            _tiltAccumX = 0f;
            _localGrabOffset = ComputeLocalGrabOffset(_body.position, BenchHand.Instance.CursorWorld, _currentAngle);
        }

        public void OnReleased()
        {
            _held = false;
        }

        /// <summary>Snaps the mortar back to its spawn pose and clears any in-progress tilt.
        /// Sets the transform directly as well as the body: this runs while Time.timeScale is 0,
        /// so FixedUpdate's MovePosition will not apply before the player sees the result.</summary>
        public void ResetToRest()
        {
            _held = false;
            _tiltAccumX = 0f;
            _currentAngle = 0f;
            _bowl.SetLidOpen(false);
            _body.position = _restPosition;
            _body.rotation = 0f;
            transform.position = _restPosition;
            transform.rotation = Quaternion.identity;
        }

        private void Update()
        {
            if (BenchHand.InputLocked) return;

            // OnMouseDown fires before Update, so GetMouseButtonDown(0) is still true
            // the instant we were claimed; skip the release check on the grab frame.
            if (_held && Time.frameCount != _grabFrame
                && Input.GetMouseButtonDown(0) && !BenchHand.Blocked)
            {
                BenchHand.Instance.Release();
                return;
            }

            if (_held && Input.GetMouseButton(1))
            {
                _tiltAccumX += Input.GetAxis("Mouse X") * 100f; // raw pixel-ish delta
            }

            float targetAngle = _held && Input.GetMouseButton(1)
                ? Mathf.Clamp(-_tiltAccumX * _degreesPerPixel, -_maxTilt, _maxTilt)
                : 0f;

            _currentAngle = Mathf.Lerp(_currentAngle, targetAngle, 1f - Mathf.Exp(-_springBackSpeed * Time.deltaTime));
            _bowl.SetLidOpen(Mathf.Abs(_currentAngle) >= _tiltOpensAt);
        }

        private void FixedUpdate()
        {
            // The body stays Dynamic: MovePosition/MoveRotation drive it while held
            // (overriding gravity each step), and once released it free-falls under
            // ordinary physics — there's no floor collider in this scene for it to
            // settle on, so it keeps falling until BenchRespawn's bounds check
            // teleports it home. BenchRespawn (on the Mortar GameObject) is the only
            // thing that ever moves it once released, and only if it actually leaves
            // the table.
            if (!_held) return;

            Vector2 targetPos = ComputeDragTarget(BenchHand.Instance.CursorWorld, _localGrabOffset, _currentAngle);
            Vector2 next = Vector2.Lerp(_body.position, targetPos, 1f - Mathf.Exp(-_followSpeed * Time.fixedDeltaTime));
            _body.MovePosition(next);
            _body.MoveRotation(_currentAngle);
        }

        /// <summary>
        /// The vector from the cursor to the body's pivot at the moment of grab,
        /// expressed in the body's own (unrotated) local frame. The clickable collider
        /// doesn't sit on the pivot (it's shifted up over the rim, see demo_Scene), so
        /// without this the pivot would snap onto the cursor instead of keeping the
        /// actual point the player clicked under the mouse.
        /// </summary>
        public static Vector2 ComputeLocalGrabOffset(Vector2 bodyPosition, Vector2 cursorWorld, float bodyAngleDegrees)
        {
            Vector2 worldOffset = bodyPosition - cursorWorld;
            return Quaternion.AngleAxis(-bodyAngleDegrees, Vector3.forward) * worldOffset;
        }

        /// <summary>
        /// Re-expands a <see cref="ComputeLocalGrabOffset"/> result back to world space
        /// at the current tilt angle and adds it to the cursor, giving this frame's
        /// follow target for the body's pivot.
        /// </summary>
        public static Vector2 ComputeDragTarget(Vector2 cursorWorld, Vector2 localGrabOffset, float bodyAngleDegrees)
        {
            Vector2 worldOffset = Quaternion.AngleAxis(bodyAngleDegrees, Vector3.forward) * localGrabOffset;
            return cursorWorld + worldOffset;
        }
    }
}
