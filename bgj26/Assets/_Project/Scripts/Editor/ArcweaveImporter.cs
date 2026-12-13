using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using BGJ26.Story;
using UnityEditor;
using UnityEngine;

namespace BGJ26.Editor
{
    /// <summary>
    /// Imports an Arcweave JSON export into canonical story files under
    /// Assets/_Project/Story/Resources/Story/.
    /// Menu:  Tools/BGJ26/Import Arcweave Export…
    /// Entry: ArcweaveImporter.ImportFile(path, interactive:false) for scripted use.
    /// </summary>
    public static class ArcweaveImporter
    {
        private const string StoryOutputFolder = "Assets/_Project/Story/Resources/Story";

        // -----------------------------------------------------------------------

        [MenuItem("Tools/BGJ26/Import Arcweave Export\u2026")]
        public static void ImportMenu()
        {
            string path = EditorUtility.OpenFilePanel("Arcweave export", "", "json");
            if (!string.IsNullOrEmpty(path))
                ImportFile(path, true);
        }

        /// <summary>
        /// CLI entry: -executeMethod BGJ26.Editor.ArcweaveImporter.ImportFromCli
        /// Reads the export path from command-line args after a "--arcweave-path" flag,
        /// or from the ARCWEAVE_PATH environment variable as fallback.
        /// </summary>
        public static void ImportFromCli()
        {
            string exportPath = string.Empty;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "--arcweave-path") { exportPath = args[i + 1]; break; }

            if (string.IsNullOrEmpty(exportPath))
                exportPath = System.Environment.GetEnvironmentVariable("ARCWEAVE_PATH") ?? string.Empty;

            if (string.IsNullOrEmpty(exportPath))
            {
                Debug.LogError("Arcweave import: no path given. Pass --arcweave-path <file> or set ARCWEAVE_PATH.");
                EditorApplication.Exit(1);
                return;
            }

            ImportFile(exportPath, false);
        }


