# Handoff — Physical Mortar & Pestle Grinding Station

**Branch:** `feat/physical-mortar-bench` (cut from `fece5f9` on `main`)
**Date:** 2026-12-11
**Unity:** 6000.0.71f1 · URP 2D · no asmdefs · no Newtonsoft.Json · legacy `UnityEngine.Input`

> **Full build plan:** `local://mortar-grinding-plan.md` (session artifact; copy its
> content into the repo if you want it durable). The grinding mechanic is now
> **physical, side-view, world-space 2D physics** on the table in `demo_Scene.unity` —
> the old UI-gesture mortar (`SwirlGesture`/`DragSource`) is gone.

---

## What changed this session

### Data model (`Scripts/Potion/`)
- **`BrewBench`** rewritten from mortar-progress state to a FIFO **grain queue**:
  `Grain(herbId, isGround)`, `AddGrain`, `TryTakeGrain`, `Count`, `AlembicLoaded`,
  `Clear`. Ctor is now parameterless (no config needed — grinding happens physically
  in the world, not computed via a lerp).
- **`BrewController`**: `LoadMortar/GrindMortar/PourIntoAlembic` deleted. New
  `AddToAlembic(herbId, isGround)` + rewritten `Drip()` (dequeues one grain, scales by
  `grindGround` if ground else `grindWhole`).
- **`BrewTuning`**: `grindFine/grindMedium/grindPowder` → `grindWhole` (1.0) /
  `grindGround` (2.0, exactly double). Mirrored in `_brewing.json`.
- Smoke test Case H rewritten against the new contract (empty/FIFO/ratio/distil checks).
  **`SMOKE OK 8/8` confirmed** after every step of this branch.

### New `BGJ26.Bench` namespace (`Scripts/Bench/`)
One hand, mutually exclusive: `BenchHand` (`HandState`: Empty/CarryingLeaf/
HoldingPestle/HoldingMortar), `IBenchGrabbable`. `TryClaim`/`Release` gate every
interaction; `BenchHand.PointerOverUi` guards against UI clicks reaching the bench.

| Script | Role |
|---|---|
| `BenchStation` | Scene root; binds 4 `WorldHerbJar`s + `AlembicIntake` from `BrewConfig` |
| `WorldHerbJar` | Infinite source; click (hand empty) spawns a `HerbLeaf`, claims `CarryingLeaf` |
| `HerbLeaf` | Binary `IsGround` state; `TakeHit(impulse)` flips it once, only while `InMortar` |
| `CarriedFollow` | Leaf-on-cursor while carried; `Rigidbody2D.simulated=false` during carry |
| `BenchDespawn` | 6s idle timer → fade → destroy; hard net below `_tableBottomY` |
| `MortarBowl` | Convex wall/floor colliders + sealed lid (binary open/closed at tilt threshold) |
| `MortarHandling` | Grab + RMB-drag tilt (inverse of mouse X), kinematic `MovePosition` |
| `PestleHammer` | Dynamic hammer; `OnCollisionEnter2D` sums `ContactPoint2D.normalImpulse` → `TakeHit` |
| `BenchRespawn` | Returns the pestle to rest if it ever leaves table bounds |
| `AlembicIntake` | Trigger; any leaf (ground or not) → `BrewController.AddToAlembic` |

### `BrewView` (`Scripts/UI/`)
Lost `_mortar`/`_spout`/`_grindDegreesFullTurn`/`RebuildHerbJars`'s `DragSource`
wiring. Gained `[SerializeField] BenchStation _bench` — `Setup()` calls
`_bench.Setup(brew, config)`. Alembic hold-to-drip (`HoldGesture`) and the flame
(`DragGesture`) stay UI, by design — only the mortar/pestle/jars/alembic *body* are
physical. `_alembicLabel` now reads `İmbik: {Count} tane` (mixed herbs/ground-states
share one queue, no more per-herb readout).

`SwirlGesture` and `DragSource` deleted from `BrewGestures.cs` (confirmed zero other
callers via repo-wide grep before deletion). `HerbJar.cs` + `HerbJarPrefab.prefab`
deleted — replaced by `WorldHerbJar` + `Herb_Prefabs.prefab`.

**`HoldGesture` moved to its own file** `Scripts/UI/HoldGesture.cs` — see Known Issues
below for why.

---

## Known issues fixed this session (read before re-touching the bench)

1. **Full-screen `raycastTarget` blocked all bench clicks.**
   `Canvas_Brewing/Background` and `Table` Images spanned the entire canvas with
   `raycastTarget: true`, so `EventSystem.IsPointerOverGameObject()` was `true`
   everywhere, tripping `BenchHand.PointerOverUi` on every claim/release. **Fixed:**
   `raycastTarget` set to `false` on both (decorative art, not interactive).

2. **Grab-then-instant-release race.** Unity dispatches `OnMouseDown` *before*
   `Update` in the same frame, so `GetMouseButtonDown(0)` is still `true` when
   `CarriedFollow`/`MortarHandling`/`PestleHammer`'s own `Update()` runs moments later
   that same frame — the release branch fired on the exact click that claimed the
   object. (Issue #1 had been masking this: PointerOverUi was always true, so the
   release branch never fired at all — "stuck forever" was actually two bugs
   cancelling out.) **Fixed:** each holder records `_grabFrame = Time.frameCount` in
   `OnGrabbed()` and skips its release check while `Time.frameCount == _grabFrame`.

