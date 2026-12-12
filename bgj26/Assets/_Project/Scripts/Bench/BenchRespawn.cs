using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// Returns an object to its rest transform when it touches a killzone trigger, or
    /// — if a ground collider is assigned — after it spends <see cref="_airborneDelay"/>
    /// seconds off the ground while not held (e.g. the mortar flying off the table).
    /// </summary>
    public sealed class BenchRespawn : MonoBehaviour
    {
        private const string KillzoneTag = "Killzone";

        [SerializeField] private Collider2D _groundCollider;
        [SerializeField] private float _airborneDelay = 5f;

        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private Rigidbody2D _body;
        private IBenchGrabbable _grabbable;
        private float _airborneTime;

        private void Awake()
        {
            _restPosition = transform.position;
            _restRotation = transform.rotation;
            _body = GetComponent<Rigidbody2D>();
            _grabbable = GetComponent<IBenchGrabbable>();
        }

        private void Update()
        {
            if (_groundCollider == null || _body == null) return;

            bool held = _grabbable != null && BenchHand.Instance != null
                && ReferenceEquals(BenchHand.Instance.Current, _grabbable);
            if (held || _body.IsTouching(_groundCollider))
            {
                _airborneTime = 0f;
                return;
            }

            _airborneTime += Time.deltaTime;
            if (_airborneTime >= _airborneDelay) Respawn();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag(KillzoneTag)) return;
            Respawn();
        }

        private void Respawn()
        {
            _airborneTime = 0f;
            transform.position = _restPosition;
            transform.rotation = _restRotation;
            if (_body != null)
            {
                _body.linearVelocity = Vector2.zero;
                _body.angularVelocity = 0f;
            }
        }
    }
}
