# Catch-all "Remaining Choices" Emotion Knob Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Give every brewing session an (N+1)th aimable "remaining choices"
emotion knob that scales automatically to N target emotions, without
implying it's reachable through one specific herb-pair ratio.

**Architecture:** `EmotionNode` gains a `catchAll` bool (mutually exclusive
with `recipe` in practice, not enforced). `EmotionLayout.Randomize` keeps its
existing recipe-driven placement pass unchanged, then runs a second pass for
`catchAll`-flagged nodes: find the largest open angular gap between all
already-placed circles, then search (not single-sample) for a clear spot
inside that gap using the same attempt-budget/best-clearance-fallback pattern
the recipe pass already uses. No changes to `BrewSimulation.Resolve`,
`BrewView`, `ArcweaveImporter`, or Serve gating — a catch-all knob is just
another entry in `targetEmotions`, already handled generically everywhere
else.

**Tech Stack:** Unity 6000.0.71f1, `JsonUtility` (public-field-only
`[Serializable]` classes, no dictionaries/polymorphism), editor-only smoke
test harness (`Tools/BGJ26/Run Story Smoke Test`, `-executeMethod
BGJ26.Editor.StorySmokeTest.RunFromCli`) — no Unity Test Framework.

**Spec:** `docs/superpowers/specs/2026-12-12-catchall-emotion-knob-design.md`

## Global Constraints

- `catchAll` nodes never carry `recipe`; placement must not sample a herb
  direction for them.
- Reuse `tuning.recipeMinDist`/`recipeMaxDist`/`baseRadius` for catch-all
  placement — no new tuning fields.
- Fallback-to-least-overlapping-candidate behavior (existing recipe pass)
  must be preserved identically for catch-all nodes: never leave a node
  unplaced after `MaxAttemptsPerNode` attempts.
