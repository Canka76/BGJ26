using System.Collections.Generic;
using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// Fixed-capacity pool of ground-leaf fragments. A pestle hit bursts one struck
    /// leaf into 3-5 of these instead of allocating; past capacity the oldest live
    /// fragment is recycled into the newest burst. One instance per scene, bound on
    /// BenchRoot alongside BenchHand/BenchStation.
    /// </summary>
    public sealed class LeafFragmentPool : MonoBehaviour
    {
        public static LeafFragmentPool Instance { get; private set; }

        [SerializeField] private HerbLeaf _fragmentPrefab;
        [SerializeField] private int _capacity = 32;
        [SerializeField] private float _spawnRadius = 0.18f;
        [SerializeField] private float _minSpeed = 0.25f;
        [SerializeField] private float _maxSpeed = 0.6f;
        [SerializeField] private float _coneDegrees = 70f;
        [SerializeField] private float _maxSpin = 180f;

        private readonly Stack<HerbLeaf> _idle = new Stack<HerbLeaf>(32);
        private readonly Queue<HerbLeaf> _live = new Queue<HerbLeaf>(32);

        private void Awake()
        {
            Instance = this;

            if (_fragmentPrefab == null)
            {
                Debug.LogError("LeafFragmentPool: _fragmentPrefab not assigned; pestle hits will not spawn fragments.");
                Instance = null;
                return;
            }

            for (int i = 0; i < _capacity; i++)
            {
                var fragment = Instantiate(_fragmentPrefab);
                fragment.Pool = this;
                fragment.gameObject.SetActive(false);
                _idle.Push(fragment);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Bursts <paramref name="source"/> into <paramref name="count"/> fragments that
        /// together carry source's full Portion. Caller is responsible for despawning
        /// source itself afterward.
        /// </summary>
        public void Burst(HerbLeaf source, int count)
        {
            if (source == null || count <= 0) return;

            Vector3 origin = source.transform.position;
            string herbId = source.HerbId;
            Color tint = source.Tint;
            float portion = source.Portion / count;

            for (int i = 0; i < count; i++)
            {
                var fragment = Rent();
                if (fragment == null) return;

                fragment.InitializeFragment(herbId, tint, portion);

                float angle = Random.Range(0f, Mathf.PI * 2f);
                fragment.transform.position = origin + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * _spawnRadius;
                fragment.transform.rotation = Quaternion.identity;

                fragment.gameObject.SetActive(true);

                var body = fragment.Body;
                if (body != null)
                {
                    body.simulated = true;
                    float deg = Random.Range(-_coneDegrees, _coneDegrees);
                    Vector2 dir = Quaternion.Euler(0f, 0f, deg) * Vector2.down;
                    body.linearVelocity = dir * Random.Range(_minSpeed, _maxSpeed);
                    body.angularVelocity = Random.Range(-_maxSpin, _maxSpin);
                }

                _live.Enqueue(fragment);
            }
        }

        /// <summary>Returns a fragment to the idle pool, resetting its physics state.</summary>
        public void Return(HerbLeaf fragment)
        {
            if (fragment == null) return;
            Deactivate(fragment);
            _idle.Push(fragment);
        }

        private HerbLeaf Rent()
        {
            if (_idle.Count > 0) return _idle.Pop();
            return RecycleOldest();
        }

        private HerbLeaf RecycleOldest()
        {
            while (_live.Count > 0)
            {
                var candidate = _live.Dequeue();
                if (candidate != null && candidate.gameObject.activeSelf)
                {
                    Deactivate(candidate);
                    return candidate;
                }
            }

            return _idle.Count > 0 ? _idle.Pop() : null;
        }

        private static void Deactivate(HerbLeaf fragment)
        {
            var body = fragment.Body;
            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0f;
                body.simulated = true;
            }
            fragment.gameObject.SetActive(false);
        }
    }
}
