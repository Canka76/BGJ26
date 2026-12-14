using System;
using System.Collections.Generic;
using BGJ26.Potion;
using UnityEngine;

namespace BGJ26.Story
{
    /// <summary>
    /// Loads canonical story data from Resources/Story. Files whose name starts with '_'
    /// are settings (brewing config, defaults), not chapters.
    /// </summary>
    public static class StoryDatabase
    {
        public const string ResourceFolder = "Story";

        public static StoryDoc Parse(string json, string sourceName)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new StoryFormatException(sourceName, null, "file is empty");

            StoryDoc doc;
            try
            {
                doc = JsonUtility.FromJson<StoryDoc>(json);
            }
            catch (Exception e)
            {
                throw new StoryFormatException(sourceName, null, "malformed JSON: " + e.Message);
            }

            if (doc == null)
                throw new StoryFormatException(sourceName, null,
                    "malformed JSON: root object did not parse");

            Normalize(doc, sourceName);
            return doc;
        }

        public static List<StoryDoc> LoadChapters()
        {
            var assets = Resources.LoadAll<TextAsset>(ResourceFolder);
            var chapters = new List<StoryDoc>(assets.Length);
            for (int i = 0; i < assets.Length; i++)
            {
                var asset = assets[i];
                if (asset.name.Length == 0 || asset.name[0] == '_') continue;
                chapters.Add(Parse(asset.text, asset.name + ".json"));
            }

            chapters.Sort(CompareChapters);
            return chapters;
        }

        public static BrewConfig LoadBrewConfig()
        {
            var asset = Resources.Load<TextAsset>(ResourceFolder + "/_brewing");
            if (asset == null)
                throw new StoryFormatException("_brewing.json", null,
                    "not found under Assets/_Project/Story/Resources/Story/");

            BrewConfig config;
            try { config = JsonUtility.FromJson<BrewConfig>(asset.text); }
            catch (Exception e)
            {
                throw new StoryFormatException("_brewing.json", null,
                    "malformed JSON: " + e.Message);
            }

            if (config == null)
                throw new StoryFormatException("_brewing.json", null, "malformed JSON: empty root");
            if (config.emotions == null)
                throw new StoryFormatException("_brewing.json", null, "missing 'emotions' array");
            if (config.herbs == null)
                throw new StoryFormatException("_brewing.json", null, "missing 'herbs' array");
            if (config.tuning == null)
                throw new StoryFormatException("_brewing.json", null, "missing 'tuning' object");

            // default displayName to id when absent
            for (int i = 0; i < config.herbs.Length; i++)
                if (string.IsNullOrEmpty(config.herbs[i].displayName))
                    config.herbs[i].displayName = config.herbs[i].id;

            return config;
        }

        public static StoryDefaults LoadDefaults()
        {
            var asset = Resources.Load<TextAsset>(ResourceFolder + "/_defaults");
            if (asset == null)
                throw new StoryFormatException("_defaults.json", null,
                    "not found under Assets/_Project/Story/Resources/Story/");

            var defaults = JsonUtility.FromJson<StoryDefaults>(asset.text);
            if (defaults == null)
                throw new StoryFormatException("_defaults.json", null, "malformed JSON");

            defaults.wrongPotionText ??= string.Empty;
            defaults.wrongPotionOutcome = string.IsNullOrEmpty(defaults.wrongPotionOutcome)
                ? "bad"
                : defaults.wrongPotionOutcome;
            return defaults;
        }

        /// <summary>Lowest order first, ties broken by ordinal chapterId. Deterministic.</summary>
        public static int CompareChapters(StoryDoc a, StoryDoc b)
        {
            int byOrder = a.order.CompareTo(b.order);
            return byOrder != 0 ? byOrder : string.CompareOrdinal(a.chapterId, b.chapterId);
        }

        // --- normalization -------------------------------------------------