- `BrewSimulation.Resolve`, `BrewView`, `ArcweaveImporter`: zero changes.
- The area outside all N+1 circles stays unservable (Serve already requires
  to fix.
- Case J's inter-circle overlap check must tolerate the same rare
  best-clearance fallback the production code already accepts (observed:
  `cesaret` hits it in ~0.5% of 2000 simulated seeds, worst overlap
  -0.029) — a hard `d <= r1+r2 → FAIL` would make the gate flaky once a
  4th circle (`uyumsuz`) tightens packing. Case J asserts overlap only
  past a bounded tolerance (`OverlapTolerance = 0.05`, comfortably above
  the observed worst case); anything inside that tolerance is logged as a
  transcript warning, not a failure.

## Review Focus

- **Largest-gap bisector lands on a herb ray** (e.g. three recipes sharing
  `ejderha_nefesi` cluster their angles, leaving the biggest gap centered on
  `altin_defne`'s or `gece_golgesi`'s own ray at 0°/180°): candidate search
  must still reject via `ClearOfHerbRays` and try other angles/distances in
  the gap, not just the bisector point.
- **Zero recipe nodes placed yet** (a brew node whose `targetEmotions` is
  only the catch-all id, or `catchAll` processed before any recipe node
  exists in a chapter with no real recipes): gap-finding must not divide by
  a zero circle count or throw; whole circle (0°–360°) is the gap.
- **Two placed circles already fill (close to) the whole circle** (no open
  gap large enough for the catch-all's own diameter): must fall back to the
  least-overlapping candidate exactly like the recipe pass does today, not
  throw or leave `(x:0,y:0)`.
- **`uyumsuz` missing from a brew node's `targetEmotions`** after the JSON
  edit (regression of the actual reported bug): must be caught by extending
  the existing smoke test, not just visually.
- **`catchAll:true` and `recipe` both set on the same node** (designer
  mistake): out of scope for enforcement this round per the design doc, but
  must not crash — recipe pass runs first and will still process it as a
  recipe node; catch-all pass must not re-process a node already placed by
  the recipe pass (guard by `HasRecipe` the same way the recipe pass already
  guards on it).
- **Inter-circle overlap exceeding the fallback tolerance** (a real
  placement-algorithm regression, as opposed to the already-accepted rare
  fallback nudge): Case J must still fail on this, so the bounded-warning
  change in Step 2 doesn't silently hide a broken algorithm.

---

## Task 1: `EmotionNode.catchAll` field + non-recipe gap placement in `EmotionLayout`

**Files:**
- Modify: `Assets/_Project/Scripts/Potion/BrewData.cs:8-27` (`EmotionNode`)
- Modify: `Assets/_Project/Scripts/Potion/EmotionLayout.cs` (whole file —
  restructure `Randomize` into two passes, add gap-finding helper)
- Modify: `Assets/_Project/Scripts/Editor/StorySmokeTest.cs:559-606` (Case J)
- Modify: `Assets/_Project/Story/Resources/Story/_brewing.json` (`uyumsuz`
  entry)
- Modify: `Assets/_Project/Story/Resources/Story/customer_02_burokrat.json`
  (brew node `targetEmotions`)

**Interfaces:**
- Consumes: existing `EmotionLayout.MinClearance(Vector2, float,
  List<(Vector2 centre, float radius)>)`, `EmotionLayout.ClearOfHerbRays
  (Vector2 candidate, float radius, BrewConfig config, float baseRadius)` —
  both private static, reused as-is (no signature change).
- Produces: `EmotionNode.catchAll` (public bool, default false) — read by
  `EmotionLayout.Randomize` only in this task; no other consumer yet.

- [ ] **Step 1: Add the `catchAll` field**

In `Assets/_Project/Scripts/Potion/BrewData.cs`, add to `EmotionNode`
(after `recipe`):
```csharp
/// <summary>
/// True for the one "remaining choices" knob per brewing session: placed in
/// whatever angular gap the recipe-driven circles leave open, not tied to
/// any herb pair. Never combine with <see cref="recipe"/> in content.
/// </summary>
public bool catchAll;
```

- [ ] **Step 2: Write the failing smoke-test assertion for catch-all placement invariants**

Extend Case J in `Assets/_Project/Scripts/Editor/StorySmokeTest.cs`. Change
the node-selection guard on line 562 from `if (!node.HasRecipe) continue;`
to `if (!node.HasRecipe && !node.catchAll) continue;` so `catchAll` nodes go
through the same dist/edge/herb-ray checks already in the loop (skip only
the `recipeMinDist`/`recipeMaxDist` distance-range check at lines 564-570
for `catchAll` nodes, since that check is about recipe-pair geometry — keep
the `dist + radius <= mapRadius` edge check and the herb-ray check as hard
failures for every node, `catchAll` included).

Change the inter-circle overlap check (lines 593-602) from a hard failure
to a bounded one: introduce `const float OverlapTolerance = 0.05f;` at the
top of the Case J block; when `d <= node.radius + other.radius`, compute
`overlap = (node.radius + other.radius) - d`; if `overlap > OverlapTolerance`
keep today's `okJ = false` + `badDetail` behavior (this is Review Focus
item 6 — catches a real algorithm regression); if `overlap <=
OverlapTolerance`, don't fail — append a transcript line
(`$"  warn: seed {seed}: '{node.id}' overlaps '{other.id}' by {overlap:F4} (within fallback tolerance)"`)
and continue placing.

Also add, after the existing `foreach (var node in jConfig.emotions)` loop
body assembles `placed` for one seed: assert the chapter's actual targets
resolve — load `customer_02_burokrat.json` once before the seed loop and
assert `"uyumsuz"` is present in the brew node's (`kind == "brew"`)
`targetEmotions` array; fail Case J with a clear message
(`"customer_02_burokrat brew node targetEmotions missing 'uyumsuz'"`) if
not.

- [ ] **Step 3: Run the smoke test to verify the new assertions fail**

Run: `"C:/Program Files/Unity/Hub/Editor/6000.0.71f1/Editor/Unity.exe"
-batchmode -quit -projectPath . -executeMethod
BGJ26.Editor.StorySmokeTest.RunFromCli -logFile Logs/unity-smoke.log`
(Editor must be closed first.)
Expected: `Logs/story-smoke.txt` shows Case J FAIL — either `uyumsuz`
missing from `targetEmotions` (JSON not yet edited) or `uyumsuz` still
carrying `recipe` so it's placed by the recipe pass and the new
`catchAll`-path assertions never exercise the gap logic.

- [ ] **Step 4: Implement the two-pass `EmotionLayout.Randomize`**

In `Assets/_Project/Scripts/Potion/EmotionLayout.cs`, split the single
`foreach (var node in config.emotions)` loop into two sequential loops over
the same `placed` list:

1. First loop: exactly today's body, guarded by `if (!node.HasRecipe)
   continue;` (unchanged).
2. Second loop: `foreach (var node in config.emotions) { if
   (!node.catchAll || node.HasRecipe) continue; ... }` — `node.HasRecipe`
   excluded so a node someone mistakenly flags both ways isn't re-placed
   (Review Focus item 5).

For each `catchAll` node, implement:
```csharp
private static Vector2 PlaceCatchAll(EmotionNode node, BrewConfig config,
    System.Random rng, List<(Vector2 centre, float radius)> placed)
```
Algorithm (search, not single-sample — Review Focus item 1):
- Compute `placed`'s centre angles via `Mathf.Atan2(c.centre.y,
  c.centre.x)`, sort ascending.
- If `placed.Count == 0`: gap is the full circle, `gapStart = 0`,
  `gapSpan = 2π` (Review Focus item 2).
- Else: find the largest wrap-around gap between consecutive sorted angles
  (including the wrap from the last back to the first +2π); `gapStart` =
  that gap's starting angle, `gapSpan` = its angular width.
- For `attempt` in `0..<MaxAttemptsPerNode` (same constant as the recipe
  pass): sample `angle = gapStart + rng.NextDouble() * gapSpan` and `dist =
  Mathf.Lerp(minDist, maxDist, (float)rng.NextDouble())` using the same
  `minDist`/`maxDist` clamp formula the recipe pass already computes
  (`Mathf.Min(t.recipeMaxDist, t.mapRadius - node.radius)` /
  `Mathf.Min(t.recipeMinDist, maxDist)`); build `candidate = new
  Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist`; reject via
  `ClearOfHerbRays`; track best-`MinClearance` candidate; break early on
  `clearance > 0`.
- If no fully-clear candidate found in the budget, log the same
  `Debug.LogWarning` pattern the recipe pass uses (swap the message to
  name `node.id`) and use the best-clearance candidate found (Review Focus
  item 3) — never leave `node.x/node.y` unset.
- Set `node.x`/`node.y` from the chosen candidate, add `(candidate,
  node.radius)` to `placed`, same as the recipe pass.

- [ ] **Step 5: Edit `_brewing.json`'s `uyumsuz` entry**

Replace:
```json
{ "id": "uyumsuz", "displayName": "Uyumsuz Karışım", "x": -0.80, "y": -0.60, "radius": 0.16, "recipe": ["gece_golgesi", "aglayan_sogut"] }
```
with:
```json
{ "id": "uyumsuz", "displayName": "Uyumsuz Karışım", "x": -0.80, "y": -0.60, "radius": 0.16, "catchAll": true }
```
(`x`/`y` kept as the pre-randomize fallback shown in the editor/for
`JsonUtility` defaults, same convention as every recipe node.)

- [ ] **Step 6: Add `"uyumsuz"` to the burokrat brew node's `targetEmotions`**

In `Assets/_Project/Story/Resources/Story/customer_02_burokrat.json`, node
`burokrat_c7fd9f9e__brew`, change:
```json
"targetEmotions": ["kibir", "korku", "cesaret"]
```
to:
```json
"targetEmotions": ["kibir", "korku", "cesaret", "uyumsuz"]
```
(The verdict node's `uyumsuz` route already points at `burokrat_2aabd29a`
— no route change needed.)

- [ ] **Step 7: Run the smoke test to verify it passes**

Run the same command as Step 3.
Expected: `Logs/story-smoke.txt` shows Case J PASS over 200 seeds (every
node, `uyumsuz` included, stays clear of every herb ray and inside
`mapRadius`; `targetEmotions` contains `uyumsuz`; any inter-circle overlap
stays within `OverlapTolerance` and shows only as a transcript `warn:`
line, never a failure), and every other case (`A`–`I`) still PASS (no
regression from the `EmotionLayout` restructure).

- [ ] **Step 8: Commit**

```bash
git add Assets/_Project/Scripts/Potion/BrewData.cs \
        Assets/_Project/Scripts/Potion/EmotionLayout.cs \
        Assets/_Project/Scripts/Editor/StorySmokeTest.cs \
        Assets/_Project/Story/Resources/Story/_brewing.json \
        Assets/_Project/Story/Resources/Story/customer_02_burokrat.json
git commit -m "feat: gap-placed catch-all emotion knob (uyumsuz)"
```

---

## Task 2: Designer documentation

**Files:**
- Modify: `Assets/_Project/Story/DESIGNER_GUIDE.md:110-124`

**Interfaces:**
- Consumes: Task 1's `catchAll` field name and `#iksir:<id>` tagging
  convention (unchanged from existing recipe tagging).
- Produces: nothing consumed by other tasks (documentation leaf).

- [ ] **Step 1: Rewrite the `uyumsuz` note**

Replace the paragraph at lines 110-117 (currently describing `uyumsuz` as
reachable through the specific Siyah Gala+İnci Çiçeği ratio) to state: the
"kalan/diğer" branch is tagged with `#iksir:<id>` exactly like a real
recipe branch, but in `_brewing.json` that emotion is given `catchAll:
true` instead of `recipe` — its on-radar position is computed automatically
from whatever angular gap the real recipe circles leave open each session,
not from a specific herb pair, so it represents "none of the above" rather
than one more specific wrong combo. Keep the existing sentence about the
real kibir/korku/cesaret recipes unchanged.

- [ ] **Step 2: Update the Arcweave-parity note**

Replace line 119-124's "dördüncüsü silinebilir — catch-all otomatik" framing
(which currently describes the *silent* `"*"`-route fallback, a different
mechanism) with: if a *visible, aimable* catch-all knob is wanted, the
fourth branch must also be tagged `#iksir:<id>` like the real ones (not
left untagged/deleted) — leaving it untagged/absent still works, but then
there's no on-radar circle for it, only the silent automatic `"*"` →
default "yanlış iksir" line described in section 4.

- [ ] **Step 3: Commit**

```bash
git add Assets/_Project/Story/DESIGNER_GUIDE.md
git commit -m "docs: document catch-all emotion knob authoring convention"
```
