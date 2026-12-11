using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// One leaf of a herb. Starts unground; a solid pestle hit while sitting in the
    /// mortar breaks it into a burst of smaller ground fragments rented from
    /// <see cref="LeafFragmentPool"/>, and the struck leaf itself is consumed. Whole or
    /// fragment, whichever vessel it lands in first (mortar or alembic) decides its fate.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public sealed class HerbLeaf : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _renderer;
        [SerializeField] private Sprite _wholeSprite;
        [SerializeField] private Sprite _groundSprite;
        [SerializeField] private float _minCrushImpulse = 0.6f;
        [SerializeField] private int _minFragments = 3;
        [SerializeField] private int _maxFragments = 5;
        [SerializeField] private float _fragmentScale = 0.45f;
        [SerializeField, Min(0.01f)]
        private float _spriteDiameter = 1f;

        public string HerbId { get; private set; }
        public bool   InMortar { get; set; }
        public bool   IsGround { get; private set; }

        /// <summary>
        /// How much of a whole leaf this object is worth: 1 for a jar leaf, 1/N for one
        /// of the N fragments a crushed leaf bursts into. The alembic multiplies the
        /// grind concentration by it, so a random fragment count never changes what a
        /// leaf is worth in total.
        /// </summary>
        public float Portion { get; private set; } = 1f;

        /// <summary>Herb colour, kept so fragments can inherit it without a renderer.</summary>
        public Color Tint { get; private set; } = Color.white;

        /// <summary>Pool that owns this object; null for a jar-spawned leaf.</summary>
        public LeafFragmentPool Pool { get; internal set; }

        /// <summary>Body cached at Awake so bursting never calls GetComponent.</summary>
        public Rigidbody2D Body => _body;

        private Rigidbody2D _body;
        private CircleCollider2D _collider;

        private void OnValidate()
        {
            if (_collider == null) _collider = GetComponent<CircleCollider2D>();
            ApplySize(_renderer != null ? _renderer.sprite : _wholeSprite, 1f);
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.mass = 0.05f;
            _body.linearDamping = 1.5f;
            _body.angularDamping = 2f;
            _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            _collider = GetComponent<CircleCollider2D>();
            ApplySize(_renderer != null ? _renderer.sprite : _wholeSprite, 1f);
        }

        /// <summary>
        /// Keeps the collider glued to whatever is drawn. Stays in Simple draw mode
        /// (Sliced/Tiled silently ignore <c>size</c> on Tight-mesh sprites, which is
        /// Unity's import default) and instead normalizes: the collider's local radius
        /// is set to half the sprite's own native bounds, so after the same
        /// <paramref name="factor"/>-scaled <c>transform.localScale</c> is applied to
        /// both, the rendered sprite and the collider always land on the same world
        /// size — <see cref="_spriteDiameter"/> for a whole leaf, scaled down for a
        /// fragment or mid-fade — regardless of which sprite asset is assigned or its
        /// native pixel size.
        /// </summary>
        private void ApplySize(Sprite sprite, float factor)
        {
            float native = (sprite != null && sprite.bounds.size.x > 0.0001f)
                ? sprite.bounds.size.x
                : 1f;

            if (_collider != null) _collider.radius = native * 0.5f;

            float normalizedScale = _spriteDiameter / native;
            transform.localScale = Vector3.one * (normalizedScale * factor);
        }

        /// <summary>Sets the herb identity and tint right after spawn.</summary>
        public void Initialize(string herbId, Color color)
        {
            HerbId   = herbId;
            Tint     = color;
            IsGround = false;
            Portion  = 1f;
            InMortar = false;
            if (_renderer != null)
            {
                _renderer.color = color;
                if (_wholeSprite != null) _renderer.sprite = _wholeSprite;
            }
            ApplySize(_wholeSprite, 1f);
            name = "HerbLeaf_" + herbId;
        }

        /// <summary>
        /// Arms a pooled object as one fragment of a crushed leaf: already ground, worth
        /// <paramref name="portion"/> of a whole leaf, drawn small.
        /// </summary>
        public void InitializeFragment(string herbId, Color color, float portion)
        {
            HerbId   = herbId;
            Tint     = color;
            IsGround = true;
            Portion  = portion;
            InMortar = false;
            if (_renderer != null)
            {
                _renderer.color = color;
                if (_groundSprite != null) _renderer.sprite = _groundSprite;
            }
            ApplySize(_groundSprite, _fragmentScale);
            name = "HerbFragment_" + herbId;
        }

        /// <summary>Returns a pooled fragment to its pool; destroys a jar leaf.</summary>
        public void Despawn()
        {
            if (Pool != null)
            {
                Pool.Return(this);
                return;
            }
            Destroy(gameObject);
        }

        /// <summary>
        /// A pestle hit of the given impulse. Only lands once, and only while the leaf
        /// is resting in the mortar — hits anywhere else are ignored. A leaf that breaks
        /// is replaced by 3-5 ground fragments and consumed; fragments are created
        /// ground, so they never break again.
        /// </summary>
        public void TakeHit(float impulse)
        {
            if (IsGround || !InMortar) return;
            if (impulse < _minCrushImpulse) return;

            IsGround = true;
            if (_renderer != null && _groundSprite != null)
                _renderer.sprite = _groundSprite;

            var pool = LeafFragmentPool.Instance;
            if (pool == null)
            {
                // No pool in scene: stay a single ground leaf, resized to the new sprite.
                ApplySize(_groundSprite, 1f);
                return;
            }

            pool.Burst(this, Random.Range(_minFragments, _maxFragments + 1));
            Despawn();
        }
    }
}
