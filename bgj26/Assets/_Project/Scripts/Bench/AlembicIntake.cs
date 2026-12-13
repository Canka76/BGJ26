using BGJ26.Audio;
using UnityEngine;
using BGJ26.Potion;

namespace BGJ26.Bench
{
    /// <summary>
    /// The alembic funnel. Accepts any leaf that touches its mouth, ground or not —
    /// grinding is optional, not gating (see plan §context).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class AlembicIntake : MonoBehaviour
    {
        private const int BubbleCount = 5;
        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static readonly int WaveAmplitudeId = Shader.PropertyToID("_WaveAmplitude");
        private static readonly int WaveFrequencyId = Shader.PropertyToID("_WaveFrequency");
        private static readonly int WaveSpeedId = Shader.PropertyToID("_WaveSpeed");

        [SerializeField] private ParticleSystem _puff;
        [SerializeField] private SpriteRenderer _liquidSprite;
        [SerializeField] private Color _emptyColor = new Color(1f, 1f, 1f, 0f);

        [Header("Boiling look (LiquidFill shader)")]
        [SerializeField] private float _liquidLevel = 0.92f;
        [SerializeField] private float _waveAmplitude = 0.035f;
        [SerializeField] private float _waveFrequency = 5f;
        [SerializeField] private float _waveSpeed = 2.2f;
        [SerializeField] private float _idleBoil = 0.25f;

        private BrewController _brew;
        private BrewConfig _config;
        private int _lastCount = -1;
        private Material _liquidMat;

        private SpriteRenderer[] _bubbleRenderers;
        private float[] _bubblePhase;
        private float[] _bubbleSpeed;
        private float[] _bubbleXOffset;
        private static Sprite s_bubbleSprite;

        public Color CurrentColor => _liquidSprite != null ? _liquidSprite.color : _emptyColor;

        public void Bind(BrewController brew, BrewConfig config = null)
        {
            _brew = brew;
            _config = config;
            _lastCount = -1;
            EnsureLiquidMaterial();
            EnsureBubbles();
            RefreshLiquidColor();
        }

        private void Update()
        {
            if (_brew != null && _brew.Bench.Count != _lastCount)
                RefreshLiquidColor();

            AnimateBoil();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var leaf = other.GetComponent<HerbLeaf>();
            if (leaf == null || _brew == null) return;

            if (_brew.AddToAlembic(leaf.HerbId, leaf.IsGround, leaf.Portion))
                ShopAudio.PlayEffect("LeafFirstContactWithAlembic");
            if (_puff != null)
            {
                var main = _puff.main;
                main.startColor = ResolveHerbColor(leaf.HerbId);
                _puff.Play();
            }
            leaf.Despawn();
            RefreshLiquidColor();
        }

        private void RefreshLiquidColor()
        {
            if (_brew == null) return;
            _lastCount = _brew.Bench.Count;
            if (_liquidSprite == null) return;

            if (_lastCount == 0)
            {
                _liquidSprite.color = _emptyColor;
                return;
            }

            Color sum = Color.clear;
            int n = 0;
            foreach (var grain in _brew.Bench.Grains)
            {
                sum += ResolveHerbColor(grain.HerbId);
                n++;
            }

            _liquidSprite.color = n > 0 ? sum / n : _emptyColor;
        }

        private Color ResolveHerbColor(string herbId)
        {
            var def = _config != null ? _config.Herb(herbId) : null;
            if (def != null && !string.IsNullOrEmpty(def.colorHex)
                && ColorUtility.TryParseHtmlString(def.colorHex, out var c))
            {
                return c;
            }
            return Color.white;
        }

        // ---- Boiling surface + bubbles --------------------------------------------
        // The liquid sprite's top edge is clipped by the LiquidFill shader against a
        // sum-of-sines wave instead of scaling the transform, so the edge itself reads
        // as a liquid surface, not a straight rectangle. Bubbles rise and fade on top.
        // Both the wave and the bubbles scale with how close the brew is to
        // BrewTuning.overheatAt; _idleBoil keeps a visible simmer even at rest.

        private void EnsureLiquidMaterial()
        {
            if (_liquidMat != null || _liquidSprite == null) return;
            _liquidMat = _liquidSprite.material; // auto-instances on first access
            _liquidMat.SetFloat(FillId, 0f);
        }

        private void EnsureBubbles()
        {
            if (_bubbleRenderers != null || _liquidSprite == null) return;

            Sprite sprite = GetBubbleSprite();
            float halfWidth = _liquidSprite.sprite != null ? _liquidSprite.sprite.bounds.extents.x * 0.7f : 0.3f;

            _bubbleRenderers = new SpriteRenderer[BubbleCount];
            _bubblePhase = new float[BubbleCount];
            _bubbleSpeed = new float[BubbleCount];
            _bubbleXOffset = new float[BubbleCount];

            var rng = new System.Random(1);
            for (int i = 0; i < BubbleCount; i++)
            {
                var go = new GameObject($"Bubble{i}");
                go.transform.SetParent(_liquidSprite.transform, false);
                go.transform.localScale = Vector3.one * 0.12f;

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingLayerID = _liquidSprite.sortingLayerID;
                sr.sortingOrder = _liquidSprite.sortingOrder + 1;
                sr.color = new Color(1f, 1f, 1f, 0f);

                _bubbleRenderers[i] = sr;
                _bubblePhase[i] = (float)rng.NextDouble();
                _bubbleSpeed[i] = 0.6f + (float)rng.NextDouble() * 0.5f;
                _bubbleXOffset[i] = ((float)rng.NextDouble() * 2f - 1f) * halfWidth;
            }
        }

        private void AnimateBoil()
        {
            if (_liquidSprite == null || _liquidMat == null) return;

            bool hasLiquid = _lastCount > 0;
            float boilT = hasLiquid ? _idleBoil : 0f;
            if (hasLiquid && _config != null && _brew != null)
            {
                var tuning = _config.tuning;
                float heatBoil = Mathf.Clamp01(Mathf.InverseLerp(tuning.tempNeutral, tuning.overheatAt, _brew.Sim.Temperature));
                boilT = Mathf.Max(boilT, heatBoil);
            }

            _liquidMat.SetFloat(FillId, hasLiquid ? _liquidLevel : 0f);
            _liquidMat.SetFloat(WaveAmplitudeId, _waveAmplitude * boilT);
            _liquidMat.SetFloat(WaveFrequencyId, _waveFrequency);
            _liquidMat.SetFloat(WaveSpeedId, _waveSpeed * (0.5f + boilT));

            AnimateBubbles(hasLiquid, boilT);
        }

        private void AnimateBubbles(bool hasLiquid, float boilT)
        {
            if (_bubbleRenderers == null) return;
            float halfHeight = _liquidSprite.sprite != null ? _liquidSprite.sprite.bounds.extents.y : 0.5f;
            Color surfaceTint = Color.Lerp(_liquidSprite.color, Color.white, 0.6f);

            for (int i = 0; i < _bubbleRenderers.Length; i++)
            {
                var sr = _bubbleRenderers[i];
                if (sr == null) continue;

                if (!hasLiquid || boilT <= 0.001f)
                {
                    sr.color = new Color(surfaceTint.r, surfaceTint.g, surfaceTint.b, 0f);
                    continue;
                }

                float cycle = Mathf.Repeat(Time.time * _bubbleSpeed[i] * (0.5f + boilT) + _bubblePhase[i] * 10f, 1f);
                float y = Mathf.Lerp(-halfHeight * 0.6f, halfHeight, cycle);
                float alpha = Mathf.Sin(cycle * Mathf.PI) * boilT * 0.8f;

                sr.transform.localPosition = new Vector3(_bubbleXOffset[i], y, 0f);
                sr.color = new Color(surfaceTint.r, surfaceTint.g, surfaceTint.b, alpha);
            }
        }

        private static Sprite GetBubbleSprite()
        {
            if (s_bubbleSprite != null) return s_bubbleSprite;

            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float maxDist = center.magnitude;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center) / maxDist;
                    float fill = Mathf.Clamp01(1f - dist);
                    fill *= fill;
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(dist - 0.75f) * 6f);
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(fill * 0.55f + ring * 0.45f) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            s_bubbleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return s_bubbleSprite;
        }
    }
}
