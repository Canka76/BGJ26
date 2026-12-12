using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// Click the mortar's body to grab it (toggle). While held, moving the mouse drags
    /// it around the bench; pressing LMB down and holding it switches to tilt mode
    /// (position freezes, mouse X tilts the bowl) until released. A quick tap of LMB
    /// instead — press and release faster than <see cref="_holdThreshold"/> — releases
    /// the grab. Past the opening threshold the sealed lid exposes the mouth and loose
    /// contents pour out under ordinary physics.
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
        [SerializeField] private float _holdThreshold = 0.2f;

        private Rigidbody2D _body;
        private MortarBowl _bowl;
        private float _tiltAccumX;
        private float _currentAngle;
        private Vector2 _localGrabOffset;
        private bool _held;
        private bool _wasTilting;
        private float _pressDownTime;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.bodyType = RigidbodyType2D.Kinematic;
            _bowl = GetComponent<MortarBowl>();
        }

        private void OnMouseDown()
        {
            if (BenchHand.PointerOverUi) return;
            if (BenchHand.Instance == null || BenchHand.Instance.State != HandState.Empty) return;
            BenchHand.Instance.TryClaim(HandState.HoldingMortar, this);
        }

        public void OnGrabbed()
        {
            _held = true;
            _wasTilting = false;
            _pressDownTime = Time.time;
            _tiltAccumX = 0f;

            // Stop whatever free-fall drift it had and resume precise cursor tracking.
            _body.bodyType = RigidbodyType2D.Kinematic;
            _body.linearVelocity = Vector2.zero;
            _body.angularVelocity = 0f;

            _localGrabOffset = ComputeLocalGrabOffset(_body.position, BenchHand.Instance.CursorWorld, _currentAngle);
        }

        public void OnReleased()
        {
            _held = false;

            // No scripted spring-back to a rest position: let gravity take over, same
            // as every other bench object. BenchRespawn is the only safety net now —
            // it only fires if this actually leaves the table bounds.
            _body.bodyType = RigidbodyType2D.Dynamic;
        }

        /// <summary>True once LMB has been held past <see cref="_holdThreshold"/> without releasing.</summary>
        private bool IsTilting => _held && Input.GetMouseButton(0) && Time.time - _pressDownTime >= _holdThreshold;

        private void Update()
        {
            if (!_held) return;

            if (Input.GetMouseButtonUp(0))
            {
                bool wasQuickClick = Time.time - _pressDownTime < _holdThreshold;
                if (wasQuickClick && !BenchHand.PointerOverUi)
                {
                    BenchHand.Instance.Release();
                    return;
                }
            }

            bool tilting = IsTilting;
            _tiltAccumX = tilting ? _tiltAccumX + Input.GetAxis("Mouse X") * 100f : 0f; // raw pixel-ish delta

            float targetAngle = tilting
                ? Mathf.Clamp(-_tiltAccumX * _degreesPerPixel, -_maxTilt, _maxTilt)
                : 0f;

            _currentAngle = Mathf.Lerp(_currentAngle, targetAngle, 1f - Mathf.Exp(-_springBackSpeed * Time.deltaTime));
            _bowl.SetLidOpen(Mathf.Abs(_currentAngle) >= _tiltOpensAt);
        }

        private void FixedUpdate()
        {
            if (!_held) return;

            bool tilting = IsTilting;
            if (!tilting)
            {
                if (_wasTilting)
                {
                    // Tilt gesture just ended: re-anchor to the cursor's current spot so
                    // translation resumes smoothly instead of snapping to wherever the
                    // cursor drifted to while position was frozen.
                    _localGrabOffset = ComputeLocalGrabOffset(_body.position, BenchHand.Instance.CursorWorld, _currentAngle);
                }

                Vector2 targetPos = ComputeDragTarget(BenchHand.Instance.CursorWorld, _localGrabOffset, _currentAngle);
                Vector2 next = Vector2.Lerp(_body.position, targetPos, 1f - Mathf.Exp(-_followSpeed * Time.fixedDeltaTime));
                _body.MovePosition(next);
            }

            _body.MoveRotation(_currentAngle);
            _wasTilting = tilting;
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