        private static void Normalize(StoryDoc doc, string source)
        {
            doc.chapterId = string.IsNullOrEmpty(doc.chapterId)
                ? System.IO.Path.GetFileNameWithoutExtension(source)
                : doc.chapterId;
            doc.displayName = string.IsNullOrEmpty(doc.displayName) ? doc.chapterId : doc.displayName;
            doc.requireFlags = Arr(doc.requireFlags);
            doc.forbidFlags  = Arr(doc.forbidFlags);
            doc.nodes ??= Array.Empty<StoryNode>();

            doc.index = new Dictionary<string, StoryNode>(doc.nodes.Length, StringComparer.Ordinal);

            for (int i = 0; i < doc.nodes.Length; i++)
            {
                var node = doc.nodes[i];
                if (node == null)
                    throw new StoryFormatException(source, null, $"node {i} is null");
                if (string.IsNullOrEmpty(node.id))
                    throw new StoryFormatException(source, null, $"node {i} has no id");
                if (doc.index.ContainsKey(node.id))
                    throw new StoryFormatException(source, node.id, "duplicate node id");

                node.speaker        ??= string.Empty;
                node.text           ??= string.Empty;
                node.nextId         ??= string.Empty;
                node.sprite         ??= string.Empty;
                node.anim           ??= string.Empty;
                node.gazete         ??= string.Empty;
                node.sound          ??= string.Empty;
                node.setFlags        = Arr(node.setFlags);
                node.targetEmotions  = Arr(node.targetEmotions);
                node.choices        ??= Array.Empty<StoryChoice>();
                node.routes         ??= Array.Empty<VerdictRoute>();

                node.kindEnum    = ParseKind(node.kind, source, node.id);
                node.outcomeEnum = ParseOutcome(node.outcome, source, node.id);

                for (int c = 0; c < node.choices.Length; c++)
                {
                    var choice = node.choices[c];
                    if (choice == null)
                        throw new StoryFormatException(source, node.id, $"choice {c} is null");
                    choice.text         ??= string.Empty;
                    choice.nextId       ??= string.Empty;
                    choice.requireFlags  = Arr(choice.requireFlags);
                    choice.forbidFlags   = Arr(choice.forbidFlags);
                    choice.setFlags      = Arr(choice.setFlags);
                }

                for (int r = 0; r < node.routes.Length; r++)
                {
                    var route = node.routes[r];
                    if (route == null)
                        throw new StoryFormatException(source, node.id, $"route {r} is null");
                    route.emotionId  ??= string.Empty;
                    route.nextId     ??= string.Empty;
                }

                doc.index[node.id] = node;
            }
        }

        private static string[] Arr(string[] value) => value ?? Array.Empty<string>();

        private static NodeKind ParseKind(string value, string source, string nodeId)
        {
            if (string.IsNullOrEmpty(value))
                throw new StoryFormatException(source, nodeId, "missing 'kind'");

            switch (value.Trim().ToLowerInvariant())
            {
                case "line":    return NodeKind.Line;
                case "choice":  return NodeKind.Choice;
                case "brew":    return NodeKind.Brew;
                case "verdict": return NodeKind.Verdict;
                case "end":     return NodeKind.End;
                case "gazete":  return NodeKind.Gazete;
                case "sound":   return NodeKind.Sound;
                default:
                    throw new StoryFormatException(source, nodeId,
                        $"unknown kind '{value}' (expected line|choice|brew|verdict|end|gazete|sound)");
            }
        }

        private static Outcome ParseOutcome(string value, string source, string nodeId)
        {
            if (string.IsNullOrEmpty(value)) return Outcome.Neutral;

            switch (value.Trim().ToLowerInvariant())
            {
                case "good":    return Outcome.Good;
                case "neutral": return Outcome.Neutral;
                case "bad":     return Outcome.Bad;
                default:
                    throw new StoryFormatException(source, nodeId,
                        $"unknown outcome '{value}' (expected good|neutral|bad)");
            }
        }
    }
}
