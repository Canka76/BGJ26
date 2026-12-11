using System.Collections.Generic;
using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>Simple stack-based pool for <see cref="LiquidDroplet"/> instances.</summary>
    public sealed class LiquidDropletPool : MonoBehaviour
    {
        [SerializeField] private LiquidDroplet _dropletPrefab;
        [SerializeField] private int _prewarm = 24;

        private readonly Stack<LiquidDroplet> _pool = new Stack<LiquidDroplet>();

        private void Awake()
        {
            if (_dropletPrefab == null) return;
            for (int i = 0; i < _prewarm; i++)
            {
                var d = Instantiate(_dropletPrefab, transform);
                d.gameObject.SetActive(false);
                _pool.Push(d);
            }
        }

        public LiquidDroplet Get()
        {
            if (_pool.Count > 0) return _pool.Pop();
            if (_dropletPrefab == null) return null;
            return Instantiate(_dropletPrefab, transform);
        }

        public void Return(LiquidDroplet droplet)
        {
            if (droplet == null) return;
            droplet.gameObject.SetActive(false);
            _pool.Push(droplet);
        }
    }
}
