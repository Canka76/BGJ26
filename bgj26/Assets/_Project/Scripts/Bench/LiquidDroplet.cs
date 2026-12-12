using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// A single pooled liquid droplet spawned by <see cref="AlembicFaucet"/>.
    /// Falls under 2D gravity into <see cref="PotionBottleIntake"/> or despawns below the table.
    /// Stretches along its fall velocity so the stream reads as a falling liquid streak
    /// rather than a floating dot.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class LiquidDroplet : MonoBehaviour
    {
        [SerializeField] private float _despawnY = -5f;
        [SerializeField] private float _maxStretch = 1.8f;
        [SerializeField] private float _stretchPerSpeed = 0.12f;

        private Rigidbody2D _body;
        private SpriteRenderer _renderer;
        private LiquidDropletPool _pool;
        private Vector3 _baseScale;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _renderer = GetComponent<SpriteRenderer>();
            _baseScale = transform.localScale;
        }

        public void Launch(Vector2 position, Color tint, LiquidDropletPool pool)
        {
            _pool = pool;
            transform.position = position;
            transform.rotation = Quaternion.identity;
            transform.localScale = _baseScale;
            if (_renderer != null) _renderer.color = tint;
            if (_body != null)
            {
                _body.linearVelocity = Vector2.zero;
                _body.angularVelocity = 0f;
            }
            gameObject.SetActive(true);
        }

        public void ReturnToPool()
        {
            if (_pool != null)
                _pool.Return(this);
            else
                gameObject.SetActive(false);
        }

        private void Update()
        {
            if (transform.position.y < _despawnY)
            {
                ReturnToPool();
                return;
            }

            ApplyStreakVisual();
        }

        private void ApplyStreakVisual()
        {
            if (_body == null) return;

            Vector2 velocity = _body.linearVelocity;
            float speed = velocity.magnitude;
            float stretch = 1f + Mathf.Min(speed * _stretchPerSpeed, _maxStretch - 1f);
            float squash = 1f / Mathf.Sqrt(stretch);

            if (speed > 0.01f)
            {
                float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg - 90f;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }

            transform.localScale = new Vector3(_baseScale.x * squash, _baseScale.y * stretch, _baseScale.z);
        }
    }
}
