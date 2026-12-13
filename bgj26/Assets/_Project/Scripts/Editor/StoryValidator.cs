using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BGJ26.Potion;
using BGJ26.Story;
using UnityEditor;
using UnityEngine;

namespace BGJ26.Editor
{
    /// <summary>
    /// Validates all canonical story files under Resources/Story against structural rules.
    /// Menu: Tools/BGJ26/Validate Story
    /// CLI:  -executeMethod BGJ26.Editor.StoryValidator.RunFromCli
    /// Output: Logs/story-validation.txt
    /// </summary>
    public static class StoryValidator
    {
        private sealed class Finding
        {
            public bool IsError;
            public string File;
            public string NodeId;   // null = document-level finding
            public string Message;
        }

        // -----------------------------------------------------------------------

        [MenuItem("Tools/BGJ26/Validate Story")]
        public static void Run()
        {
            int errors = RunFromCli();
            string summary = errors > 0
                ? $"Story validation found {errors} error(s). See Logs/story-validation.txt"
                : "Story validation passed. See Logs/story-validation.txt";
            Debug.Log(summary);
        }

        /// <summary>
        /// Validates all chapters. Writes Logs/story-validation.txt.
        /// Returns the number of ERRORs. Never calls EditorApplication.Exit.
        /// </summary>
        public static int RunFromCli()
        {
            var findings = new List<Finding>();

            // --- 1. load docs per-file so a bad file doesn't abort the rest ---
            var docs = new List<StoryDoc>();
            var seenChapterIds = new Dictionary<string, string>(StringComparer.Ordinal); // chapterId → first filename

            var assets = Resources.LoadAll<TextAsset>(StoryDatabase.ResourceFolder);
            foreach (var asset in assets)
            {
                if (asset == null) continue;
                if (asset.name.Length == 0 || asset.name[0] == '_') continue;

                string file = asset.name + ".json";
                try
                {
                    var doc = StoryDatabase.Parse(asset.text, file);

                    if (seenChapterIds.TryGetValue(doc.chapterId, out string firstFile))
                    {
                        findings.Add(Err(file, null,
                            $"duplicate chapterId '{doc.chapterId}' (also used by {firstFile})"));
                    }
                    else
                    {
                        seenChapterIds[doc.chapterId] = file;
                    }

                    docs.Add(doc);
                }
                catch (StoryFormatException e)
                {
                    // e.Message already contains "source:nodeId: message" or "source: message"
                    findings.Add(Err(file, null, e.Message));
                }
                catch (Exception e)
                {
                    findings.Add(Err(file, null, "unexpected error loading file: " + e.Message));
                }
            }

            // --- 2. load brew config (needed for route/targetEmotions emotionId checks) ---
            BrewConfig brewConfig = null;
            try { brewConfig = StoryDatabase.LoadBrewConfig(); }
            catch (StoryFormatException e)
            {
                findings.Add(Err("_brewing.json", null, e.Message));
            }

            var emotionIds = new HashSet<string>(StringComparer.Ordinal);
            if (brewConfig?.emotions != null)
                foreach (var em in brewConfig.emotions)
                    if (!string.IsNullOrEmpty(em.id)) emotionIds.Add(em.id);

            if (brewConfig?.emotions != null)
            {
                var herbIds = new HashSet<string>(StringComparer.Ordinal);
                if (brewConfig.herbs != null)
                    foreach (var h in brewConfig.herbs)
                        if (!string.IsNullOrEmpty(h.id)) herbIds.Add(h.id);

                foreach (var em in brewConfig.emotions)
                {
                    if (!em.HasRecipe) continue;
                    foreach (var herbId in em.recipe)
                        if (!herbIds.Contains(herbId))
                            findings.Add(Err("_brewing.json", null,
                                $"emotion '{em.id}' recipe references unknown herb '{herbId}'"));
                }
            }

            var spriteNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/_Project/Story/Resources/Characters" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (obj is Sprite s) spriteNames.Add(s.name);
            }
            var animNames = new HashSet<string>(StringComparer.Ordinal) { "titre", "zipla", "geri_cekil", "solup_git" };

            var gazeteSpriteNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/_Project/Story/Resources/Newspapers" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (obj is Sprite s) gazeteSpriteNames.Add(s.name);
            }

            var soundClipNames = new HashSet<string>(StringComparer.Ordinal);
            if (docs.Any(doc => doc.nodes.Any(node => node.kindEnum == NodeKind.Sound)))
                foreach (var clip in Resources.LoadAll<AudioClip>("ShopAudio/Story"))
                    soundClipNames.Add(clip.name);

