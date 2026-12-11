using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>Returns an object to its rest transform if it ever leaves the table bounds.</summary>
    public sealed class BenchRespawn : MonoBehaviour
    {
        [SerializeField] private float _minY = -3f;
        [SerializeField] private float _boundsX = 20f;

        private Vector3 _restPosition;
        private Quaternion _restRotation;
        private Rigidbody2D _body;

        private void Awake()
        {
            _restPosition = transform.position;
            _restRotation = transform.rotation;
            _body = GetComponent<Rigidbody2D>();
        }

        private void Update()
        {
            if (transform.position.y >= _minY && Mathf.Abs(transform.position.x) <= _boundsX) return;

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
