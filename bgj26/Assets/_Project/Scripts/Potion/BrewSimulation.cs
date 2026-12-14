using System;
using System.Collections.Generic;
using UnityEngine;

namespace BGJ26.Potion
{
    /// <summary>
    /// Pure-maths brewing simulation. No MonoBehaviour. Owns a seeded RNG for overheat jitter.
    /// All constants come from BrewConfig.tuning so they are tunable without recompile.
    /// </summary>
    public sealed class BrewSimulation
    {
        private readonly BrewConfig _config;
        private Vector2 _pos;
        private float _temperature;
        private int _dropCount;
        private int _seed = 12345;
        private System.Random _rng;

        public BrewSimulation(BrewConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _rng = new System.Random(_seed);
            _temperature = _config.tuning.tempNeutral;
        }

        public int Seed
        {
            get => _seed;
            set { _seed = value; }
        }

        public Vector2 Position => _pos;
        public float Temperature => _temperature;
        public int DropCount => _dropCount;

        public float CursorRadius
        {
            get
            {
                var t = _config.tuning;
                return Mathf.Clamp(t.baseRadius + (_temperature - 50f) * t.radiusPerDegree,
                                   t.minRadius, t.maxRadius);
            }
        }

        public float Mobility
        {
            get
            {
                var t = _config.tuning;
                if (_temperature < t.crystallizeAt) return 0f;
                return Mathf.Clamp(1f + (_temperature - 50f) * t.heatMobilityPerDegree, 0f, 2f);
            }
        }

        public BrewFlaw CurrentFlaw
        {
            get
            {
                var t = _config.tuning;
                if (_temperature > t.overheatAt) return BrewFlaw.Overheated;
                if (_temperature < t.crystallizeAt) return BrewFlaw.Crystallized;
                return BrewFlaw.None;
            }
        }

        /// <summary>
        /// Pushes the cursor toward the herb's direction.
        /// Unknown herb id: logs a warning and makes no state change.
        /// </summary>
        public void AddDrop(string herbId, float concentration)
        {
            var herb = _config.Herb(herbId);
            if (herb == null)
            {
                Debug.LogWarning($"[BrewSimulation] Unknown herb id '{herbId}' — drop ignored.");
                return;
            }

            AddVectorStep(herb.Direction * concentration);
        }

        /// <summary>Advances the cursor by a pre-combined direction-and-concentration vector.</summary>
        public void AddVectorStep(Vector2 vector)
        {
            var t = _config.tuning;
            _pos += vector * t.dropStep * Mobility;

            if (_pos.magnitude > t.mapRadius)
                _pos = _pos.normalized * t.mapRadius;

            if (_temperature > t.overheatAt)
            {
                double angle = _rng.NextDouble() * Math.PI * 2.0;
                var jitter = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
                _pos += jitter * t.jitterAmplitude;
                if (_pos.magnitude > t.mapRadius)
                    _pos = _pos.normalized * t.mapRadius;
            }

            _dropCount++;
        }

        /// <summary>
        /// Changes temperature, clamped to [tempMin, tempMax], then adjusts cursor position
        /// by hotPush (heating) or coldPull (cooling).
        /// </summary>
        public void ChangeTemperature(float delta)
        {
            var t = _config.tuning;
            float oldT = _temperature;
            _temperature = Mathf.Clamp(_temperature + delta, t.tempMin, t.tempMax);
            float achieved = _temperature - oldT;

            if (achieved > 0f && _pos.magnitude > 1e-5f)
            {
                _pos += _pos.normalized * achieved * t.hotPushPerDegree;
                if (_pos.magnitude > t.mapRadius)
                    _pos = _pos.normalized * t.mapRadius;
            }
            else if (achieved < 0f)
            {
                float pull = Mathf.Clamp01(-achieved * t.coldPullPerDegree);
                _pos = Vector2.Lerp(_pos, Vector2.zero, pull);
            }
        }

        /// <summary>
        /// Nudges the cursor by a delta expressed in map units, scaled by current Mobility
        /// and clamped to the map radius. A zero-length delta is ignored.
        /// </summary>
        public void Stir(Vector2 deltaMapUnits)
        {
            if (deltaMapUnits.sqrMagnitude <= 0f) return;

            var t = _config.tuning;
            _pos += deltaMapUnits * Mobility;

            if (_pos.magnitude > t.mapRadius)
                _pos = _pos.normalized * t.mapRadius;
        }

        /// <summary>
        /// Resolves which emotion (if any) the cursor overlaps. Unknown ids in the list are
        /// skipped with a warning. Returns the best-overlap BrewResult; miss gives EmotionId "".
        /// </summary>
        public BrewResult Resolve(IReadOnlyList<string> targetEmotionIds)
        {
            float bestCloseness = -1f;
            string bestId = string.Empty;
            float r = CursorRadius;
            BrewFlaw flaw = CurrentFlaw;

            for (int i = 0; i < targetEmotionIds.Count; i++)
            {
                string id = targetEmotionIds[i];
                var node = _config.Emotion(id);
                if (node == null)
                {
                    Debug.LogWarning($"[BrewSimulation] Unknown emotion id '{id}' in target list — skipped.");
                    continue;
                }

                float d = Vector2.Distance(_pos, node.Centre);
                float reach = node.radius + r;
                if (d <= reach)
                {
                    float closeness = Mathf.Clamp01(1f - d / reach);
                    if (closeness > bestCloseness)
                    {
                        bestCloseness = closeness;
                        bestId = id;
                    }
                }
            }

            if (bestCloseness < 0f)
                return new BrewResult(string.Empty, 0f, flaw);

            return new BrewResult(bestId, bestCloseness, flaw);
        }

        /// <summary>
        /// Resets position, temperature, drop count and reseeds the RNG from Seed.
        /// </summary>
        public void Reset()
        {
            _pos = Vector2.zero;
            _temperature = _config.tuning.tempNeutral;
            _dropCount = 0;
            _rng = new System.Random(_seed);
        }

        /// <summary>Test-only: sets the cursor position directly without any physics.</summary>
        public void SetPositionForTest(Vector2 p) => _pos = p;
    }
}