        public static void ImportFile(string exportPath, bool interactive)
        {
            // ---- read & parse -------------------------------------------------
            string json;
            try { json = File.ReadAllText(exportPath); }
            catch (Exception e)
            {
                Debug.LogError($"Arcweave import: cannot read '{exportPath}': {e.Message}");
                return;
            }

            object root;
            try { root = MiniJson.Deserialize(json); }
            catch (FormatException e)
            {
                Debug.LogError($"Arcweave import: malformed export JSON: {e.Message}");
                return;
            }

            var rootObj = MiniJson.Obj(root);
            if (rootObj == null)
            {
                Debug.LogError("Arcweave import: export root is not a JSON object");
                return;
            }

            // ---- exportVersion guard ------------------------------------------
            double version = rootObj.TryGetValue("exportVersion", out var vObj)
                ? MiniJson.Num(vObj) : 0;
            if (version != 1)
            {
                Debug.LogError(
                    $"Arcweave import: unsupported exportVersion {version} (expected 1). Aborting.");
                return;
            }

            // ---- top-level maps -----------------------------------------------
            var boards      = MiniJson.Obj(rootObj.TryGetValue("boards",      out var bRaw)   ? bRaw   : null) ?? new Dictionary<string, object>();
            var elements    = MiniJson.Obj(rootObj.TryGetValue("elements",    out var eRaw)   ? eRaw   : null) ?? new Dictionary<string, object>();
            var connections = MiniJson.Obj(rootObj.TryGetValue("connections", out var cRaw)   ? cRaw   : null) ?? new Dictionary<string, object>();
            var components  = MiniJson.Obj(rootObj.TryGetValue("components",  out var cpRaw)  ? cpRaw  : null) ?? new Dictionary<string, object>();
            string startingElement = rootObj.TryGetValue("startingElement", out var seRaw)
                ? MiniJson.Str(seRaw) : string.Empty;

            // ---- _defaults.json (needed for __wrong node text) ----------------
            StoryDefaults defaults;
            try { defaults = StoryDatabase.LoadDefaults(); }
            catch (StoryFormatException e)
            {
                Debug.LogError($"Arcweave import: cannot load _defaults.json: {e.Message}");
                return;
            }

            // ---- per-board conversion -----------------------------------------
            var findings          = new List<Finding>();
            var pendingDocs       = new List<StoryDoc>();
            var allEmotionIdsUsed = new SortedSet<string>(StringComparer.Ordinal);

            foreach (var boardKv in boards)
            {
                var board = MiniJson.Obj(boardKv.Value);
                if (board == null) continue;

                // skip root (meta) board and boards that contain no elements
                bool isRoot = board.TryGetValue("root", out var rootFlag) && MiniJson.Bool(rootFlag);
                if (isRoot) continue;
                if (!board.ContainsKey("elements")) continue;

                string boardCustomId;
                if (board.TryGetValue("customId", out var cidRaw) &&
                    !string.IsNullOrEmpty(MiniJson.Str(cidRaw)))
                {
                    boardCustomId = MiniJson.Str(cidRaw);
                }
                else
                {
                    string rawName = board.TryGetValue("name", out var nm) ? MiniJson.Str(nm) : "";
                    boardCustomId = Slug(rawName);
                }

                string displayName = board.TryGetValue("name", out var dnRaw)
                    ? MiniJson.Str(dnRaw) : boardCustomId;

                var doc = ImportBoard(
                    boardCustomId, displayName,
                    board, elements, connections, components,
                    startingElement, defaults,
                    findings, allEmotionIdsUsed);

                if (doc != null) pendingDocs.Add(doc);
            }

            // ---- always write import log (error & emotion list) ---------------
            WriteImportLog(findings, allEmotionIdsUsed);

            // ---- all-or-nothing: abort on any error ---------------------------
            int errorCount = findings.Count(f => f.IsError);
            if (errorCount > 0)
            {
                Debug.LogError(
                    $"Arcweave import failed: {errorCount} error(s). See Logs/story-import.txt");
                return;
            }

            // ---- build (path, json) pairs -------------------------------------
            var targets = new List<(string path, string json)>();
            foreach (var doc in pendingDocs)
            {
                string outPath = Path.Combine(StoryOutputFolder, doc.chapterId + ".json");
                targets.Add((outPath.Replace('\\', '/'), JsonUtility.ToJson(doc, prettyPrint: true)));
            }

            // ---- overwrite confirmation when interactive ----------------------
            if (interactive)
            {
                var existing = targets
                    .Where(t => File.Exists(t.path))
                    .Select(t => Path.GetFileName(t.path))
                    .ToList();

                if (existing.Count > 0)
                {
                    bool ok = EditorUtility.DisplayDialog(
                        "Overwrite story files?",
                        "This will overwrite:\n" + string.Join("\n", existing),
                        "Overwrite", "Cancel");
                    if (!ok) return;
                }
            }

            // ---- write files -------------------------------------------------
            Directory.CreateDirectory(StoryOutputFolder);
            var utf8NoBom = new UTF8Encoding(false);
            foreach (var (path, j) in targets)
                File.WriteAllText(path, j, utf8NoBom);

            AssetDatabase.Refresh();
            StoryValidator.RunFromCli();
        }

        // =======================================================================
        // Board → StoryDoc
        // =======================================================================

        private static StoryDoc ImportBoard(
            string chapterId,
            string displayName,
            Dictionary<string, object> board,
            Dictionary<string, object> elements,
            Dictionary<string, object> connections,
            Dictionary<string, object> components,
            string startingElement,
            StoryDefaults defaults,
            List<Finding> findings,
            SortedSet<string> allEmotionIdsUsed)
        {
            string file = chapterId + ".json";

            // ---- gather element/connection id lists for this board ------------
            var elementIds    = AsList(board, "elements");
            var connectionIds = AsList(board, "connections");

            var elementIdSet = new HashSet<string>(elementIds, StringComparer.Ordinal);

            // build a dict of this board's connections only
            var boardConns = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (string cid in connectionIds)
            {
                if (connections.TryGetValue(cid, out var cv))
                {
                    var cd = MiniJson.Obj(cv);
                    if (cd != null) boardConns[cid] = cd;
                }
            }

            // ---- entry detection ---------------------------------------------
            var targeted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var cd in boardConns.Values)
            {
                string tid = StrField(cd, "targetid");
                if (!string.IsNullOrEmpty(tid)) targeted.Add(tid);
            }

            var candidates = elementIds.Where(id => !targeted.Contains(id)).ToList();

