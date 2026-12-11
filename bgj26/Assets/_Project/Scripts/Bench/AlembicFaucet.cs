using UnityEngine;
using BGJ26.Potion;

namespace BGJ26.Bench
{
    /// <summary>
    /// World-space faucet on the alembic. Holding LMB on its collider pours pooled
    /// <see cref="LiquidDroplet"/>s tinted with the alembic's current blended color.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class AlembicFaucet : MonoBehaviour
    {
        [SerializeField] private Transform _spout;
        [SerializeField] private LiquidDropletPool _pool;
        [SerializeField] private float _dropsPerSecond = 8f;

        private BrewController _brew;
        private AlembicIntake _intake;
        private bool _pouring;
        private float _timer;

        public void Bind(BrewController brew, AlembicIntake intake)
        {
            Debug.Log($"[AlembicFaucet] Bind: brew={(brew != null)}, intake={(intake != null)}, pool={(_pool != null)}");
            _brew = brew;
            _intake = intake;
            _pouring = false;
            _timer = 0f;
        }

        private void OnMouseDown()
        {
            Debug.Log($"[AlembicFaucet] OnMouseDown: pointerOverUi={BenchHand.PointerOverUi}, brew={(_brew != null)}, loaded={(_brew != null && _brew.Bench.AlembicLoaded)}, pool={(_pool != null)}");
            if (BenchHand.PointerOverUi) return;
            _pouring = true;
            _timer = 0f;
        }

        private void OnMouseUp() => _pouring = false;

        private void Update()
        {
            if (!_pouring) return;
            if (!Input.GetMouseButton(0) || _brew == null || !_brew.Bench.AlembicLoaded || _pool == null)
            {
                if (!Input.GetMouseButton(0)) _pouring = false;
                return;
            }

            _timer += Time.deltaTime;
            float interval = 1f / Mathf.Max(0.1f, _dropsPerSecond);
            while (_timer >= interval)
            {
                _timer -= interval;
                var droplet = _pool.Get();
                if (droplet == null)
                {
                    Debug.LogWarning("[AlembicFaucet] _pool.Get() returned null (check _dropletPrefab on LiquidDropletPool).");
                    break;
                }
                Vector2 spawnPos = _spout != null ? (Vector2)_spout.position : (Vector2)transform.position;
                Color tint = _intake != null ? _intake.CurrentColor : Color.white;
                droplet.Launch(spawnPos, tint, _pool);
            }
        }
    }
}
