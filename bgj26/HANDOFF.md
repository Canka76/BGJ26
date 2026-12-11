# Handoff — Physical Mortar & Pestle Grinding Station

**Branch:** `feat/physical-mortar-bench` (cut from `fece5f9` on `main`)
**Date:** 2026-12-11
**Unity:** 6000.0.71f1 · URP 2D · no asmdefs · no Newtonsoft.Json · legacy `UnityEngine.Input`

> **Full build plan:** `local://mortar-grinding-plan.md` (session artifact; copy its
> content into the repo if you want it durable). This handoff supersedes the previous
> one in the same file — read "What changed this session" below for the
> fragment-pool + sizing work layered on top of the original physical bench.

---

## What changed this session

### Crushed-leaf fragment pool (`Scripts/Bench/`)
A pestle hit that clears `_minCrushImpulse` no longer just flips `HerbLeaf.IsGround` —
it **bursts the struck leaf into 3–5 pooled fragments** and consumes the original.

- **`HerbLeaf`**: gained `Portion` (1 for a whole leaf, `1/N` for one of N fragments),
  `Tint`, `Pool`, `Body`, `Despawn()` (returns to pool or `Destroy`s a jar leaf),
  `InitializeFragment(herbId, color, portion)`. `TakeHit` now calls
  `LeafFragmentPool.Instance.Burst(this, 3..5)` then `Despawn()`; if no pool is in the
  scene it falls back to the old single-ground-leaf behavior (never silently breaks).
- **`LeafFragmentPool`** (new): one instance on `BenchRoot`. Prewarms `_capacity` (32)
  inactive leaves at `Awake` — **zero allocation** on crush. `Burst` rents from an idle
  `Stack<HerbLeaf>`, falling back to recycling the oldest live fragment
  (`Queue<HerbLeaf>`) once exhausted. Fragments scatter outward in a cone with random
  speed/spin.
- **Value conservation**: each fragment's `Portion = source.Portion / count`, carried
  through `Grain.Portion` → `BrewBench.AddGrain(herbId, isGround, portion = 1f)` →
  `BrewController.Drip()` (`grind *= grain.Portion`). N fragments of one crushed leaf
  are worth exactly what the single ground leaf was — smoke-test Case I proves this
  (`PortionSplit`: 4×0.25-portion fragments ≡ 1×1.0-portion leaf).
- **Destroy routing**: `AlembicIntake`, `BenchDespawn` (×2 sites), `CarriedFollow`
  (RMB/Esc cancel) all route through `HerbLeaf.Despawn()` now, not raw `Destroy`, so
  pooled fragments actually return to the pool. `BenchDespawn` resets its fade
  scale/alpha on `OnEnable` (captures `_baseScale` fresh) so a recycled fragment never
  inherits a previous fade's shrink.

### Sprite/collider size sync (`HerbLeaf.cs`)
Bug: `CircleCollider2D.radius` was a fixed Inspector value untouched by code, while
`_renderer.sprite` swaps between differently-sized assets (whole vs ground). In
`SpriteRenderer`'s default **Simple** draw mode, rendered size comes from the sprite's
own native pixel bounds × `transform.lossyScale` — independent of the collider — so a
smaller ground sprite rendered visibly smaller than the (unmoved) collider, looking
like the leaf was "floating." Confirmed live: `_wholeSprite`/`_groundSprite` were
different-sized built-in placeholders ("Knob" / "Background").

**First attempt used `SpriteDrawMode.Sliced` + explicit `_renderer.size`** — reverted:
Sliced/Tiled silently ignore `size` on Tight-mesh sprites, which is Unity's **import
default** for new textures (confirmed via project `.meta` files), so it would have
broken the moment real herb art replaced the placeholders.

**Fix actually shipped**: stayed in Simple draw mode. New `[SerializeField, Min(0.01f)]
private float _spriteDiameter = 1f;` — the one Inspector-editable "leaf size" knob.
`ApplySize(sprite, factor)` sets the collider's **local** radius to half the sprite's
own native bounds, then sets `transform.localScale = (_spriteDiameter / native) *
factor`. Because the collider and renderer share one transform, they land on the same
world size regardless of which sprite is assigned or its native pixel size — `factor`
is `1` for a whole leaf, `_fragmentScale` (0.45) for a fragment, and the existing
despawn fade still works unmodified (it just scales whatever `ApplySize` produced).
Called from `Awake`, `OnValidate` (live Inspector preview), `Initialize`,
`InitializeFragment`, and `TakeHit`'s no-pool fallback.

### Scene fixes (`demo_Scene.unity`)
- `LeafFragmentPool` added to `BenchRoot`, `_fragmentPrefab` bound to
  `Herb_Prefabs.prefab`, `_capacity: 32`. **Add via MCP `update_component` using the
  bare class name** (`"LeafFragmentPool"`, not `"BGJ26.Bench.LeafFragmentPool"`) — the
  namespace-qualified name fails with `Component type not found` even after a clean
  recompile; bare name resolves fine.
