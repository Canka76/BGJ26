using System;
using System.Collections.Generic;

namespace BGJ26.Story
{
    public enum NodeKind { Line, Choice, Brew, Verdict, End, Gazete, Sound }

    public enum Outcome { Good, Neutral, Bad }

    [Serializable]
    public class StoryChoice
    {
        public string text;
        public string nextId;
        public string[] requireFlags;
        public string[] forbidFlags;
        public string[] setFlags;
    }

    [Serializable]
    public class VerdictRoute
    {
        public string emotionId;
        public string nextId;
    }

    [Serializable]
    public class StoryNode
    {
        public string id;
        public string kind;
        public string speaker;
        public string text;
        public string nextId;
        public string outcome;
        public string sprite, anim, gazete;
        public string sound;
        public string[] setFlags;
        public string[] targetEmotions;
        public StoryChoice[] choices;
        public VerdictRoute[] routes;

        [NonSerialized] public NodeKind kindEnum;
        [NonSerialized] public Outcome  outcomeEnum;
    }

    [Serializable]
    public class StoryDoc
    {
        public int schemaVersion;
        public int order;
        public string chapterId;
        public string displayName;
        public string entryNodeId;
        public string[] requireFlags;
        public string[] forbidFlags;
        public StoryNode[] nodes;

        [NonSerialized] public Dictionary<string, StoryNode> index;

        /// <summary>Returns the node with the given id, or null when it does not exist.</summary>
        public StoryNode Node(string nodeId)
        {
            if (index == null || string.IsNullOrEmpty(nodeId)) return null;
            return index.TryGetValue(nodeId, out var node) ? node : null;
        }
    }

    public sealed class StoryFormatException : Exception
    {
        public readonly string SourceFile;
        public readonly string NodeId;

        public StoryFormatException(string source, string nodeId, string message)
            : base(string.IsNullOrEmpty(nodeId)
                ? $"{source}: {message}"
                : $"{source}:{nodeId}: {message}")
        {
            SourceFile = source;
            NodeId = nodeId;
        }
    }

    /// <summary>Project-wide story fallbacks authored in Resources/Story/_defaults.json.</summary>
    [Serializable]
    public class StoryDefaults
    {
        public string wrongPotionText;
        public string wrongPotionOutcome;
    }
}
