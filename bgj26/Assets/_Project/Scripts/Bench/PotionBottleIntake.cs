using UnityEngine;
using BGJ26.Potion;

namespace BGJ26.Bench
{
    /// <summary>
    /// Mouth trigger of the potion bottle. Catches <see cref="LiquidDroplet"/>s from
    /// <see cref="AlembicFaucet"/> and advances <see cref="BrewController.PourStep"/>.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class PotionBottleIntake : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _fillSprite;
        [SerializeField] private float _maxFillScaleY = 1f;
        [SerializeField] private int _dropsForFull = 20;

        private BrewController _brew;
        private int _dropCount;
        private Vector3 _baseLocalPos;
        private float _spriteHeight = 1f;
        private bool _initialized;

        private void InitVisual()
        {
            if (_initialized || _fillSprite == null) return;
            _initialized = true;
            _baseLocalPos = _fillSprite.transform.localPosition;
            _spriteHeight = _fillSprite.sprite != null ? _fillSprite.sprite.bounds.size.y : 1f;
        }

        public void Bind(BrewController brew)
        {
            InitVisual();
            _brew = brew;
            _dropCount = 0;
            UpdateFillVisual(Color.white);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var droplet = other.GetComponent<LiquidDroplet>();
            if (droplet == null) return;

            var sr = droplet.GetComponent<SpriteRenderer>();
            Color tint = sr != null ? sr.color : Color.white;
            droplet.ReturnToPool();

            if (_brew == null || !_brew.PourStep()) return;

            _dropCount++;
            UpdateFillVisual(tint);
        }

        private void UpdateFillVisual(Color tint)
        {
            if (_fillSprite == null) return;
            float t = Mathf.Clamp01(_dropCount / (float)Mathf.Max(1, _dropsForFull));
            float newScaleY = t * _maxFillScaleY;

            Vector3 s = _fillSprite.transform.localScale;
            s.y = newScaleY;
            _fillSprite.transform.localScale = s;

            // Keep bottom edge anchored at _baseLocalPos.y so it only grows upward.
            Vector3 p = _baseLocalPos;
            p.y += newScaleY * _spriteHeight * 0.5f;
            _fillSprite.transform.localPosition = p;

            if (_dropCount > 0) _fillSprite.color = tint;
        }
    }
}
