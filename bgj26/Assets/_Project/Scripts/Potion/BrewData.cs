using System;
using UnityEngine;

namespace BGJ26.Potion
{
    public enum BrewFlaw { None, Overheated, Crystallized }

    [Serializable]
    public class EmotionNode
    {
        public string id;
        public string displayName;
        public float  x;
        public float  y;
        public float  radius;

        /// <summary>
        /// Herb ids whose mixture leads here. Non-empty → EmotionLayout re-places this
        /// circle at a random mix ratio every playthrough (x/y become the fallback);
        /// empty → x/y are fixed.
        /// </summary>
        public string[] recipe;

        /// <summary>
        /// True for the one "remaining choices" knob per brewing session: placed in
        /// whatever angular gap the recipe-driven circles leave open, not tied to
        /// any herb pair. Never combine with <see cref="recipe"/> in content.
        /// </summary>
        public bool catchAll;

        public Vector2 Centre => new Vector2(x, y);

        public bool HasRecipe => recipe != null && recipe.Length > 0;
    }

    [Serializable]
    public class HerbDef
    {
        public string id;
        public string displayName;
        public string colorHex;
        public float  dirX;
        public float  dirY;

        public Vector2 Direction => new Vector2(dirX, dirY);
    }

    [Serializable]
    public class BrewTuning
    {
        public float mapRadius;
        public float dropStep;
        public float grindWhole;
        public float grindGround;
        public float baseRadius;
        public float minRadius;
        public float maxRadius;
        public float tempMin;
        public float tempMax;
        public float tempNeutral;
        public float radiusPerDegree;
        public float hotPushPerDegree;
        public float coldPullPerDegree;
        public float heatMobilityPerDegree;
        public float overheatAt;
        public float crystallizeAt;
        public float jitterAmplitude;

        // Randomised recipe layout (see EmotionLayout).
        /// <summary>Largest weight ratio between two herbs of one recipe (3 → anywhere from 1:3 to 3:1).</summary>
        public float recipeMaxRatio;
        public float recipeMinDist;
        public float recipeMaxDist;
    }

    [Serializable]
    public class BrewConfig
    {
        public EmotionNode[] emotions;
        public HerbDef[]     herbs;
        public BrewTuning    tuning;

        /// <summary>Returns the emotion with the given id, or null when absent.</summary>
        public EmotionNode Emotion(string id)
        {
            if (emotions == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < emotions.Length; i++)
                if (string.Equals(emotions[i].id, id, StringComparison.Ordinal))
                    return emotions[i];
            return null;
        }

        /// <summary>Returns the herb with the given id, or null when absent.</summary>
        public HerbDef Herb(string id)
        {
            if (herbs == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < herbs.Length; i++)
                if (string.Equals(herbs[i].id, id, StringComparison.Ordinal))
                    return herbs[i];
            return null;
        }
    }

    /// <summary>Outcome of one brewing attempt. Value type: no allocation when handed to the story.</summary>
    public readonly struct BrewResult
    {
        public readonly string   EmotionId;   // "" when nothing overlapped
        public readonly float    Closeness;   // 0..1
        public readonly BrewFlaw Flaw;

        public BrewResult(string emotionId, float closeness, BrewFlaw flaw)
        {
            EmotionId = emotionId ?? string.Empty;
            Closeness = closeness;
            Flaw      = flaw;
        }

        public bool Missed => EmotionId.Length == 0;

        public override string ToString() =>
            $"{(Missed ? "<miss>" : EmotionId)}/{Closeness:F2}/{Flaw}";
    }
}