- Deleted stray duplicate `Mortar/Interior (1)` trigger — sat off the mortar entirely
  at world (0.80, −2.43), so anything landing there was wrongly flagged `InMortar`
  (grindable in mid-air, exempt from despawn forever). Nothing referenced it.
- `Mortar/Lid` `BoxCollider2D.isTrigger` set to `false` — it was a trigger, so
  `MortarBowl.SetLidOpen` toggled a collider that blocked nothing; a pestle swing (or
  now, a fragment burst) could fly straight off the mortar regardless of tilt.

### Story smoke test (`Scripts/Editor/StorySmokeTest.cs`)
New **Case I — Fragment portions** (total now 9, was 8): `PortionSplit` (4×0.25-portion
fragments distil identically to 1×1.0-portion leaf), `HalfGroundEqualsWhole`
(`grindGround × 0.5 == grindWhole`), `DefaultPortionWhole` (`AddGrain`'s default
portion is `1f`). Cases A–H untouched.

---

## Known issues fixed previous session (still true, unchanged)
1. Full-screen `raycastTarget` blocked all bench clicks — fixed, `raycastTarget: false`
   on `Canvas_Brewing/Background` and `Table`.
2. Grab-then-instant-release race (`OnMouseDown` fires before `Update` same frame) —
   fixed via `_grabFrame` guard in every `IBenchGrabbable`.
3. `HoldGesture` multi-class-file MCP add-component bug — fixed by splitting into its
   own file; **still add new components via the Editor's Add Component, not the MCP
   bridge, when in doubt.**
4. Leaf prefab's hard despawn net was at the old `-2` default, destroying leaves resting
   on the table instantly instead of fading — fixed, `_tableBottomY = -4.5`.

## Tooling limitations found (cumulative)
- `mcp__mcp_unity_update_component` **cannot resolve component-typed field references
  to GameObjects nested below scene root** — only root-level names resolve. Wire
  nested-object component references by hand in the Inspector.
- `mcp__mcp_unity_update_component`'s `componentName` wants the **bare class name**,
  not the namespace-qualified one, even though the error message when it fails
  (`"not found in Unity"`) gives no hint this is the problem — it looks identical to a
  "script doesn't exist yet, needs recompile" error. Try the bare name before assuming
  a missing recompile.
- The MCP bridge occasionally goes unresponsive (`Request timed out`) for 20–40s right
  after a script recompile or domain reload — this is a reconnect window, not a
  failure; retry after a short sleep rather than treating it as broken.
- No input-simulation tool exists (no mouse click / drag into the Game view) — every
  interactive play-mode check in this project needs a human at the keyboard. Structural
  verification (component state, console logs, prewarm counts) is all that's
  automatable.

---

## Known working state
- 0 CS compile errors, 0 warnings (confirmed after every step this session)
- `SMOKE OK 9/9` (cases A–H unchanged, new case I passes)
- Scene: `BenchRoot` now has `BenchStation` + `BenchHand` + `LeafFragmentPool`;
  `Mortar/Interior (1)` removed; `Mortar/Lid` collider solid; everything else as the
  previous handoff described.

## What is NOT yet done
- **Full interactive play-mode walkthrough** — still not run; no tool can simulate
  mouse clicks into the Game view. Everything above was verified structurally
  (component inspection via MCP, console logs, smoke test), not by actually clicking
  through a crush in the running game. **This is the single most important next step**
  — in particular, confirm the fragment burst visually looks right (cone spread, speed,
  spin) and that the sprite/collider now visibly match for both the ground-only
  fallback leaf and for fragments.
- `AlembicHold`'s `HoldGesture` wiring — carried over from the previous handoff as
  unconfirmed; re-check it's still linked.
