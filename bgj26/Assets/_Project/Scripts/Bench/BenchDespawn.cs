using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// A leaf that is not carried, not resting in the mortar, and not consumed fades
    /// away after a delay. Falling off the table destroys it immediately.
    /// </summary>
    [RequireComponent(typeof(HerbLeaf))]
    public sealed class BenchDespawn : MonoBehaviour
    {
        [SerializeField] private float _despawnDelay = 6f;
        [SerializeField] private float _fadeDuration = 0.75f;
        [SerializeField] private float _tableBottomY = -4.5f;

        private HerbLeaf _leaf;
        private CarriedFollow _follow;
        private SpriteRenderer _renderer;
        private float _idleTimer;
        private bool _fading;
        private Vector3 _baseScale = Vector3.one;

        private void Awake()
        {
            _leaf     = GetComponent<HerbLeaf>();
            _follow   = GetComponent<CarriedFollow>();
            _renderer = GetComponentInChildren<SpriteRenderer>();
        }

        private void OnEnable()
        {
            _baseScale = transform.localScale;
            _idleTimer = 0f;
            ResetFade();
        }

        private void Update()
        {
            bool carried = BenchHand.Instance != null && BenchHand.Instance.Current == (IBenchGrabbable)_follow
                           && BenchHand.Instance.State == HandState.CarryingLeaf;

            if (carried || _leaf.InMortar)
            {
                _idleTimer = 0f;
                if (_fading) ResetFade();
                return;
            }

            if (transform.position.y < _tableBottomY)
            {
                _leaf.Despawn();
                return;
            }

            _idleTimer += Time.deltaTime;
            if (_idleTimer < _despawnDelay) return;

            float fadeT = (_idleTimer - _despawnDelay) / _fadeDuration;
            if (fadeT >= 1f)
            {
                _leaf.Despawn();
                return;
            }

            _fading = true;
            float a = 1f - fadeT;
            transform.localScale = _baseScale * a;
            if (_renderer != null)
            {
                var c = _renderer.color;
                _renderer.color = new Color(c.r, c.g, c.b, a);
            }
        }

        private void ResetFade()
        {
            _fading = false;
            transform.localScale = _baseScale;
            if (_renderer != null)
            {
                var c = _renderer.color;
                _renderer.color = new Color(c.r, c.g, c.b, 1f);
            }
        }

    }
}
