using System;
using System.Collections;
using System.Collections.Generic;
using BGJ26.Audio;
using BGJ26.Potion;
using BGJ26.Story;
using BGJ26.UI;
using UnityEngine;

namespace BGJ26.Game
{
    public enum ShopPhase { Boot, ChapterStart, Dialogue, Brewing, ChapterEnd, Done }

    /// <summary>
    /// Top-level game FSM. Owns StoryFlags and coordinates BrewController, DialogueView,
    /// BrewView, and DialogueRuntime through a strict transition table.
    /// </summary>
    public sealed class ShopLoop : MonoBehaviour
    {
        private BrewController _brew;
        private DialogueView _dialogueView;
        private BrewView _brewView;
        private CharacterStage _stage;
        private readonly StoryFlags _flags = new StoryFlags();
        private DialogueRuntime _runtime;
        private List<StoryDoc> _chapters;
        private readonly HashSet<string> _playedChapters = new HashSet<string>(StringComparer.Ordinal);
        private string[] _flagsAtChapterStart = Array.Empty<string>();
        private Coroutine _soundCue;

        public ShopPhase Phase { get; private set; }

        private void Awake()
        {
            _brew = GetComponent<BrewController>();
            _dialogueView = GetComponent<DialogueView>();
            // BrewView lives on its own panel GameObject (built by hand in the editor),
            // not on ShopLoop, so it can be laid out and tuned without code.
            _brewView = FindFirstObjectByType<BrewView>(FindObjectsInactive.Include);
            if (_brewView == null)
                Debug.LogError("[ShopLoop] No BrewView found in the scene — brewing phase will be skipped.");
            _stage = FindFirstObjectByType<CharacterStage>(FindObjectsInactive.Include);

            _chapters = StoryDatabase.LoadChapters();
            _chapters.Sort(StoryDatabase.CompareChapters);

            _brew.Brewed += OnBrewed;

            _dialogueView.OnAdvance += OnAdvance;
            _dialogueView.OnChoose  += OnChoose;
        }

        private void Start()
        {
            SetPhase(ShopPhase.ChapterStart);
        }

        private void OnDisable() => CancelSoundCue();

        private void CancelSoundCue()
        {
            if (_soundCue == null) return;
            StopCoroutine(_soundCue);
            _soundCue = null;
            ShopAudio.StopStoryCue();
        }

        private void SetPhase(ShopPhase next)
        {
            bool valid = (Phase, next) switch
            {
                (ShopPhase.Boot,        ShopPhase.ChapterStart) => true,
                (ShopPhase.ChapterStart,ShopPhase.Dialogue)     => true,
                (ShopPhase.Dialogue,    ShopPhase.Brewing)      => true,
                (ShopPhase.Dialogue,    ShopPhase.ChapterEnd)   => true,
                (ShopPhase.Brewing,     ShopPhase.Dialogue)     => true,
                (ShopPhase.Brewing,     ShopPhase.ChapterEnd)   => true,
                (ShopPhase.ChapterEnd,  ShopPhase.ChapterStart) => true,
                (ShopPhase.ChapterEnd,  ShopPhase.Done)         => true,
                (ShopPhase.Dialogue,    ShopPhase.Dialogue)     => true,
                _ => false
            };

            if (!valid)
            {
                Debug.LogError($"[ShopLoop] Invalid phase transition {Phase} → {next}");
                return;
            }

            Phase = next;
            OnEnterPhase(next);
        }

        private void OnEnterPhase(ShopPhase phase)
        {
            switch (phase)
            {
                case ShopPhase.ChapterStart:
                    EnterChapterStart();
                    break;

                case ShopPhase.Dialogue:
                    _brewView?.Hide();
                    ShopAudio.SetBrewingMusic(false);
                    AfterDialogueStep();
                    break;

                case ShopPhase.Brewing:
                    ShopAudio.SetBrewingMusic(true);
                    _dialogueView.Hide();
                    _brewView?.Setup(_brew, _runtime);
                    _brewView?.Show();
                    break;

                case ShopPhase.ChapterEnd:
                    EnterChapterEnd();
                    break;

                case ShopPhase.Done:
                    _stage?.Hide();
                    _dialogueView.Hide();
                    _brewView?.Hide();
                    Debug.Log("[ShopLoop] All chapters played. Done.");
                    break;
            }
        }