            // --- 3. collect every flag that is ever SET across all chapters ------
            var everSetFlags = new HashSet<string>(StringComparer.Ordinal);
            foreach (var doc in docs)
            {
                foreach (var node in doc.nodes)
                {
                    foreach (var f in node.setFlags)   everSetFlags.Add(f);
                    foreach (var ch in node.choices)
                        foreach (var f in ch.setFlags) everSetFlags.Add(f);
                }
            }

            // runtime-set flags: the three fixed ones + brew_<emotionId> for every known emotion
            var runtimeFlags = new HashSet<string>(StringComparer.Ordinal)
            {
                "brew_missed", "brew_overheated", "brew_crystallized"
            };
            foreach (var id in emotionIds)
                runtimeFlags.Add("brew_" + id);

            // --- 4. per-document structural checks ------------------------------
            foreach (var doc in docs)
            {
                string file = doc.chapterId + ".json";
                ValidateDoc(doc, file, emotionIds, everSetFlags, runtimeFlags, spriteNames, animNames, gazeteSpriteNames, soundClipNames, findings);
            }

            // --- 5. write Logs/story-validation.txt -----------------------------
            WriteLog(findings);

            int errorCount   = findings.Count(f => f.IsError);
            int warningCount = findings.Count - errorCount;

            if (errorCount > 0)
                Debug.LogError(
                    $"Story validation failed: {errorCount} errors, {warningCount} warnings. " +
                    "See Logs/story-validation.txt");