            string entryElementId;
            if (!string.IsNullOrEmpty(startingElement) && elementIdSet.Contains(startingElement))
            {
                entryElementId = startingElement;
            }
            else if (candidates.Count == 1)
            {
                entryElementId = candidates[0];
            }
            else
            {
                string listing = string.Join(", ",
                    candidates.Select(id => $"'{GetRawTitle(elements, id)}'"));
                findings.Add(Err(file, null,
                    $"expected exactly 1 entry element (never a targetid), found {candidates.Count}: {listing}"));
                entryElementId = candidates.Count > 0 ? candidates[0] : "";
            }

            // ---- pre-compute nodeId and title tags for all elements ----------
            // (needed for forward-reference resolution when building nextId values)
            var nodeIdByElement    = new Dictionary<string, string>(StringComparer.Ordinal);
            var titleInfoByElement = new Dictionary<string, TitleInfo>(StringComparer.Ordinal);

            foreach (string elId in elementIds)
            {
                var el = GetElement(elements, elId);
                if (el == null) continue;

                string rawTitle = HtmlToText(StrField(el, "title"));
                var info = ParseTitleTags(rawTitle);
                titleInfoByElement[elId] = info;
                nodeIdByElement[elId] = Slug(info.CleanTitle) + "_" +
                    elId.Substring(0, Math.Min(8, elId.Length));
            }

            // ---- chapter order comes from #order: tag on the entry element ---
            int chapterOrder = 0;
            if (!string.IsNullOrEmpty(entryElementId) &&
                titleInfoByElement.TryGetValue(entryElementId, out var entryTi) &&
                entryTi.Order.HasValue)
            {
                chapterOrder = entryTi.Order.Value;
            }

            // ---- build node list in board.elements[] order -------------------
            var nodes = new List<StoryNode>();

