using BGJ26.Audio;
using UnityEngine;
using BGJ26.Potion;

namespace BGJ26.Bench
{
    /// <summary>
    /// Mouth trigger of the potion bottle. Catches <see cref="LiquidDroplet"/>s from
    /// <see cref="AlembicFaucet"/> and advances <see cref="BrewController.PourStep"/>.
    /// The fill sprite's top edge is clipped by the LiquidFill shader against a wavy
    /// line, driven by a _Fill property instead of transform scale, and blends drop
    /// colors with a damped "splash" kick on each landing.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class PotionBottleIntake : MonoBehaviour
    {
        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static readonly int WaveAmplitudeId = Shader.PropertyToID("_WaveAmplitude");
        private static readonly int WaveFrequencyId = Shader.PropertyToID("_WaveFrequency");
        private static readonly int WaveSpeedId = Shader.PropertyToID("_WaveSpeed");

        [SerializeField] private SpriteRenderer _fillSprite;
        [SerializeField] private float _maxFillScaleY = 1f;
        [SerializeField] private int _dropsForFull = 20;

        [Header("Liquid look (LiquidFill shader)")]
        [SerializeField] private float _waveAmplitude = 0.025f;
        [SerializeField] private float _waveFrequency = 7f;
        [SerializeField] private float _waveSpeed = 2.5f;
        [SerializeField] private float _splashStrength = 0.18f;
        [SerializeField] private float _splashFrequency = 20f;
        [SerializeField] private float _splashDamping = 7f;

        private BrewController _brew;
        private Material _fillMat;
        private int _dropCount;
        private bool _initialized;

        private float _targetFill;
        private float _splashOffset;
        private float _splashVelocity;
        private Color _blendedColor = Color.white;

        private void InitVisual()
        {
            if (_initialized || _fillSprite == null) return;
            _initialized = true;
            _fillMat = _fillSprite.material; // auto-instances on first access
            _fillMat.SetFloat(WaveFrequencyId, _waveFrequency);
        }

        public void Bind(BrewController brew)
        {
            InitVisual();
            _brew = brew;
            _dropCount = 0;
            _targetFill = 0f;
            _splashOffset = 0f;
            _splashVelocity = 0f;
            _blendedColor = Color.white;
            UpdateFillTarget();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var droplet = other.GetComponent<LiquidDroplet>();
            if (droplet == null) return;

            var sr = droplet.GetComponent<SpriteRenderer>();
            Color tint = sr != null ? sr.color : Color.white;
            droplet.ReturnToPool();

            if (_brew == null || !_brew.PourStep()) return;
            ShopAudio.PlayEffect("DropletFirstContact", 0.18f);

            _dropCount++;
            _blendedColor = _dropCount == 1 ? tint : Color.Lerp(_blendedColor, tint, 1f / _dropCount);
            _splashVelocity += _splashStrength;
            UpdateFillTarget();
        }

        private void UpdateFillTarget()
        {
            if (_fillSprite == null) return;
            float t = Mathf.Clamp01(_dropCount / (float)Mathf.Max(1, _dropsForFull));
            _targetFill = t * _maxFillScaleY;
            if (_dropCount > 0) _fillSprite.color = _blendedColor;
        }

        private void Update()
        {
            if (_fillSprite == null || !_initialized) return;

            // Damped spring: a brief level bump each time a drop lands.
            float accel = -_splashFrequency * _splashFrequency * _splashOffset - _splashDamping * _splashVelocity;
            _splashVelocity += accel * Time.deltaTime;
            _splashOffset += _splashVelocity * Time.deltaTime;

            float fill = Mathf.Clamp01(_targetFill + _splashOffset);
            float wave = _dropCount > 0 ? _waveAmplitude : 0f;

            _fillMat.SetFloat(FillId, fill);
            _fillMat.SetFloat(WaveAmplitudeId, wave);
            _fillMat.SetFloat(WaveSpeedId, _waveSpeed);
        }
    }
}
