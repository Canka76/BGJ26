using System;
using UnityEngine;

namespace BGJ26.Potion
{
    /// <summary>
    /// Re-places every recipe-driven emotion circle (<see cref="EmotionNode.HasRecipe"/>) at a
    /// random position once per <see cref="BrewController.Awake"/>, so the mix ratio that lands
    /// on each emotion is never the same twice — see BREWING_DESIGN.md "Randomised recipe
    /// layout". Fixed emotions (no recipe, e.g. the demo fixture's power_elixir/wisdom_elixir)
    /// are left untouched.
    /// </summary>
    public static class EmotionLayout
    {
        private const int MaxAttemptsPerNode = 200;

        /// <summary>Mutates config.emotions[*].x/y in place. Deterministic for a given rng.</summary>
        public static void Randomize(BrewConfig config, System.Random rng)
        {
            if (config?.emotions == null || config.herbs == null) return;
            var t = config.tuning;

            var placed = new System.Collections.Generic.List<(Vector2 centre, float radius)>();

            foreach (var node in config.emotions)
            {
                if (!node.HasRecipe) continue;
                Vector2 best = node.Centre;
                float bestClearance = float.NegativeInfinity;
                bool found = false;

                // The circle's own radius must stay inside the map disk (mapRadius) — the
                // radar sprite's edge — so a sample can never place the far side of the
                // knob past the parent sprite's boundary.
                float maxDist = Mathf.Min(t.recipeMaxDist, t.mapRadius - node.radius);
                float minDist = Mathf.Min(t.recipeMinDist, maxDist);

                for (int attempt = 0; attempt < MaxAttemptsPerNode; attempt++)
                {
                    Vector2 dir = Vector2.zero;
                    foreach (string herbId in node.recipe)
                    {
                        var herb = config.Herb(herbId);
                        if (herb == null)
                        {
                            Debug.LogWarning($"[EmotionLayout] '{node.id}' recipe references unknown herb '{herbId}'.");
                            continue;
                        }
                        float weight = (float)(1.0 + rng.NextDouble() * (t.recipeMaxRatio - 1.0));
                        dir += herb.Direction * weight;
                    }
                    if (dir.sqrMagnitude < 1e-8f) continue;
                    dir.Normalize();

                    float dist = Mathf.Lerp(minDist, maxDist, (float)rng.NextDouble());
                    Vector2 candidate = dir * dist;

                    if (!ClearOfHerbRays(candidate, node.radius, config, t.baseRadius)) continue;

                    // Track the candidate with the largest worst-case clearance from any
                    // already-placed recipe circle, so a node that never finds a fully clear
                    // spot within the attempt budget still lands as far as possible from its
                    // neighbours instead of reverting to the static JSON fallback position.
                    float clearance = MinClearance(candidate, node.radius, placed);
                    if (clearance > bestClearance)
                    {
                        bestClearance = clearance;
                        best = candidate;
                    }
                    if (clearance > 0f)
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                    Debug.LogWarning($"[EmotionLayout] Could not find a fully clear spot for '{node.id}' after {MaxAttemptsPerNode} attempts; using the least-overlapping candidate found (clearance={bestClearance:F3}).");

                node.x = best.x;
                node.y = best.y;
                placed.Add((best, node.radius));
            }
        }

        /// <summary>Smallest (centre-to-centre distance − combined radii) over every placed
        /// circle; positive means clear, negative means overlapping. +infinity if nothing is
        /// placed yet.</summary>
        private static float MinClearance(Vector2 candidate, float radius,
            System.Collections.Generic.List<(Vector2 centre, float radius)> placed)
        {
            const float margin = 0.05f;
            float min = float.PositiveInfinity;
            foreach (var (centre, otherRadius) in placed)
            {
                float clearance = Vector2.Distance(candidate, centre) - (radius + otherRadius + margin);
                if (clearance < min) min = clearance;
            }
            return min;
        }

        /// <summary>Shortest distance from a point to the ray from the origin through dir.</summary>
        private static float DistanceToRay(Vector2 point, Vector2 dir)
        {
            float len = dir.magnitude;
            if (len < 1e-8f) return point.magnitude;
            Vector2 unit = dir / len;
            float proj = Vector2.Dot(point, unit);
            if (proj <= 0f) return point.magnitude;
            return (point - unit * proj).magnitude;
        }

        private static bool ClearOfHerbRays(Vector2 candidate, float radius, BrewConfig config, float baseRadius)
        {
            foreach (var herb in config.herbs)
                if (DistanceToRay(candidate, herb.Direction) <= radius + baseRadius)
                    return false;
            return true;
        }

    }
}
