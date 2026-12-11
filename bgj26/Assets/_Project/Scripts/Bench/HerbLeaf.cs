using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// One leaf of a herb. Starts unground; a solid pestle hit while sitting in the
    /// mortar flips it to ground exactly once. Ground or not, whichever vessel it lands
    /// in first (mortar or alembic) decides its fate.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public sealed class HerbLeaf : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _renderer;
        [SerializeField] private Sprite _wholeSprite;
        [SerializeField] private Sprite _groundSprite;
        [SerializeField] private float _minCrushImpulse = 0.6f;

        public string HerbId { get; private set; }
        public bool   InMortar { get; set; }
        public bool   IsGround { get; private set; }

        private Rigidbody2D _body;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.mass = 0.05f;
            _body.linearDamping = 1.5f;
            _body.angularDamping = 2f;
            _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        /// <summary>Sets the herb identity and tint right after spawn.</summary>
        public void Initialize(string herbId, Color color)
        {
            HerbId   = herbId;
            IsGround = false;
            if (_renderer != null)
            {
                _renderer.color = color;
                if (_wholeSprite != null) _renderer.sprite = _wholeSprite;
            }
            name = "HerbLeaf_" + herbId;
        }

        /// <summary>
        /// A pestle hit of the given impulse. Only flips the leaf once, and only while
        /// it is resting in the mortar — hits anywhere else are ignored.
        /// </summary>
        public void TakeHit(float impulse)
        {
            if (IsGround || !InMortar) return;
            if (impulse < _minCrushImpulse) return;

            IsGround = true;
            if (_renderer != null && _groundSprite != null)
                _renderer.sprite = _groundSprite;
        }
    }
}
