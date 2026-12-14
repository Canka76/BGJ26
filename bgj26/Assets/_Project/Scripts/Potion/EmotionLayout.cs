using System;
using UnityEngine;

namespace BGJ26.Potion
{
    /// Re-places every recipe-driven emotion circle (<see cref="EmotionNode.HasRecipe"/>) at a
    /// random position, so the mix ratio that lands on each emotion is never the same twice —
    /// see BREWING_DESIGN.md "Randomised recipe layout". Fixed emotions (no recipe, no
    /// catchAll flag — e.g. the demo fixture's power_elixir/wisdom_elixir) are left untouched.
    /// <see cref="EmotionNode.catchAll"/> emotions are placed in a second pass, in whichever
    /// angular gap the recipe-driven circles leave open — see PlaceCatchAll.
    /// </summary>
    public static class EmotionLayout
    {
        private const int MaxAttemptsPerNode = 200;

        /// <summary>
        /// Mutates config.emotions[*].x/y in place. Deterministic for a given rng.
        /// When <paramref name="onlyIds"/> is non-null, only emotions whose id is in it are
        /// (re)placed — every chapter's brewing session only ever shows/resolves its own
        /// targetEmotions, so cramming every chapter's circles onto one shared map at once
        /// wastes capacity and causes overlap once several chapters' recipes/catch-alls
        /// coexist in `_brewing.json`. Pass null to place every recipe/catchAll emotion in
        /// the config (used by the smoke test to stress the raw algorithm).
        /// </summary>
        public static void Randomize(BrewConfig config, System.Random rng,
            System.Collections.Generic.IReadOnlyCollection<string> onlyIds = null)
        {
            if (config?.emotions == null || config.herbs == null) return;
            var t = config.tuning;
            var only = onlyIds != null
                ? new System.Collections.Generic.HashSet<string>(onlyIds, StringComparer.Ordinal)
                : null;

            var placed = new System.Collections.Generic.List<(Vector2 centre, float radius)>();

            foreach (var node in config.emotions)
            {
                if (!node.HasRecipe) continue;
                if (only != null && !only.Contains(node.id)) continue;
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

                    // Track the candidate with the largest worst-case clearance from any
                    // already-placed recipe circle, so a node that never finds a fully clear
                    // spot within the attempt budget still lands as far as possible from its
                    // neighbours instead of reverting to the static JSON fallback position.
                    float clearance = ClearOfHerbRays(candidate, node.radius, config, t.baseRadius)
                        ? MinClearance(candidate, node.radius, placed)
                        : float.NegativeInfinity;
                    if (clearance > 0f)
                    {
                        found = true;
                        best = candidate;
                        break;
                    }
                    if (clearance > bestClearance)
                    {
                        bestClearance = clearance;
                        best = candidate;
                    }
                    // A valid recipe direction may only have room near the outer edge.
                    // Keep that candidate as a fallback without replacing clear random samples.
                    Vector2 outer = dir * maxDist;
                    if (ClearOfHerbRays(outer, node.radius, config, t.baseRadius))
                    {
                        float outerClearance = MinClearance(outer, node.radius, placed);
                        if (outerClearance > bestClearance)
                        {
                            bestClearance = outerClearance;
                            best = outer;
                        }
                    }
                }

                if (!found && bestClearance <= 0f)
                    Debug.LogWarning($"[EmotionLayout] Could not find a fully clear spot for '{node.id}' after {MaxAttemptsPerNode} attempts; using the least-overlapping candidate found (clearance={bestClearance:F3}).");

                node.x = best.x;
                node.y = best.y;
                placed.Add((best, node.radius));
            }

            foreach (var node in config.emotions)
            {
                if (!node.catchAll || node.HasRecipe) continue;
                if (only != null && !only.Contains(node.id)) continue;
                PlaceCatchAll(node, config, rng, placed);
            }
        }

        /// <summary>
        /// Places a catch-all ("remaining choices") node in the largest open angular gap
        /// left by already-placed circles — not tied to any herb pair, so it doesn't imply
        /// one specific wrong combination. Same attempt-budget/best-clearance-fallback
        /// pattern as the recipe-driven pass above, searched across the gap rather than
        /// sampled once at its midpoint.
        /// </summary>
        private static void PlaceCatchAll(EmotionNode node, BrewConfig config, System.Random rng,
            System.Collections.Generic.List<(Vector2 centre, float radius)> placed)
        {
            var t = config.tuning;
            float maxDist = Mathf.Min(t.recipeMaxDist, t.mapRadius - node.radius);
            float minDist = Mathf.Min(t.recipeMinDist, maxDist);

            float gapStart;
            float gapSpan;
            if (placed.Count == 0)
            {
                gapStart = 0f;
                gapSpan = Mathf.PI * 2f;
            }
            else
            {
                var angles = new System.Collections.Generic.List<float>(placed.Count);
                foreach (var p in placed)
                    angles.Add(Mathf.Atan2(p.centre.y, p.centre.x));
                angles.Sort();

                gapStart = angles[0];
                gapSpan = 0f;
                for (int i = 0; i < angles.Count; i++)
                {
                    float a0 = angles[i];
                    float a1 = i + 1 < angles.Count ? angles[i + 1] : angles[0] + Mathf.PI * 2f;
                    float span = a1 - a0;
                    if (span > gapSpan)
                    {
                        gapSpan = span;
                        gapStart = a0;
                    }
                }
            }

            Vector2 best = node.Centre;
            float bestClearance = float.NegativeInfinity;
            bool found = false;

            for (int attempt = 0; attempt < MaxAttemptsPerNode; attempt++)
            {
                float angle = gapStart + (float)rng.NextDouble() * gapSpan;
                float dist  = Mathf.Lerp(minDist, maxDist, (float)rng.NextDouble());
                Vector2 candidate = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;

                if (!ClearOfHerbRays(candidate, node.radius, config, t.baseRadius)) continue;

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
                Debug.LogWarning($"[EmotionLayout] Could not find a fully clear spot for catch-all '{node.id}' after {MaxAttemptsPerNode} attempts; using the least-overlapping candidate found (clearance={bestClearance:F3}).");

            node.x = best.x;
            node.y = best.y;
            placed.Add((best, node.radius));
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