            return errorCount;
        }

        // -----------------------------------------------------------------------

        private static void ValidateDoc(
            StoryDoc doc,
            string file,
            HashSet<string> emotionIds,
            HashSet<string> everSetFlags,
            HashSet<string> runtimeFlags,
            HashSet<string> spriteNames,
            HashSet<string> animNames,
            HashSet<string> gazeteSpriteNames,
            HashSet<string> soundClipNames,
            List<Finding> findings)
        {
            // entryNodeId must resolve
            if (string.IsNullOrEmpty(doc.entryNodeId) || doc.Node(doc.entryNodeId) == null)
                findings.Add(Err(file, null, $"entryNodeId '{doc.entryNodeId}' not found"));

            // per-node checks
            foreach (var node in doc.nodes)
            {
                if (!string.IsNullOrEmpty(node.sprite) && !spriteNames.Contains(node.sprite))
                    findings.Add(Err(file, node.id, $"unknown sprite '{node.sprite}'"));
                if (!string.IsNullOrEmpty(node.anim) && !animNames.Contains(node.anim))
                    findings.Add(Err(file, node.id, $"unknown anim '{node.anim}'"));
                if (node.kindEnum == NodeKind.Gazete && !gazeteSpriteNames.Contains(node.gazete))
                    findings.Add(Err(file, node.id, $"unknown gazete sprite '{node.gazete}'"));
                if (node.kindEnum == NodeKind.Sound)
                {
                    if (string.IsNullOrWhiteSpace(node.sound))
                        findings.Add(Err(file, node.id, "missing sound clip name"));
                    else if (!soundClipNames.Contains(node.sound))
                        findings.Add(Err(file, node.id, $"unknown story sound clip '{node.sound}'"));
                    if (node.choices.Length != 0 || node.routes.Length != 0)
                        findings.Add(Err(file, node.id, "sound node must have only a nextId exit"));
                }

                switch (node.kindEnum)
                {
                    case NodeKind.Line:
                    case NodeKind.Gazete:
                    case NodeKind.Sound:
                    case NodeKind.Brew:
                        if (string.IsNullOrEmpty(node.nextId))
                            findings.Add(Err(file, node.id, "missing nextId"));
                        else if (doc.Node(node.nextId) == null)
                            findings.Add(Err(file, node.id, $"nextId '{node.nextId}' not found"));

                        if (node.kindEnum == NodeKind.Brew)
                        {
                            foreach (var emo in node.targetEmotions)
                                if (emo != "*" && !emotionIds.Contains(emo))
                                    findings.Add(Err(file, node.id, $"unknown emotion '{emo}'"));
                        }
                        break;

                    case NodeKind.Choice:
                        if (node.choices.Length == 0)
                            findings.Add(Err(file, node.id, "choice node has no choices"));

                        for (int i = 0; i < node.choices.Length; i++)
                        {
                            var ch = node.choices[i];
                            if (string.IsNullOrEmpty(ch.nextId) || doc.Node(ch.nextId) == null)
                                findings.Add(Err(file, node.id,
                                    $"choice {i} nextId '{ch.nextId}' not found"));

                            foreach (var flag in ch.requireFlags)
                                if (!everSetFlags.Contains(flag) && !runtimeFlags.Contains(flag))
                                    findings.Add(Warn(file, node.id, $"flag '{flag}' is never set"));

                            foreach (var flag in ch.forbidFlags)
                                if (!everSetFlags.Contains(flag) && !runtimeFlags.Contains(flag))
                                    findings.Add(Warn(file, node.id, $"flag '{flag}' is never set"));
                        }
                        break;

                    case NodeKind.Verdict:
                        if (node.routes.Length == 0)
                        {
                            findings.Add(Err(file, node.id, "verdict node has no routes"));
                        }
                        else
                        {
                            var last = node.routes[node.routes.Length - 1];
                            if (last.emotionId != "*")
                                findings.Add(Err(file, node.id,
                                    "last route must be a catch-all (emotionId '*')"));
                        }

                        for (int i = 0; i < node.routes.Length; i++)
                        {
                            var route = node.routes[i];
                            if (string.IsNullOrEmpty(route.nextId) || doc.Node(route.nextId) == null)
                                findings.Add(Err(file, node.id,
                                    $"route {i} nextId '{route.nextId}' not found"));

                            if (route.emotionId != "*" && !emotionIds.Contains(route.emotionId))
                                findings.Add(Err(file, node.id,
                                    $"unknown emotion '{route.emotionId}'"));
                        }
                        break;

                    case NodeKind.End:
                        // outcome validity guaranteed by StoryDatabase.Parse → Normalize → ParseOutcome
                        break;
                }
            }

            // document-level flag references
            foreach (var flag in doc.requireFlags)
                if (!everSetFlags.Contains(flag) && !runtimeFlags.Contains(flag))
                    findings.Add(Warn(file, null, $"flag '{flag}' is never set"));

            foreach (var flag in doc.forbidFlags)
                if (!everSetFlags.Contains(flag) && !runtimeFlags.Contains(flag))
                    findings.Add(Warn(file, null, $"flag '{flag}' is never set"));

            // BFS reachability from entryNodeId
            if (!string.IsNullOrEmpty(doc.entryNodeId) && doc.Node(doc.entryNodeId) != null)
            {
                var visited = new HashSet<string>(StringComparer.Ordinal);
                var queue   = new Queue<string>();
                queue.Enqueue(doc.entryNodeId);
                visited.Add(doc.entryNodeId);

                while (queue.Count > 0)
                {
                    var n = doc.Node(queue.Dequeue());
                    if (n == null) continue;

                    var nextIds = new List<string>();
                    if (!string.IsNullOrEmpty(n.nextId)) nextIds.Add(n.nextId);
                    foreach (var ch in n.choices)
                        if (!string.IsNullOrEmpty(ch.nextId)) nextIds.Add(ch.nextId);
                    foreach (var r in n.routes)
                        if (!string.IsNullOrEmpty(r.nextId)) nextIds.Add(r.nextId);

                    foreach (var nid in nextIds)
                        if (doc.Node(nid) != null && visited.Add(nid))
                            queue.Enqueue(nid);
                }

                foreach (var n in doc.nodes)
                    if (!visited.Contains(n.id))
                        findings.Add(Warn(file, n.id, "unreachable from entry"));
            }
        }

        // -----------------------------------------------------------------------

        private static void WriteLog(List<Finding> findings)
        {
            string logsDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
            Directory.CreateDirectory(logsDir);
            string logPath = Path.Combine(logsDir, "story-validation.txt");

            int errors   = findings.Count(f => f.IsError);
            int warnings = findings.Count - errors;

            var lines = new List<string>(findings.Count + 1);
            foreach (var f in findings)
            {
                string level = f.IsError ? "ERROR" : "WARN";
                string loc   = string.IsNullOrEmpty(f.NodeId)
                    ? f.File
                    : $"{f.File}:{f.NodeId}";
                lines.Add($"{level} {loc}: {f.Message}");
            }
            lines.Add($"{errors} errors, {warnings} warnings");

            File.WriteAllText(logPath, string.Join("\n", lines));
        }

        // -----------------------------------------------------------------------

        private static Finding Err(string file, string nodeId, string message) =>
            new Finding { IsError = true, File = file, NodeId = nodeId, Message = message };

        private static Finding Warn(string file, string nodeId, string message) =>
            new Finding { IsError = false, File = file, NodeId = nodeId, Message = message };
    }
}
