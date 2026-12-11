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
        [SerializeField] private ParticleSystem _puff;
        [SerializeField] private SpriteRenderer _liquidSprite;
        [SerializeField] private Color _emptyColor = new Color(1f, 1f, 1f, 0f);

        private BrewController _brew;
        private BrewConfig _config;
        private int _lastCount = -1;

        public Color CurrentColor => _liquidSprite != null ? _liquidSprite.color : _emptyColor;

        public void Bind(BrewController brew, BrewConfig config = null)
        {
            _brew = brew;
            _config = config;
            _lastCount = -1;
            RefreshLiquidColor();
        }

        private void Update()
        {
            if (_brew == null || _brew.Bench.Count == _lastCount) return;
            RefreshLiquidColor();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var leaf = other.GetComponent<HerbLeaf>();
            if (leaf == null || _brew == null) return;

            _brew.AddToAlembic(leaf.HerbId, leaf.IsGround, leaf.Portion);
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
    }
}