        private void EnterChapterStart()
        {
            StoryDoc next = PickNextChapter();
            if (next == null)
            {
                SetPhase(ShopPhase.Done);
                return;
            }

            _playedChapters.Add(next.chapterId);

            var snapshot = new string[_flags.All.Count];
            int fi = 0;
            foreach (string flag in _flags.All) snapshot[fi++] = flag;
            _flagsAtChapterStart = snapshot;

            _runtime = new DialogueRuntime(next, _flags);
            _stage?.ShowChapter(next.chapterId);
            SetPhase(ShopPhase.Dialogue);
        }

        /// <summary>Restarts the chapter in progress from its entry node, undoing the flags it set.</summary>
        public void RestartCurrentChapter()
        {
            if (_runtime == null) return;
            CancelSoundCue();

            _flags.Clear();
            _flags.SetAll(_flagsAtChapterStart);
            _runtime = new DialogueRuntime(_runtime.Doc, _flags);
            _stage?.ShowChapter(_runtime.Doc.chapterId);

            Debug.Log($"[ShopLoop] Restarting chapter {_runtime.Doc.chapterId}");
            SetPhase(ShopPhase.Dialogue);
        }

        private void EnterChapterEnd()
        {
            Debug.Log($"[ShopLoop] Chapter ended. Outcome: {_runtime?.FinalOutcome}");

            if (PickNextChapter() != null)
                SetPhase(ShopPhase.ChapterStart);
            else
                SetPhase(ShopPhase.Done);
        }

        private StoryDoc PickNextChapter()
        {
            StoryDoc best = null;
            for (int i = 0; i < _chapters.Count; i++)
            {
                var doc = _chapters[i];
                if (_playedChapters.Contains(doc.chapterId)) continue;
                if (!_flags.Passes(doc.requireFlags, doc.forbidFlags)) continue;

                if (best == null) { best = doc; continue; }

                int cmp = best.order.CompareTo(doc.order);
                if (cmp > 0 || (cmp == 0 &&
                    string.CompareOrdinal(doc.chapterId, best.chapterId) < 0))
                    best = doc;
            }
            return best;
        }

        private void OnAdvance()
        {
            if (Phase != ShopPhase.Dialogue || !_runtime.CanAdvance) return;
            if (_runtime.Finished) { OnContinueFromEnd(); return; }
            _runtime.Advance();
            AfterDialogueStep();
        }

        private void OnContinueFromEnd()
        {
            SetPhase(ShopPhase.ChapterEnd);
        }

        private void OnChoose(int visibleIndex)
        {
            if (Phase != ShopPhase.Dialogue || _runtime.Current?.kindEnum != NodeKind.Choice) return;
            _runtime.Choose(visibleIndex);
            AfterDialogueStep();
        }

        private void AfterDialogueStep()
        {
            if (_runtime.AwaitingBrew)
            {
                SetPhase(ShopPhase.Brewing);
            }
            else if (_runtime.Current?.kindEnum == NodeKind.Sound)
            {
                _dialogueView.Hide();
                _soundCue = StartCoroutine(PlaySoundCue(_runtime.Current.sound));
            }
            else
            {
                _dialogueView.Show();
                _dialogueView.Render(_runtime);
                _stage?.Apply(_runtime.Current);
            }
        }

        private IEnumerator PlaySoundCue(string clip)
        {
            ShopAudio.PlayStoryCue(clip);
            do { yield return null; }
            while (ShopAudio.StoryCuePlaying || Time.timeScale == 0f);

            _soundCue = null;
            _runtime.Advance();
            AfterDialogueStep();
        }

        private void OnBrewed(BrewResult result)
        {
            _runtime.SubmitPotion(result);
            SetPhase(ShopPhase.Dialogue);
        }
    }
}