            foreach (string elId in elementIds)
            {
                var el = GetElement(elements, elId);
                if (el == null) continue;

                string nodeId = nodeIdByElement[elId];
                var info      = titleInfoByElement[elId];

                // text & speaker
                string rawContent = StrField(el, "content");
                string text       = HtmlToText(rawContent);
                string speaker    = ExtractSpeaker(el, text, components, out text);

                // outputs for this element in declared order
                var outputConnIds = AsList(el, "outputs");
                var outputConns   = outputConnIds
                    .Select(id => boardConns.TryGetValue(id, out var c) ? c : null)
                    .ToList();

                var nodeSetFlags = new List<string>(info.Flags);

                if (info.SoundTagCount > 0)
                {
                    if (info.SoundTagCount != 1)
                        findings.Add(Err(file, nodeId, "sound node must have exactly one #sound: tag"));
                    else if (!Regex.IsMatch(info.Sound, @"\A[A-Za-z0-9_]+\z"))
                        findings.Add(Err(file, nodeId, "#sound: must name a clip without its file extension"));
                    else if (info.IsBrew || info.HasSoundConflictingTag)
                        findings.Add(Err(file, nodeId, "#sound: cannot be mixed with #brew, #iksir, #end:, #gazete:, #sprite: or #anim:"));
                    else if (outputConns.Count != 1)
                        findings.Add(Err(file, nodeId,
                            $"sound node must have exactly 1 output, found {outputConns.Count}"));
                    else
                    {
                        string targetElId = outputConns[0] != null ? StrField(outputConns[0], "targetid") : "";
                        string targetNodeId = ResolveNodeId(nodeIdByElement, targetElId, findings, file, nodeId, "sound nextId");
                        nodes.Add(new StoryNode
                        {
                            id = nodeId, kind = "sound", sound = info.Sound, nextId = targetNodeId,
                            setFlags       = nodeSetFlags.ToArray(),
                            targetEmotions = Array.Empty<string>(),
                            choices        = Array.Empty<StoryChoice>(),
                            routes         = Array.Empty<VerdictRoute>()
                        });
                    }
                    continue;
                }

                // ---- KIND DECISION (in spec order) ---------------------------

                // 1. brew tag
                if (info.IsBrew)
                {
                    EmitBrewNodes(nodeId, speaker, text, nodeSetFlags, outputConns,
                        nodeIdByElement, defaults, file, nodes, findings,
                        allEmotionIdsUsed, info);
                    continue;
                }

                // 2. gazete tag — full-screen newspaper, behaves like a line node (single
                // next, tap-anywhere-to-continue is a view-layer concern) but carries no
                // speaker/choices and names a pre-made sprite instead of dynamic text.
                if (!string.IsNullOrEmpty(info.Gazete))
                {
                    if (outputConns.Count != 1)
                    {
                        findings.Add(Err(file, nodeId,
                            $"gazete node must have exactly 1 output, found {outputConns.Count}"));
                    }
                    else
                    {
                        string targetElId   = outputConns[0] != null ? StrField(outputConns[0], "targetid") : "";
                        string targetNodeId = ResolveNodeId(nodeIdByElement, targetElId, findings, file, nodeId, "gazete nextId");
                        nodes.Add(new StoryNode
                        {
                            id = nodeId, kind = "gazete", speaker = "", text = text,
                            nextId         = targetNodeId, sprite = "", anim = "", gazete = info.Gazete,
                            setFlags       = nodeSetFlags.ToArray(),
                            targetEmotions = Array.Empty<string>(),
                            choices        = Array.Empty<StoryChoice>(),
                            routes         = Array.Empty<VerdictRoute>()
                        });
                    }
                    continue;
                }

                // 3. no outputs → end
                if (outputConns.Count == 0)
                {
                    string outcome = info.EndOutcome;
                    if (string.IsNullOrEmpty(outcome))
                    {
                        outcome = "neutral";
                        findings.Add(Warn(file, nodeId, "ending has no #end: tag, defaulting to neutral"));
                    }
                    nodes.Add(new StoryNode
                    {
                        id = nodeId, kind = "end", speaker = speaker, text = text,
                        outcome = outcome, nextId = "", sprite = info.Sprite, anim = info.Anim,
                        setFlags       = nodeSetFlags.ToArray(),
                        targetEmotions = Array.Empty<string>(),
                        choices        = Array.Empty<StoryChoice>(),
                        routes         = Array.Empty<VerdictRoute>()
                    });
                    continue;
                }

                // 4+. determine how many outputs are labeled
                int labeledCount   = outputConns.Count(c => c != null && HasLabel(c));
                int unlabeledCount = outputConns.Count - labeledCount;

                if (labeledCount > 0 && unlabeledCount > 0)
                {
                    findings.Add(Err(file, nodeId, "mixed labeled and unlabeled outputs"));
                    // fall through; treat as choice so we still emit something
                }

                // 5. any labeled → choice
                if (labeledCount > 0)
                {
                    var choices = new List<StoryChoice>();
                    foreach (var conn in outputConns)
                    {
                        if (conn == null) continue;
                        string rawLabel  = StrField(conn, "label");
                        string labelText = HtmlToText(rawLabel);
                        var (require, forbid, cleanText) = ExtractChoiceConditions(labelText);
                        cleanText = StripLeadingDash(cleanText);

                        string targetElId   = StrField(conn, "targetid");
                        string targetNodeId = ResolveNodeId(nodeIdByElement, targetElId, findings, file, nodeId, "choice target");

                        choices.Add(new StoryChoice
                        {
                            text         = cleanText,
                            nextId       = targetNodeId,
                            requireFlags = require.ToArray(),
                            forbidFlags  = forbid.ToArray(),
                            setFlags     = Array.Empty<string>()
                        });
                    }
                    nodes.Add(new StoryNode
                    {
                        id = nodeId, kind = "choice", speaker = speaker, text = text,
                        nextId         = "", sprite = info.Sprite, anim = info.Anim,
                        setFlags       = nodeSetFlags.ToArray(),
                        targetEmotions = Array.Empty<string>(),
                        choices        = choices.ToArray(),
                        routes         = Array.Empty<VerdictRoute>()
                    });
                    continue;
                }

                // 6. exactly one unlabeled → line
                if (outputConns.Count == 1)
                {
                    string targetElId   = outputConns[0] != null ? StrField(outputConns[0], "targetid") : "";
                    string targetNodeId = ResolveNodeId(nodeIdByElement, targetElId, findings, file, nodeId, "line nextId");
                    nodes.Add(new StoryNode
                    {
                        id = nodeId, kind = "line", speaker = speaker, text = text,
                        nextId         = targetNodeId, sprite = info.Sprite, anim = info.Anim,
                        setFlags       = nodeSetFlags.ToArray(),
                        targetEmotions = Array.Empty<string>(),
                        choices        = Array.Empty<StoryChoice>(),
                        routes         = Array.Empty<VerdictRoute>()
                    });
                    continue;
                }

                // 7. two or more unlabeled → error
                findings.Add(Err(file, nodeId,
                    $"{outputConns.Count} unlabeled outputs, cannot pick one"));
            }