3. **`HoldGesture` kept losing its field wiring.** It used to share a file
   (`BrewGestures.cs`) with `DragGesture`. The Unity MCP bridge's add-component path
   can only resolve the *first* class in a multi-class file (`fileID: 11500000`), so
   every attempt to add `HoldGesture` via the automated tool wrote a broken
   "Missing Script" stub (`m_Script` with no `guid`) instead of the real component —
   confirmed directly in the saved scene YAML. **Fixed:** split into its own
   `HoldGesture.cs`; add it via the Editor's **Add Component** (not the MCP bridge)
   from now on, it resolves correctly once it's the sole class in its file.

4. **Leaf prefab's despawn net destroyed leaves on the table.**
   `Herb_Prefabs.prefab`'s `BenchDespawn._tableBottomY` was still the `-2` default;
   the actual table surface sits around world y ≈ -2.7 (jars at -2.3, alembic at
   -1.21). Any leaf resting on the table was below `-2` and got destroyed instantly
   by the hard net, instead of getting the 6s fade. **Fixed:** prefab value and the
   script's default both set to `-4.5` (below the table, above the screen's bottom
   edge at world y ≈ -5 for this orthographic camera, size 5, at z=-10).

## Tooling limitation found this session
`mcp__mcp_unity_update_component` **cannot resolve component-typed field references
to GameObjects nested below scene root** — only root-level GameObject names resolve;
nested names (even full paths, even `{"instanceId": N}`) fail with
`Could not find asset '<name>'`, and at least once this silently **deleted** the
target component as a side effect of the failed call (reported via
`xd://report_issue`). **Wire nested-object component references by hand in the
Inspector**, not via this tool.

---

## Known working state
- 0 CS compile errors (confirmed after every step)
- `SMOKE OK 8/8` (cases A–H; H now exercises the grain-queue contract)
- Scene has `BenchRoot` (`BenchStation`+`BenchHand`), `Mortar` (bowl + handling + 5
  child colliders), `Pestile` (hammer + respawn), `Alembic` (intake), 4×`HerbJar`
  (`WorldHerbJar`), all wired into `BrewView` (`_bench`, `_flame`, `_tempLabel`,
  `_flawLabel`, `_alembicLabel`, `_resetButton` all set)

## What is NOT yet done
- **`AlembicHold`'s `HoldGesture` component + `BrewView._alembic`** — needs one manual
  Inspector step (Add Component → HoldGesture, then re-link the field) now that the
  multi-class-file bug (#3 above) is fixed. Not yet confirmed re-wired as of this
  handoff.
- **Full interactive play-mode walkthrough (plan's checks 1–10)** — carry, direct
  pour, drop-into-mortar (5× no tunnelling), crush flip, tilt-below/above-threshold,
  intake counting, FIFO drip at 2×/1× magnitude, despawn/off-table destroy,
  mutual-exclusivity. **Not run this session** — no tool can simulate mouse clicks
  into the Game view; this needs a human at the keyboard. The three structural bugs
  above were found and fixed via direct scene/code inspection + reasoning about
  Unity's execution order, not via a completed interactive pass.
- **Final whole-branch code review** — not dispatched (blocked on the interactive
  pass above actually passing first; no point reviewing code whose live behavior
  hasn't been confirmed).
- **Physics tuning** — `minCrushImpulse` (0.6), tilt-opens-at (60°), pestle
  `_followStrength`/`_maxSpeed`, mortar `_followSpeed` are all plan-default starting
  values, never tuned against real play.
- **`BenchItem` physics layer** — plan called for a dedicated layer; scene currently
  uses `Default` for everything. Not blocking, but collision filtering is coarser
  than planned.
- Sound, particles (`AlembicIntake._puff` unassigned), shaders — none.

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

---

## Next session checklist
1. Re-check `AlembicHold` has `HoldGesture` and `BrewView._alembic` is linked.
2. Enter Play Mode, run the plan's 10 interactive checks in order (full list in
   `local://mortar-grinding-plan.md` if still available, else see git log for this
   branch's PR description).
3. `Tools/BGJ26/Run Story Smoke Test` → confirm `SMOKE OK 8/8` still holds.
4. `get_console_logs` → zero errors/warnings across the whole pass.
5. Once (2)–(4) are clean, dispatch the final whole-branch review and merge via
   `superpowers:finishing-a-development-branch`.

## Key invariants (do not break)
- `BrewView` stays inspector-driven: no `UiFactory` calls, no runtime widget
  construction for the UI it still owns (radar, readout, flame, serve/reset).
- Grinding state lives **only** in the physical world (`HerbLeaf.IsGround`) — the
  mortar has no abstract progress number anymore; don't reintroduce one.
- The alembic accepts **both** ground and unground leaves — grinding is optional
  (half effect unground, full/double effect ground), never a gate.
- `BrewBench.Grain` order is FIFO — `Drip()` must dequeue oldest-first.
- `_brewing.json` emotion `id` values must match Arcweave component `customId`
  values exactly; `StoryDatabase.LoadBrewConfig()` throws `StoryFormatException` if
  `emotions`, `herbs`, or `tuning` is missing.
