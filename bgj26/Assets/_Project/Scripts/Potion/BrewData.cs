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

        public Vector2 Centre => new Vector2(x, y);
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
        public float grindFine;
        public float grindMedium;
        public float grindPowder;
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