            // ---- reorder: entry node first -----------------------------------
            string entryNodeId = nodeIdByElement.TryGetValue(entryElementId, out var en) ? en : "";
            nodes = ReorderEntryFirst(nodes, entryNodeId);

            return new StoryDoc
            {
                schemaVersion = 1,
                order         = chapterOrder,
                chapterId     = chapterId,
                displayName   = displayName,
                entryNodeId   = entryNodeId,
                requireFlags  = Array.Empty<string>(),
                forbidFlags   = Array.Empty<string>(),
                nodes         = nodes.ToArray()
            };
        }

        // =======================================================================
        // Brew expansion: brew node + verdict node + __wrong end node
        // =======================================================================

        private static void EmitBrewNodes(
            string nodeId,
            string speaker,
            string text,
            List<string> setFlags,
            List<Dictionary<string, object>> outputConns,
            Dictionary<string, string> nodeIdByElement,
            StoryDefaults defaults,
            string file,
            List<StoryNode> nodes,
            List<Finding> findings,
            SortedSet<string> allEmotionIdsUsed,
            TitleInfo info)
        {
            // collect ordered distinct emotion ids from outputs (for targetEmotions)
            var orderedEmotionIds = new List<string>();
            var seenEmotionIds    = new HashSet<string>(StringComparer.Ordinal);

            // verdict node — one route per brew output + trailing catch-all
            var routes = new List<VerdictRoute>();
            string otherTargetNodeId = null;
            foreach (var conn in outputConns)
            {
                if (conn == null) continue;

                string rawLabel = StrField(conn, "label");
                var idMatch = Regex.Match(HtmlToText(rawLabel), @"#iksir:([A-Za-z0-9_]+)", RegexOptions.IgnoreCase);
                if (!idMatch.Success)
                {
                    findings.Add(Err(file, nodeId, "brew branch label has no #iksir:<id> tag"));
                    continue;
                }
                string emotionId = idMatch.Groups[1].Value;

                string targetElId   = StrField(conn, "targetid");
                string targetNodeId = ResolveNodeId(nodeIdByElement, targetElId, findings, file, nodeId, "brew route target");

                if (string.Equals(emotionId, "other", StringComparison.OrdinalIgnoreCase))
                {
                    if (otherTargetNodeId != null)
                        findings.Add(Err(file, nodeId, "only one #iksir:other branch is allowed"));
                    else
                        otherTargetNodeId = targetNodeId ?? "";
                    continue;
                }

                routes.Add(new VerdictRoute { emotionId = emotionId, nextId = targetNodeId });

                if (!string.IsNullOrEmpty(emotionId) && emotionId != "*")
                {
                    allEmotionIdsUsed.Add(emotionId);
                    if (seenEmotionIds.Add(emotionId))
                        orderedEmotionIds.Add(emotionId);
                }
            }

            // Keep the wildcard last so specific potion routes take precedence.
            // The existing mixed-potion knob makes the authored fallback serveable.
            if (otherTargetNodeId != null)
            {
                if (!seenEmotionIds.Add("uyumsuz"))
                    findings.Add(Err(file, nodeId, "#iksir:other and #iksir:uyumsuz cannot share a brew node"));
                orderedEmotionIds.Add("uyumsuz");
                allEmotionIdsUsed.Add("uyumsuz");
            }
            routes.Add(new VerdictRoute { emotionId = "*", nextId = otherTargetNodeId ?? nodeId + "__wrong" });

            // brew node
            nodes.Add(new StoryNode
            {
                id = nodeId, kind = "brew", speaker = speaker, text = text,
                nextId         = nodeId + "__verdict", sprite = info.Sprite, anim = info.Anim,
                setFlags       = setFlags.ToArray(),
                targetEmotions = orderedEmotionIds.ToArray(),
                choices        = Array.Empty<StoryChoice>(),
                routes         = Array.Empty<VerdictRoute>()
            });

            // verdict node
            nodes.Add(new StoryNode
            {
                id = nodeId + "__verdict", kind = "verdict",
                speaker = "", text = "", nextId = "", sprite = "", anim = "",
                setFlags       = Array.Empty<string>(),
                targetEmotions = Array.Empty<string>(),
                choices        = Array.Empty<StoryChoice>(),
                routes         = routes.ToArray()
            });

            // __wrong end node
            if (otherTargetNodeId != null) return;

            nodes.Add(new StoryNode
            {
                id = nodeId + "__wrong", kind = "end",
                speaker = speaker, text = defaults.wrongPotionText,
                outcome = defaults.wrongPotionOutcome, nextId = "", sprite = "", anim = "",
                setFlags       = Array.Empty<string>(),
                targetEmotions = Array.Empty<string>(),
                choices        = Array.Empty<StoryChoice>(),
                routes         = Array.Empty<VerdictRoute>()
            });
        }

        // =======================================================================
        // Text & slug helpers
        // =======================================================================

        private static readonly Regex HtmlTagRegex = new Regex(
            "<[^>]+>", RegexOptions.Compiled);

        /// <summary>
        /// Converts Arcweave HTML content to plain display text.
        /// </summary>
        internal static string HtmlToText(string html)
        {
            if (string.IsNullOrEmpty(html)) return string.Empty;

            string s = html;
            // consecutive paragraph break → newline
            s = Regex.Replace(s, @"</p>\s*<p>", "\n", RegexOptions.IgnoreCase);
            // line break tags → newline
            s = Regex.Replace(s, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);
            // strip all remaining HTML tags (span inner text preserved automatically)
            s = HtmlTagRegex.Replace(s, "");
            // HTML entities
            s = s.Replace("&amp;",  "&")
                 .Replace("&lt;",   "<")
                 .Replace("&gt;",   ">")
                 .Replace("&quot;", "\"")
                 .Replace("&#39;",  "'")
                 .Replace("&nbsp;", " ");
            // collapse 3+ newlines to 2
            s = Regex.Replace(s, @"\n{3,}", "\n\n");
            return s.Trim();
        }

        // Turkish transliteration table (both cases map to lowercase latin)
        private static readonly Dictionary<char, char> Translit =
            new Dictionary<char, char>
            {
                {'ç','c'}, {'Ç','c'},
                {'ğ','g'}, {'Ğ','g'},
                {'ı','i'}, {'İ','i'},
                {'ö','o'}, {'Ö','o'},
                {'ş','s'}, {'Ş','s'},
                {'ü','u'}, {'Ü','u'}
            };

        /// <summary>
        /// Lowercases + transliterates Turkish chars + collapses non-alnum runs to '_'.
        /// Caps at 32 chars. Falls back to "node" when empty.
        /// </summary>
        internal static string Slug(string input)
        {
            if (string.IsNullOrEmpty(input)) return "node";

            var sb = new StringBuilder(input.Length);
            foreach (char c in input)
            {
                if (Translit.TryGetValue(c, out char mapped))
                    sb.Append(mapped);
                else if (char.IsLetterOrDigit(c))
                    sb.Append(char.ToLowerInvariant(c));
                else
                    sb.Append('_');
            }

            // collapse consecutive underscores and trim edges
            string collapsed = Regex.Replace(sb.ToString(), "_+", "_").Trim('_');

            // cap at 32 chars without leaving a trailing underscore
            if (collapsed.Length > 32)
                collapsed = collapsed.Substring(0, 32).TrimEnd('_');

            return string.IsNullOrEmpty(collapsed) ? "node" : collapsed;
        }

        // -----------------------------------------------------------------------

        private sealed class TitleInfo
        {
            public bool IsBrew;
            public string EndOutcome = "";   // empty = untagged
            public List<string> Flags = new List<string>();
            public int? Order;
            public string Sprite = "";
            public string Anim = "";
            public string Gazete = "";
            public string Sound = "";
            public int SoundTagCount;
            public bool HasSoundConflictingTag;
            public string CleanTitle = "";
        }

        /// <summary>
        /// Detects and strips #brew/#iksir and metadata tags such as #end:x or #sound:x from a
        /// plain-text title. Colon-tags
        /// are removed entirely; the '#' sigil before bare brew-word tags is removed (keeping
        /// the word so the slug includes it, e.g. "#iksir yapımı" → slug "iksir_yapimi").
        /// </summary>
        private static TitleInfo ParseTitleTags(string rawTitle)
        {
            rawTitle = rawTitle ?? string.Empty;
            var info = new TitleInfo();

            info.IsBrew = Regex.IsMatch(rawTitle, @"#\s*(brew|iksir)\b", RegexOptions.IgnoreCase);

            var endMatch = Regex.Match(rawTitle, @"#end:(good|neutral|bad)", RegexOptions.IgnoreCase);
            if (endMatch.Success) info.EndOutcome = endMatch.Groups[1].Value.ToLowerInvariant();

            foreach (Match m in Regex.Matches(rawTitle, @"#flag:([A-Za-z0-9_]+)", RegexOptions.IgnoreCase))
                info.Flags.Add(m.Groups[1].Value);

            var orderMatch = Regex.Match(rawTitle, @"#order:(\d+)", RegexOptions.IgnoreCase);
            if (orderMatch.Success && int.TryParse(orderMatch.Groups[1].Value, out int ord))
                info.Order = ord;

            var spriteMatch = Regex.Match(rawTitle, @"#sprite:([A-Za-z0-9_]+)", RegexOptions.IgnoreCase);
            if (spriteMatch.Success) info.Sprite = spriteMatch.Groups[1].Value;

            var animMatch = Regex.Match(rawTitle, @"#anim:([A-Za-z0-9_]+)", RegexOptions.IgnoreCase);
            if (animMatch.Success) info.Anim = animMatch.Groups[1].Value;

            var gazeteMatch = Regex.Match(rawTitle, @"#gazete:([A-Za-z0-9_]+)", RegexOptions.IgnoreCase);
            if (gazeteMatch.Success) info.Gazete = gazeteMatch.Groups[1].Value;

            var soundTags = Regex.Matches(rawTitle, @"#sound:([^#\s]*)", RegexOptions.IgnoreCase);
            info.SoundTagCount = soundTags.Count;
            if (info.SoundTagCount > 0)
            {
                info.Sound = soundTags[0].Groups[1].Value;
                info.HasSoundConflictingTag = Regex.IsMatch(rawTitle, @"#(end|gazete|sprite|anim):", RegexOptions.IgnoreCase);
                rawTitle = Regex.Replace(rawTitle, @"#sound:[^#\s]*", "", RegexOptions.IgnoreCase);
            }

            // remove colon-tags wholesale
            string clean = Regex.Replace(rawTitle, @"#(end|flag|order|sprite|anim|gazete):\S+", "", RegexOptions.IgnoreCase);
            // remove bare '#' sigils (bare brew markers — keep the word itself)
            clean = clean.Replace("#", "");
            clean = Regex.Replace(clean, @"\s+", " ").Trim();
            info.CleanTitle = clean;
            return info;
        }

        // -----------------------------------------------------------------------

        private static readonly Regex SpeakerRegex = new Regex(
            @"^\s*-\s*([^:\n]{1,24})\s*:\s*", RegexOptions.Compiled);

        /// <summary>
        /// Resolves speaker from component list first, then from "-Name: ..." prefix in text.
        /// Returns the extracted speaker and sets <paramref name="textOut"/> to the
        /// remainder (prefix stripped when matched via regex).
        /// </summary>
        private static string ExtractSpeaker(
            Dictionary<string, object> el,
            string text,
            Dictionary<string, object> components,
            out string textOut)
        {
            textOut = text;

            var compList = MiniJson.Arr(el.TryGetValue("components", out var ca) ? ca : null);
            if (compList != null && compList.Count > 0)
            {
                string compId = MiniJson.Str(compList[0]);
                if (!string.IsNullOrEmpty(compId) && components.TryGetValue(compId, out var cv))
                {
                    var cd = MiniJson.Obj(cv);
                    if (cd != null)
                        return MiniJson.Str(cd.TryGetValue("name", out var nm) ? nm : null);
                }
            }

            var m = SpeakerRegex.Match(text);
            if (m.Success)
            {
                textOut = text.Substring(m.Length);
                return m.Groups[1].Value.Trim();
            }

            return string.Empty;
        }

        // -----------------------------------------------------------------------

        /// <summary>
        /// Extracts #if:x and #ifnot:x from button label text, populates
        /// requireFlags / forbidFlags, and strips those tags from the visible text.
        /// </summary>
        private static (List<string> require, List<string> forbid, string text)
            ExtractChoiceConditions(string text)
        {
            var require = new List<string>();
            var forbid  = new List<string>();

            // process #ifnot: before #if: (longer match first, avoids partial overlap)
            foreach (Match m in Regex.Matches(text, @"#ifnot:([A-Za-z0-9_]+)", RegexOptions.IgnoreCase))
                forbid.Add(m.Groups[1].Value);
            string stripped = Regex.Replace(text, @"#ifnot:[A-Za-z0-9_]+", "", RegexOptions.IgnoreCase);

            foreach (Match m in Regex.Matches(stripped, @"#if:([A-Za-z0-9_]+)", RegexOptions.IgnoreCase))
                require.Add(m.Groups[1].Value);
            stripped = Regex.Replace(stripped, @"#if:[A-Za-z0-9_]+", "", RegexOptions.IgnoreCase);

            stripped = Regex.Replace(stripped, @"\s+", " ").Trim();
            return (require, forbid, stripped);
        }

        /// <summary>
        /// Strips a leading dash (Arcweave speech-dash convention on connection labels,
        /// e.g. "-Ama nasıl yapacağım…").
        /// </summary>
        private static string StripLeadingDash(string text) =>
            Regex.Replace(text, @"^-\s*", "");

        // -----------------------------------------------------------------------
        // Small field-access helpers
        // -----------------------------------------------------------------------

        private static bool HasLabel(Dictionary<string, object> conn)
        {
            string raw = StrField(conn, "label");
            return !string.IsNullOrWhiteSpace(HtmlToText(raw));
        }

        private static string StrField(Dictionary<string, object> d, string key) =>
            (d != null && d.TryGetValue(key, out var v)) ? MiniJson.Str(v) : string.Empty;

        private static List<string> AsList(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.TryGetValue(key, out var v)) return new List<string>();
            var arr = MiniJson.Arr(v);
            if (arr == null) return new List<string>();
            return arr.Select(MiniJson.Str).Where(s => !string.IsNullOrEmpty(s)).ToList();
        }

        private static Dictionary<string, object> GetElement(
            Dictionary<string, object> elements, string id)
        {
            if (!elements.TryGetValue(id, out var v)) return null;
            return MiniJson.Obj(v);
        }

        private static string GetRawTitle(Dictionary<string, object> elements, string id)
        {
            var el = GetElement(elements, id);
            if (el == null) return id;
            return HtmlToText(StrField(el, "title"));
        }

        private static string ResolveNodeId(
            Dictionary<string, string> nodeIdByElement,
            string targetElId,
            List<Finding> findings,
            string file,
            string fromNodeId,
            string context)
        {
            if (nodeIdByElement.TryGetValue(targetElId, out var nid)) return nid;
            // forward-reference or cross-board: include the uuid tail as-is
            // (validator will catch dangling references later)
            return targetElId;
        }

        private static List<StoryNode> ReorderEntryFirst(List<StoryNode> nodes, string entryNodeId)
        {
            if (string.IsNullOrEmpty(entryNodeId)) return nodes;
            int idx = nodes.FindIndex(n => n.id == entryNodeId);
            if (idx <= 0) return nodes; // already first (or not found)
            var result = new List<StoryNode>(nodes.Count) { nodes[idx] };
            for (int i = 0; i < nodes.Count; i++)
                if (i != idx) result.Add(nodes[i]);
            return result;
        }

        // -----------------------------------------------------------------------
        // Log file
        // -----------------------------------------------------------------------

        private static void WriteImportLog(List<Finding> findings, SortedSet<string> emotionIdsUsed)
        {
            string logsDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs");
            Directory.CreateDirectory(logsDir);
            string logPath = Path.Combine(logsDir, "story-import.txt");

            int errors   = findings.Count(f => f.IsError);
            int warnings = findings.Count - errors;

            var lines = new List<string>();
            foreach (var f in findings)
            {
                string level = f.IsError ? "ERROR" : "WARN";
                string loc   = string.IsNullOrEmpty(f.NodeId) ? f.File : $"{f.File}:{f.NodeId}";
                lines.Add($"{level} {loc}: {f.Message}");
            }
            lines.Add($"{errors} errors, {warnings} warnings");
            lines.Add(string.Empty);
            lines.Add("Required emotions:");
            if (emotionIdsUsed.Count == 0) lines.Add("(none)");
            else foreach (string id in emotionIdsUsed) lines.Add("- " + id);

            File.WriteAllText(logPath, string.Join("\n", lines));
        }

        // -----------------------------------------------------------------------

        private sealed class Finding
        {
            public bool   IsError;
            public string File;
            public string NodeId;   // null = document-level
            public string Message;
        }

        private static Finding Err(string file, string nodeId, string message) =>
            new Finding { IsError = true, File = file, NodeId = nodeId, Message = message };

        private static Finding Warn(string file, string nodeId, string message) =>
            new Finding { IsError = false, File = file, NodeId = nodeId, Message = message };
    }
}
