# Handoff — Catch-all emotion knob, Gazete day-openers, 3-day story import

**Branch:** `feat/mortar-crush-feel` (uncommitted work from this session added on top).
**Date:** 2026-12-12 (later session, same day as the handoff below).
**Spec/plan:** `docs/superpowers/specs/2026-12-12-catchall-emotion-knob-design.md`,
`docs/superpowers/plans/2026-12-12-catchall-emotion-knob-plan.md`.

---

## What changed this session

### 1. Catch-all ("remaining choices") emotion knob
`EmotionNode.catchAll` (bool) — an alternative to `recipe` for a knob that represents
"none of the real targets" rather than one specific wrong herb combo. `EmotionLayout.
Randomize` now runs two passes: recipe-driven nodes as before, then `catchAll` nodes
placed in the **largest open angular gap** left by the already-placed circles (search
across the gap + distance, same best-clearance-fallback pattern as the recipe pass —
never a single untried midpoint sample). `uyumsuz` converted from a fixed
`recipe: [gece_golgesi, aglayan_sogut]` knob to `catchAll: true`.

**Load-bearing fix found mid-session:** `EmotionLayout.Randomize` used to run **once**,
over every emotion in `_brewing.json` at once, in `BrewController.Awake()`. That was
fine with 4 emotions (one chapter). With 3 chapters' worth of emotions (11 total) it
overlapped on ~25% of seeds. Fixed by scoping `Randomize` to the **current chapter's
own `targetEmotions`** (new `onlyIds` parameter), called from `BrewView.Setup()` per
brewing session instead of once at game start. **Never reintroduce a single
game-wide Randomize call** — every chapter's circles must only ever compete for space
with that same chapter's own circles. Case J (smoke test) now tests exactly this way:
per brew node, not all emotions at once.

### 2. Gazete (newspaper) full-screen node
New `NodeKind.Gazete` + `StoryNode.gazete` (sprite id). `#gazete:<ad>` tag (same
pattern as `#sprite:`/`#anim:`) — must be the element's only tag-kind, exactly 1
output. `DialogueView` shows a full-screen `Image` (sprite looked up by name from
`Resources/Newspapers/*.png`, same lookup pattern as `CharacterStage`'s
`Resources/Characters`) + a small "Geçmek için tıklayın →" hint + an invisible
full-screen tap-catcher button wired to the same `OnAdvance` event as the normal
Continue button. **No TextMeshPro** — project doesn't use TMP anywhere, reused the
existing legacy-`Text`/`UiFactory` convention instead. **`Resources/Newspapers/` is
currently empty** — every `#gazete:<ad>` fails `Validate Story` with "unknown gazete
sprite" until the designer delivers the PNGs. `DialogueView.ShowGazete` disables the
`Image` component when the sprite is missing (`enabled = false`) instead of showing a
blank white uGUI quad — expected/intentional until the art lands, not a bug.

### 3. Day-to-day branching without a visible "choice"
`DialogueRuntime.Enter`: a `choice` node whose flags resolve to **exactly one visible
option, and that option's text is empty/whitespace**, auto-resolves (`GoTo`) without
ever rendering a button. This is specifically for **technical flag-gate** elements —
e.g. "which of two newspapers opens today" based on yesterday's brew result — authored
in Arcweave as a plain 2-output element whose connection labels are *only*
`#if:<flag>`/`#ifnot:<flag>` (no other text). **A real single-choice content node
(non-empty choice text) is untouched** and still renders normally — this was a real
regression caught mid-session (`main_board.json`'s `hayir_53757d14`/
`ama_neden_dc7f8033`) and the text-emptiness check is what fixes it. Don't widen the
auto-resolve condition to "exactly one visible choice" alone again.

