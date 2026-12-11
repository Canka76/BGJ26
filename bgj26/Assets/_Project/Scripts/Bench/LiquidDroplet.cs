using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// A single pooled liquid droplet spawned by <see cref="AlembicFaucet"/>.
    /// Falls under 2D gravity into <see cref="PotionBottleIntake"/> or despawns below the table.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class LiquidDroplet : MonoBehaviour
    {
        [SerializeField] private float _despawnY = -5f;

        private Rigidbody2D _body;
        private SpriteRenderer _renderer;
        private LiquidDropletPool _pool;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _renderer = GetComponent<SpriteRenderer>();
        }

        public void Launch(Vector2 position, Color tint, LiquidDropletPool pool)
        {
            _pool = pool;
            transform.position = position;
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
                ReturnToPool();
        }
    }
}