- Physics tuning (`minCrushImpulse`, tilt-opens-at, pestle/mortar follow speeds,
  `LeafFragmentPool`'s `_spawnRadius`/`_minSpeed`/`_maxSpeed`/`_coneDegrees`/`_maxSpin`)
  — all plan-default starting values, never tuned against real play.
- `_spriteDiameter` is `1f` on the prefab, matching the old collider radius (0.5) — once
  real herb art replaces the "Knob"/"Background" placeholders, re-check this still
  looks right (it's now a single Inspector number instead of being baked into the art).
- `BenchItem` physics layer, sound, particles (`AlembicIntake._puff` unassigned),
  shaders — none, as before.

---

## MCP Unity setup
```json
// bgj26/.mcp.json
{
  "mcpServers": {
    "mcp-unity": {
      "command": "C:/Program Files/nodejs/node.exe",
      "args": ["H:/GitRepos/BGJ26/BGJ26/bgj26/Library/PackageCache/com.gamelovers.mcp-unity@d572dc88f1b9/Server~/build/index.js"],
      "env": {
        "MCP_UNITY_SETTINGS_PATH": "H:/GitRepos/BGJ26/BGJ26/bgj26/ProjectSettings/McpUnitySettings.json",
        "MCP_UNITY_AUTH_TOKEN_PATH": "H:/GitRepos/BGJ26/BGJ26/bgj26/Library/McpUnity/bridge-token"
      }
    }
  }
}
```
⚠️ `Library/PackageCache` is wiped on Unity reimport. If the bridge stops working, re-run:
```
cd "...\Library\PackageCache\com.gamelovers.mcp-unity@<hash>\Server~"
npm install && npm run build
```
Or move `Server~` somewhere stable and update the path in `.mcp.json`.

⚠️ **Do not use `update_component` to wire component-typed fields to nested
GameObjects** — see Tooling limitation above. Root-level objects resolve fine.

⚠️ **`update_component`'s `componentName` wants the bare class name** (`"MyScript"`),
not namespace-qualified (`"My.Namespace.MyScript"`) — the latter fails even for a
freshly-compiled, correctly-named class.

---

## Next session checklist
1. Enter Play Mode, crush a leaf with the pestle, confirm: ~3–5 small ground fragments
   appear and scatter, sprite and collider visually match on both whole leaves and
   fragments, fragment pool count plateaus at 32 under repeated crushing.
2. Re-check `AlembicHold` has `HoldGesture` and `BrewView._alembic` is linked (carried
   over, unconfirmed).
3. Run the full interactive walkthrough from the original plan (carry, pour,
   drop-into-mortar, crush, tilt, intake counting, FIFO drip, despawn, mutual
   exclusivity) plus the new fragment behavior above.
4. `Tools/BGJ26/Run Story Smoke Test` → confirm `SMOKE OK 9/9` still holds.
5. `get_console_logs` → zero errors/warnings across the whole pass.
6. Once (1)–(5) are clean, dispatch the final whole-branch review and merge via
   `superpowers:finishing-a-development-branch`.

## Key invariants (do not break)
- `BrewView` stays inspector-driven: no `UiFactory` calls, no runtime widget
  construction for the UI it still owns (radar, readout, flame, serve/reset).
- Grinding state lives **only** in the physical world (`HerbLeaf.IsGround`/`Portion`) —
  the mortar has no abstract progress number; don't reintroduce one.
- The alembic accepts **both** ground and unground leaves — grinding is optional
  (half effect unground, full/double effect ground), never a gate.
- `BrewBench.Grain` order is FIFO — `Drip()` must dequeue oldest-first.
- A crushed leaf's total `Portion` across all its fragments must stay `1.0` — if you
  change fragment count bounds (`_minFragments`/`_maxFragments`) or the burst math,
  re-check smoke-test Case I's `PortionSplit` still passes.
- `LeafFragmentPool` must stay allocation-free on the hot path (`Burst`/`Return`) — no
  `Instantiate`/`Destroy` outside `Awake`'s prewarm.
- `_brewing.json` emotion `id` values must match Arcweave component `customId`
  values exactly; `StoryDatabase.LoadBrewConfig()` throws `StoryFormatException` if
  `emotions`, `herbs`, or `tuning` is missing.

---

## Mortar collider/lid fixes (commits `601d8b9`, `dc94695`)
- `Floor`/`WallLeft`/`WallRight`/`Interior`/`Lid` were parented under `Mortar` at
  local y ~0.5–1.13, floating above the sprite's actual -0.5..0.5 extent — leaves
  rested on the root collider's edge instead of entering the bowl. Dropped 1.1
  local units so the group sits inside the sprite.
- `Mortar` root `BoxCollider2D` (the grab/click target) is shrunk to the rim area
  only (`offset: {0, 0.3}`, `size: {1, 0.4}`) and kept solid (`isTrigger: false`).
  It no longer overlaps `Floor`/`WallLeft`/`WallRight`/`Interior` at all — this is
  load-bearing, not cosmetic: when it did overlap, tilting the mortar swept a
  full-sprite solid collider through resting leaves and launched them, and making
  it a trigger instead made `MortarBowl.OnTriggerEnter2D` fire for the compound
  rigidbody's *every* trigger collider (Unity delivers 2D trigger callbacks to the
  rigidbody owner's GameObject for all of its colliders, not just the one that
  actually overlapped), falsely setting `InMortar = true` for any leaf merely
  touching the sprite silhouette. Don't re-grow the root collider or re-trigger it
  without re-checking both failure modes.
- **`Lid` is `activeSelf: false` again and effectively dead code.**
  `MortarBowl.SetLidOpen` toggles `_lid.enabled`, but the whole `Lid` GameObject is
  inactive, so the toggle has no runtime effect either way. It was briefly
  reactivated this session to fix a fling-out concern, but `SetLidOpen`'s
  "solid at rest, open past `_tiltOpensAt`" logic then sealed the mouth whenever
  the mortar wasn't tilted, blocking leaf entry entirely. Walls alone already
  contain leaves fine during hammering (verified by hand), so Lid was disabled
  again rather than reworking the open/seal state machine. If you need the
  fling-out guard back, don't just reactivate it — `SetLidOpen` needs to key off
  something other than tilt angle (e.g. "is a leaf present AND the pestle is
  actively swinging"), or the lid needs deleting along with the dead
  `_lid`/`SetLidOpen` path.