### 4. Two new chapters imported: `customer_03_aristokrat`, `customer_04_dedektif`
Alongside `customer_02_burokrat` (unchanged content, now additionally carries
`uyumsuz` in its brew node's `targetEmotions`). Raw Arcweave export needed **heavy
hand-patching** before it would import — see
`Assets/_Project/Story/ArcweaveExports/README.md` for the full list (customId
placeholders, missing `#order:`, brew branches tagged with Arcweave component-mention
labels or left untagged instead of `#iksir:<id>`, a day-3 branch wired with Arcweave's
**native** Branch/Condition feature instead of our tags, four endings only reachable
through Arcweave **Jumper** shortcuts across board boundaries — which our per-chapter
`nextId` model can't follow, so those became proper `#end:` leaves in their own
chapter instead). **The hand-patched export lives in the repo now**
(`Assets/_Project/Story/ArcweaveExports/2026-12-12-tagged.json`) specifically because
none of these fixes exist in the live Arcweave project — **a fresh re-export and
import will silently lose every one of them and fail the same way again.**

New `_brewing.json` emotions: real — `huzur`, `dalgin`, `apati`; catch-all —
`karisik_aristokrat`, `karisik_dedektif1a`, `karisik_dedektif1b`, `karisik_dedektif2`.
`kibir`/`cesaret` reused across chapters (same physical herb pair → same emotion id,
regardless of which chapter's dialogue it routes to).

## What is NOT yet done / needs designer input

1. **`Resources/Newspapers/*.png` don't exist.** 5 gazete ids need art:
   `gazete_intihar_son`, `gazete_olaysiz_yol`, `gazete_normal_akis`,
   `gazete_basarisiz_iksir`, plus one new one (`gazete_olaysiz_yol` reused — see
   item 3 in the ArcweaveExports README re: `emekli_mufettis_8a273ba0`).
2. **Aristokrat's outcome tiers are our call, not the designer's confirmed intent:**
   "Doğru iksir" → `good`, both "yarısı doğru" → `neutral`, "yanlış iksir" → `bad`.
   Flag for confirmation before relying on `FinalOutcome` for anything else.
3. **Burokrat's gazete mapping is intentionally counter-intuitive, verified against
   the designer's own jumper wiring, not guessed:** bad/no-confession → "Gazete
   (Olaysız yol)"; good/confession-that-exposes-corruption → "Gazete (İntihar son)".
   Don't "fix" this polarity without re-checking
   `Assets/_Project/Story/ArcweaveExports/README.md`.
4. Full interactive playtest of `customer_03_aristokrat`/`customer_04_dedektif`
   end-to-end hasn't been run by a human — only `Validate Story`/`Run Story Smoke
   Test` pass (gazete sprite warnings aside).
5. `CharacterStage._renderer` still unassigned in `Shop.unity` (pre-existing, not
   touched this session).
6. **`Shop.unity` (the actual build scene) has no `BrewView`/brewing UI at all** —
   found earlier this session, not yet fixed. Everything playable so far has been
   verified in `demo_Scene.unity`.

## Key invariants (do not break)

- `EmotionLayout.Randomize` must only ever be called scoped to one chapter's own
  `targetEmotions` (the `onlyIds` parameter) — never game-wide across every chapter's
  emotions at once (section 1 above).
- `DialogueRuntime`'s choice-auto-resolve only fires on a textless, single-visible
  option — never widen it to "any single visible choice" (section 3 above).
- A chapter's `nextId`/route/choice targets must stay inside its own `StoryDoc` —
  there is no cross-chapter `nextId` resolution; day-to-day transitions are chapter
  `requireFlags`/`forbidFlags` plus a flag-gated entry gate, not a literal jump.
- Don't re-import `Assets/_Project/Story/ArcweaveExports/2026-12-12-tagged.json`'s
  source project without re-applying its fixes (see that folder's `README.md`).

---

# Handoff — Story System (sprite/anim, iksir matching, new chapter, brew Serve gate)

**Branch:** `feat/alembic-faucet-pouring` — **merged to `main` locally** (fast-forward,
commit `601f7f1`), branch deleted. Not pushed to `origin` (no PR to open; `main` itself
is 9 commits ahead of `origin/main` as of this merge — push `main` when ready).
**Date:** 2026-12-12
**Related branch (merged in):** `feat/musteri-tepkileri` — 7-task plan, each task reviewed,
final whole-branch integration review done; its commits are in `main` via the merge
above. Worktree at `.worktrees/feat-musteri-tepkileri` still has uncommitted
scaffold/script leftovers (not code) and was intentionally left in place — see
"What is NOT yet done".

---

## What changed this session

### 1. `feat/musteri-tepkileri` → merged into `feat/alembic-faucet-pouring` (commit `d0ecaa3`)
Brought in, from a separately-developed 7-task branch:
- `StoryDoc`/`StoryNode`: added `sprite`/`anim` string fields, **dropped `minCloseness`**
  from `VerdictRoute` (routing is now **absolute match**, not closeness-weighted).
- `ArcweaveImporter`: parses `#sprite:<ad>`, `#anim:<ad>`, `#iksir:<id>` tags from
  Arcweave titles/connection labels.
- `StoryValidator`: validates sprite/anim ids against the actual sprite atlas and a
  fixed anim whitelist (`titre`/`zipla`/`geri_cekil`/`solup_git`) — **at validate time,
  not import time**; a typo'd sprite/anim name does NOT block the import write, only
  `Tools/BGJ26/Validate Story` catches it afterward (`Logs/story-validation.txt`).
- `DialogueRuntime.PickRoute`: first-match-wins against `BrewResult.EmotionId`
  (ordinal string compare), `emotionId: "*"` is the catch-all route.
- `DialogueRuntime.CanAdvance`: now also true for `NodeKind.End` — **`end` nodes stay on
  screen until the player taps Devam/Continue**, they no longer auto-advance past
  unseen (this was the "last line not read" bug fixed this session; see below).
- `CharacterStage` (new, `Scripts/UI/CharacterStage.cs`): optional sprite/anim player
  wired into `ShopLoop` via `_stage?.Apply(_runtime.Current)` at the three render
  points. Reset-before-apply ordering is load-bearing (hard-reset position/color before
  swapping sprite/anim, so a half-played animation never bleeds into the next node).
  `_renderer` is currently **unassigned** in `Shop.unity` — no sprite atlas exists yet;
  it's a safe no-op until one is wired in.
- `DESIGNER_GUIDE.md` / `SCHEMA.md`: updated to describe all of the above accurately
  (stale "henüz işlenmedi" / minCloseness mentions removed).
- Merge conflict: only `DESIGNER_GUIDE.md` (add/add — `feat/alembic-faucet-pouring` had
  independently carried an earlier, pre-polish copy of the same file). Resolved by
  taking `musteri-tepkileri`'s final version.

### 2. Root bug this session: end-of-chapter text not shown
**Symptom:** the final line of a chapter (`#end:` node) disappeared/ended before the
player could read it.
**Root cause:** the live checkout had never received the `feat/musteri-tepkileri` fix —
`ShopLoop.AfterDialogueStep()` was calling `SetPhase(ShopPhase.ChapterEnd)` in the same
step as rendering the end node, immediately hiding the dialogue view. Fixed by the
merge above (`CanAdvance` now includes `End`, `OnContinueFromEnd` gates the actual
phase transition behind one more player tap).

### 3. New customer chapter: `customer_02_burokrat.json`
Imported from a fresh Arcweave export (`Downloads/untitled-project-2026-12-11-*`).
**Had to be patched before import** (raw export had three real problems — same traps
apply to future Arcweave exports from this designer, worth checking every time):
1. `customId` was `"main_board"` — collided with the demo/fixture chapter, silently
   overwrote it on first import. **Always check the export's board `customId` isn't
   already in use before importing.**
2. Entry element had no `#order:` tag → defaulted to `0`.
3. The "success" branches (3 of 4 herb-combo choices) converged into a dead Arcweave
   **jumper** node pointing at `elementId: null` — not a real ending, importer silently
   falls back to the raw uuid as `nextId`, which `StoryValidator` would catch as
   "nextId not found". Fixed by converting the convergence element into a real
   `kind: end` node (`#end:good` tag) and deleting the dangling jumper connection.

Patched export saved at `Downloads/customer_02_burokrat_patched.json` for reference —
not committed to the repo (it's a local Downloads file, not a repo artifact).

**Update (commit `ae081d7`, hand-edited, NOT re-imported from Arcweave):** the
"Bana öyle bir karışım yap ki..." element was converted from a plain 4-way text
choice into a real `kind: brew` → `kind: verdict` pair — `targetEmotions:
["kibir","korku","cesaret"]`, routes `kibir → burokrat_773bfc88`, `korku →
burokrat_5ab3ae9f`, `cesaret → burokrat_0de3e2c2`, catch-all `"*" →
burokrat_2aabd29a` (the old "İki alakasız şey" wrong-combo line, now genuinely
used as the miss-reaction target instead of being dead/redundant). This chapter
now exercises the real brewing minigame.

**⚠️ This edit was made directly in the committed `.json`, not in the source
Arcweave board.** The Arcweave project still has the original request element as
plain text with 4 labelled connections — no `#iksir`/`#brew` title tag, no
`#iksir:<id>` connection labels. **The next `Tools/BGJ26/Import Arcweave
Export…` run against a board with `customId: customer_02_burokrat` will
silently overwrite this file back to the plain-choice version**, discarding the
brew/verdict structure. To make this durable, the designer needs to add the
same tags in Arcweave itself (title: `#iksir` or `#brew` on the request
element; connection labels: `#iksir:kibir`, `#iksir:korku`, `#iksir:cesaret`
on three of the four, delete or ignore the fourth — the catch-all is automatic)
before the next re-export/import. Which physical herb combination (Kızıl Kök /
İnci Çiçeği / Fısıltı Otu / Siyah Gala) actually produces each of these three
emotions is **not** defined anywhere yet — that's pure brewing-math/physical
play, independent of this verdict wiring.

**Update: this is now resolved — see the newer handoff section above.** The
designer did add real tags in Arcweave, and the hand-authored structure here was
superseded by a fresh, correctly-tagged import this session.

### 4. Demo/fixture chapter isolated from gameplay
`main_board.json` (the original canonical demo chapter, hardcoded against by
`StorySmokeTest.cs`) was **moved from `Resources/Story/` to
`Assets/_Project/Story/TestFixtures/`** so `StoryDatabase.LoadChapters()` (which only
scans `Resources/Story/`) no longer treats it as a playable chapter.
`StorySmokeTest.StoryFilePath` was repointed at the new location — the smoke test still
reads it directly via `File.ReadAllText`, unaffected by the move.
`customer_02_burokrat`'s `order` was set to `0` (only playable chapter right now).

**If you ever need `main_board`'s brew node for ad-hoc testing again:** copy
`TestFixtures/main_board.json` into `Resources/Story/` under a **non-underscore**
filename (files starting with `_` are skipped by `StoryLoader` — reserved for
`_brewing.json`/`_defaults.json`-style settings files), give it a distinct
`chapterId`, pick any `order`, test, then delete it. Don't leave it committed — it's a
debug aid, not real content. (This is exactly what was done this session:
`tmp_brew_test.json`, deleted after use.)

### 5. `BrewView.cs`: Serve button now gated on overlap (commit `5143217`)
Previously the Serve button was always clickable, even with zero emotion-circle
overlap (silently "serving" a miss). Now `_serveButton.interactable` is recomputed on
every `BrewController.Changed` event via a **read-only** `Sim.Resolve(...)` call
(confirmed side-effect-free — doesn't consume/reset the simulation) — button is only
pressable while the cursor genuinely overlaps a target circle. **Verified interactively
in-session**: inactive at rest, becomes active exactly when teleported onto a target
via the F1 debug panel's "→ Işınla" button. A single herb dropped repeatedly along one
axis **cannot** reach the diagonal `power_elixir`/`wisdom_elixir` demo targets — that's
expected geometry (axis-only herb vectors vs. diagonal target position), not a gate bug;
combining two complementary-direction herbs (or the F1 teleport shortcut) is required to
reach them.

### 6. Real herb names (commits `3728fd0`, `2d0e521`)
`_brewing.json`'s 4 herbs now have real display names/colors from the designer's
reference sheet: **Kızıl Kök** (red, `ejderha_nefesi`), **İnci Çiçeği** (cyan,
`aglayan_sogut`), **Fısıltı Otu** (orange, `altin_defne`), **Siyah Gala** (purple,
`gece_golgesi`). Internal `id`s deliberately left unchanged (hardcoded as string
literals throughout `StorySmokeTest.cs`) — this was originally a
`displayName`/`colorHex`-only rename. **`dirX`/`dirY` were later changed this
session** (see section 7) — no longer "unchanged", see below.
`WorldHerbJar`/`BenchStation`/`BrewView`'s F1 debug panel all read from config
already, so no further component wiring was needed — except `WorldHerbJar`'s
GameObject naming (`"WorldHerbJar_" + herbId` → now `+ displayName`), which was
still using the old internal id and confusing the Hierarchy view. Full
positive/negative effect descriptions for each herb are documented in
`DESIGNER_GUIDE.md` §4a.

### 7. Randomized recipe layout for `kibir`/`korku`/`cesaret`/`uyumsuz` (commits
   after `7d5f5ac`, this session)
Resolves item 1 of "What is NOT yet done" (below) and a follow-up knob-overflow bug:

- `EmotionNode` gained an optional `recipe: ["herbId", "herbId"]`. `kibir`→
  Kızıl Kök+İnci Çiçeği, `korku`→Kızıl Kök+Siyah Gala, `cesaret`→Kızıl
  Kök+Fısıltı Otu (matches the original burokrat dialogue text exactly), new
  `uyumsuz`→Siyah Gala+İnci Çiçeği (wrong-combo result, routed to the existing
  miss line in `customer_02_burokrat.json`).
  **Update: `uyumsuz` no longer has a `recipe` — see the newer handoff section
  above (`catchAll: true` instead).**
- İnci Çiçeği's and Siyah Gala's `dirX`/`dirY` moved off the cardinal axes
  (−70°/170°) — all three success recipes share Kızıl Kök, so keeping the other
  two on the opposite cardinal axes made two of the three unreachable/
  overlapping. Smoke test Case H's `gece_golgesi` reference (bench FIFO only,
  no position assertion) is unaffected; Cases A/B use `power_elixir`/
  `wisdom_elixir`, which have no `recipe` and keep fixed positions.
- New `EmotionLayout.Randomize(config, rng)`, called once from
  `BrewController.Awake`: for each recipe, blends the two herb vectors at a
  random weight ratio (`recipeMaxRatio`), samples a random distance, and
  rejects candidates touching a herb's direction ray or another already-placed
  recipe circle (200 attempts; falls back to the least-overlapping candidate
  seen, not a static anchor). Result: the ratio that lands on each emotion
  differs every session — no fixed knob positions to memorize.
  **Update: `Randomize` is no longer called once from `BrewController.Awake` —
  see the newer handoff section above (per-chapter scoping fix).**
- **Bug fixed in the same session, found via user report (knobs rendering
  outside the radar sprite):** the distance sampler only ever clamped to
  `recipeMaxDist` (1.14), which did **not** reserve margin for the circle's
  own radius (0.16) against `mapRadius` (1.2, the radar sprite's edge) — a
  circle sampled near `recipeMaxDist` could render up to ~0.1 map units past
  the sprite boundary. Root-caused via a standalone Python reproduction of the
  placement algorithm (494/2000 sampled placements overflowed before the fix,
  0/2000 after); fixed by clamping the sample's max distance to
  `min(recipeMaxDist, mapRadius − node.radius)` in `EmotionLayout.Randomize`.
  Smoke test Case J now asserts `dist + radius <= mapRadius` for every
  recipe-driven emotion across 200 seeds — this is the regression test for
  that bug; don't drop it if the layout algorithm changes.
- `_brewing.json`'s `kibir`/`korku`/`cesaret`/`uyumsuz` radii trimmed to 0.16
  (was 0.20–0.22) so 200 attempts reliably find a non-overlapping spot — all
  three success recipes sharing Kızıl Kök gives them inherently overlapping
  angular cones, verified empirically (see commit message / Case J).

---

## What is NOT yet done
1. **~~Emotion mapping decision~~ — fully resolved (commits `ae081d7`, then this
   session).** The three success branches map to `kibir`/`korku`/`cesaret` via a
   real `verdict` node (section 3 above). **Which physical herb combination
   produces each emotion is now defined** and matches the original dialogue
   text exactly: Kızıl Kök+Fısıltı Otu → cesaret, Kızıl Kök+İnci
   Çiçeği → kibir, Kızıl Kök+Siyah Gala → korku, Siyah Gala+İnci Çiçeği →
   uyumsuz (bkz. `BREWING_DESIGN.md` §2B2). Tutturulacak tam konum her oynanışta
   rastgele değişir — oyuncu doğru çifti bulmalı, ama sabit bir noktaya
   ezberle gidemez.
2. ~~"İki alakasız şey" redundant~~ — no longer true: it's now the catch-all
   (`"*"`) route's target, actively used as the miss-reaction line.
3. `CharacterStage._renderer` is unassigned in `Shop.unity` — no sprite atlas/character
   art exists yet. Sprite/anim tags are fully wired end-to-end in code but invisible
   until art is added.
4. Full interactive playtest of `customer_02_burokrat` end-to-end (dialogue → any real
   brewing phase, once added) hasn't been run by a human — only the smoke test
   (`main_board` fixture) and the Serve-gate spot-check above are confirmed.
5. ~~PR for `feat/alembic-faucet-pouring` → `main`~~ — resolved: merged locally
   (fast-forward, commit `601f7f1`), branch deleted. `main` is not pushed to
   `origin` yet — do that when ready, no PR needed since it was a fast-forward.
6. Full interactive confirmation that the randomized emotion knobs render inside
   the radar sprite in `Shop.unity`/`demo_Scene` hasn't been eye-balled by a
   human — only proven mathematically (Case J's `dist + radius <= mapRadius`
   assertion, 200 seeds) and via console-clean play-mode checks that don't
   reach the `Brewing` phase without manual dialogue clicks.

## Key invariants (do not break)
- `Resources/Story/*.json` files starting with `_` are never treated as chapters.
- `customId` in every new Arcweave export must be checked against existing chapter
  files before import — no uniqueness check exists in the importer.
- `end` nodes must stay rendered until the player confirms (`CanAdvance` covers `End`) —
  don't reintroduce a synchronous `SetPhase` on the same step as the final render.
- `CharacterStage.Apply` must always hard-reset before applying sprite/anim (`Hide()`
  shares the same reset) — never skip this ordering.
- Brewing's `Resolve()` must stay side-effect-free (UI gating depends on being able to
  call it every frame/event without consuming simulation state).
- A recipe-driven `EmotionNode`'s sampled distance must never exceed
  `mapRadius − node.radius` — the circle's edge, not just its centre, has to
  stay inside the radar sprite. Don't clamp only to `recipeMaxDist`; that was
  exactly the overflow bug fixed this session (section 7).
- Every `EmotionLayout` retry budget/radius change must be re-checked against
  smoke test Case J (200 seeds) before assuming it still avoids overlap — the
  three success recipes share Kızıl Kök, so their angular cones are close by
  construction and failures only show up probabilistically.
