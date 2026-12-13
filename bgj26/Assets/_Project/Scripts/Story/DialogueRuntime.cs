using System;
using System.Collections.Generic;
using BGJ26.Potion;

namespace BGJ26.Story
{
    /// <summary>
    /// Data-driven playback of one chapter. Plain C# on purpose: the smoke test drives it
    /// without a scene. Verdict nodes are resolved internally and never surfaced to the UI.
    /// </summary>
    public sealed class DialogueRuntime
    {
        private readonly StoryDoc _doc;
        private readonly StoryFlags _flags;
        private readonly List<StoryChoice> _visible = new List<StoryChoice>(8);

        public DialogueRuntime(StoryDoc doc, StoryFlags flags)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _flags = flags ?? throw new ArgumentNullException(nameof(flags));

            var entry = _doc.Node(_doc.entryNodeId);
            if (entry == null)
                throw new StoryFormatException(_doc.chapterId, _doc.entryNodeId, "entry node not found");

            Enter(entry);
        }

        public StoryDoc Doc => _doc;
        public StoryNode Current { get; private set; }
        public IReadOnlyList<StoryChoice> VisibleChoices => _visible;

        public bool AwaitingBrew => Current != null && Current.kindEnum == NodeKind.Brew;
        public bool Finished => Current != null && Current.kindEnum == NodeKind.End;
        public Outcome FinalOutcome => Current != null ? Current.outcomeEnum : Outcome.Neutral;

        /// <summary>True when the UI should show a plain continue button (or, for a
        /// gazete node, accept a tap anywhere).</summary>
        public bool CanAdvance => Current != null &&
            (Current.kindEnum == NodeKind.Line || Current.kindEnum == NodeKind.End ||
             Current.kindEnum == NodeKind.Gazete);

        /// <summary>The emotion ids the active brew node targets; empty outside a brew node.</summary>
        public string[] CurrentTargetEmotions => Current?.targetEmotions ?? Array.Empty<string>();

        public void Advance()
        {
            if (Current == null ||
                (Current.kindEnum != NodeKind.Line && Current.kindEnum != NodeKind.Gazete &&
                 Current.kindEnum != NodeKind.Sound))
                throw new InvalidOperationException(
                    $"Advance() is only valid on a line, gazete or sound node, current is '{Current?.id}' ({Current?.kindEnum}).");

            GoTo(Current.nextId, "nextId");
        }

        public void Choose(int visibleIndex)
        {
            if (Current == null || Current.kindEnum != NodeKind.Choice)
                throw new InvalidOperationException(
                    $"Choose() is only valid on a choice node, current is '{Current?.id}' ({Current?.kindEnum}).");
            if (visibleIndex < 0 || visibleIndex >= _visible.Count)
                throw new ArgumentOutOfRangeException(nameof(visibleIndex),
                    $"node '{Current.id}' shows {_visible.Count} choice(s).");

            var choice = _visible[visibleIndex];
            _flags.SetAll(choice.setFlags);
            GoTo(choice.nextId, "choice nextId");
        }

        /// <summary>Hands the brewed potion over and resolves the verdict routing in one step.</summary>
        public void SubmitPotion(BrewResult result)
        {
            if (!AwaitingBrew)
                throw new InvalidOperationException(
                    $"SubmitPotion() is only valid on a brew node, current is '{Current?.id}' ({Current?.kindEnum}).");

            var verdict = _doc.Node(Current.nextId);
            if (verdict == null)
                throw new StoryFormatException(_doc.chapterId, Current.id,
                    $"brew nextId '{Current.nextId}' not found");
            if (verdict.kindEnum != NodeKind.Verdict)
                throw new StoryFormatException(_doc.chapterId, verdict.id,
                    $"brew must point at a verdict node, found {verdict.kindEnum}");

            var route = PickRoute(verdict, result);
            if (route == null)
                throw new StoryFormatException(_doc.chapterId, verdict.id,
                    $"no route matched {result} and no catch-all route exists");

            var target = _doc.Node(route.nextId);
            if (target == null)
                throw new StoryFormatException(_doc.chapterId, verdict.id,
                    $"route nextId '{route.nextId}' not found");

            if (result.Missed) _flags.Set("brew_missed");
            if (result.Flaw == BrewFlaw.Overheated) _flags.Set("brew_overheated");
            if (result.Flaw == BrewFlaw.Crystallized) _flags.Set("brew_crystallized");
            if (!result.Missed) _flags.Set("brew_" + result.EmotionId);

            _flags.SetAll(verdict.setFlags);
            Enter(target);
        }

        /// <summary>First route whose emotion matches (or is the catch-all '*').</summary>
        private static VerdictRoute PickRoute(StoryNode verdict, BrewResult result)
        {
            for (int i = 0; i < verdict.routes.Length; i++)
            {
                var route = verdict.routes[i];
                if (route.emotionId == "*" ||
                    string.Equals(route.emotionId, result.EmotionId, StringComparison.Ordinal))
                    return route;
            }
            return null;
        }

        private void GoTo(string nodeId, string field)
        {
            var next = _doc.Node(nodeId);
            if (next == null)
                throw new StoryFormatException(_doc.chapterId, Current.id, $"{field} '{nodeId}' not found");
            Enter(next);
        }

        /// <summary>
        /// Applies setFlags before the node is observed (so an end node's flags land before
        /// Finished is read) and refills the reused visible-choice list.
        /// </summary>
        private void Enter(StoryNode node)
        {
            Current = node;
            _flags.SetAll(node.setFlags);

            _visible.Clear();
            if (node.kindEnum == NodeKind.Choice)
            {
                for (int i = 0; i < node.choices.Length; i++)
                {
                    var choice = node.choices[i];
                    if (_flags.Passes(choice.requireFlags, choice.forbidFlags)) _visible.Add(choice);
                }

                // A choice node written purely as a flag gate (e.g. picking which of two
                // day-openings applies) resolves on its own once exactly one option is
                // visible AND that option carries no visible text — a technical gate
                // connection is authored with only #if:/#ifnot: tags, which strip to an
                // empty choice text (see ArcweaveImporter.ExtractChoiceConditions). A real,
                // intentionally single-choice content node (its one option has real text
                // the player should read and tap, e.g. main_board's "hayir_53757d14") is
                // untouched by this check and still renders normally.
                if (_visible.Count == 1 && string.IsNullOrWhiteSpace(_visible[0].text))
                {
                    var only = _visible[0];
                    _visible.Clear();
                    _flags.SetAll(only.setFlags);
                    GoTo(only.nextId, "choice nextId");
                }
            }
        }
    }
}
