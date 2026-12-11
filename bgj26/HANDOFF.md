# Handoff — Potion Shop Dialogue + Brewing Pipeline

**Commit:** `3126419` on `main`
**Date:** 2026-12-11
**Unity:** 6000.0.71f1 · URP 2D · no asmdefs · no Newtonsoft.Json

> **Brewing mechanics are specified in [`BREWING_DESIGN.md`](BREWING_DESIGN.md) — that
> document is authoritative.** Read it before touching anything under `Scripts/Potion`
> or the brew UI. Cursor position changes only through alembic drops and heat, never
> through free dragging; player-facing input is gestures only, buttons are debug.

---

## What was built

### Story pipeline (editor-only)
| Tool | Menu | Output |
|------|------|--------|
| Arcweave importer | Tools/BGJ26/Import Arcweave Export… | `Resources/Story/<boardCustomId>.json` |
| Validator | Tools/BGJ26/Validate Story | `Logs/story-validation.txt` |
| Smoke test | Tools/BGJ26/Run Story Smoke Test | `Logs/story-smoke.txt` — ends `SMOKE OK 8/8` |
| Scene builder | Tools/BGJ26/Build Shop Scene | `Assets/_Project/Scenes/Shop.unity` (no longer touches BrewView, see below) |

### Runtime
- **DialogueRuntime** — data-driven chapter playback, plain C#, no MonoBehaviour
- **BrewSimulation** — vector cursor maths (mobility, drop, temperature push/pull, closeness resolve), plus `Stir()` (debug-only free drag)
- **BrewBench** — plain C# mortar/alembic state: `Load / Grind / Pour`, nothing Unity-specific; unit-tested by smoke Case H
- **BrewController** — MonoBehaviour wrapper; `Drop(debug) / Heat / Serve / ForceResult / LoadMortar / GrindMortar / PourIntoAlembic / Drip`; owns a `Bench`
- **ShopLoop** — `Boot→ChapterStart→Dialogue↔Brewing→ChapterEnd→Done` FSM; finds `BrewView` via `FindFirstObjectByType`, calls it only through `?.` until a panel is wired into the scene
- **DialogueView** — 42%-screen panel, 22px body, 54px buttons with LayoutElement; Show/Hide toggles `_canvas` (sortingOrder 10); still built in code via `UiFactory`
- **BrewView** — **inspector-driven, builds no UI itself** (see "Brewing UI architecture" below)
- **BrewGestures.cs** — `DragGesture`, `SwirlGesture`, `HoldGesture`, `DragSource`: the four pointer primitives the brew panel is built from
- **HerbJar / EmotionKnob** — thin `Bind()` wrappers for the two prefabs `BrewView` spawns at runtime

### Data files
| File | Purpose |
|------|---------|
| `Resources/Story/_brewing.json` | 8 emotions, 4 herbs, all tuning constants — no recompile to tune |
| `Resources/Story/_defaults.json` | Wrong-potion fallback text + outcome |
| `Resources/Story/main_board.json` | Imported chapter: prologue + first customer, 15 nodes |
| `Assets/_Project/Story/SCHEMA.md` | Authoring rules (read before next Arcweave export) |
| `BREWING_DESIGN.md` | Authoritative brewing mechanic spec (grind/distil/heat loop) |

---

## Brewing UI architecture (changed this session — read before touching BrewView)

`BrewView` used to build its entire panel at runtime via `UiFactory` (hardcoded pixel
sizes, legacy `Text` at 10–13px). That caused the panel to blur and shrink at non-1920
resolutions and gave no way to hand-tune layout. It has been **rewritten as a pure
inspector-driven component**: it never calls `UiFactory` or instantiates a canvas; it
only wires behaviour onto whatever `[SerializeField]` references are assigned on the
`BrewView` component in the scene.

**The user is hand-building the panel in a new `demo_Scene.unity`** (not `Shop.unity`)
with TextMesh Pro imported, so legacy `Text` may get swapped for TMP next session —
`BrewView` currently expects `UnityEngine.UI.Text`, that would be a real follow-up.

### Validation is split into three tiers (`Awake`)
1. **Core — hard-required, disables the whole panel if missing:** `_panelRoot`, `_radar`,
   `_cursorKnob`, `_mortar` (`SwirlGesture`), `_spout` (`DragSource`), `_alembic`
   (`HoldGesture`), `_flame` (`DragGesture`), the four readout `Text`s, `_serveButton`,
   `_resetButton`. `ValidateCoreReferences()` → `Debug.LogError` + `enabled = false`.
2. **Content — optional, warns only:** `_herbJarPrefab`, `_herbJarContainer`,
   `_emotionKnobPrefab`. Missing → `Setup()` skips `RebuildHerbJars`/`RebuildEmotionKnobs`;
   the rest of the loop (grind/pour/drip/heat/serve/reset) still works, just with an
   empty bench and an unmarked radar.
3. **Debug (F1 row) — optional, warns only:** `_debugRow`, `_stirGesture` (free-drag
   debug cursor), the two debug button prefabs + their containers, `_debugMissButton`.
   Missing → F1 does nothing, `RebuildDebugButtons` is skipped, nothing else is affected.

`_wired` / `_contentWired` / `_debugWired` gate every corresponding code path; none of
the optional tiers can throw a `NullReferenceException` even completely empty.

### Mortar → alembic drop plumbing
A `HerbJar` prefab instance's `DragSource.Dropped` event compares the GameObject it was
released over against `_mortar.gameObject` (and its children) — drop it there to call
`BrewController.LoadMortar`. The mortar's own `Spout` widget (separate GameObject, its
own `DragSource`) does the same check against `_alembic.gameObject` to call
`PourIntoAlembic`. `jar.Source` is null-guarded: a `HerbJar` prefab instance missing its
`DragSource` field logs a named warning and is skipped, not an NRE.

### `SceneBuilder` / `ShopLoop` wiring
`Tools/BGJ26/Build Shop Scene` **no longer adds a `BrewView` component** — it leaves a
comment pointing at `BREWING_DESIGN.md`. `ShopLoop.Awake` finds the panel with
`FindFirstObjectByType<BrewView>(FindObjectsInactive.Include)` and logs an error if
none exists; every call into it (`Setup/Show/Hide`) goes through `?.` so a scene with no
brew panel yet still runs the dialogue-only part of the loop.

**`Shop.unity` had a stale pre-refactor `BrewView` component** (added by the old
`SceneBuilder`, all new fields null) sitting on the `ShopLoop` GameObject — this was
found and removed this session. If `FindFirstObjectByType` ever starts returning a
`BrewView` with every field empty again, check for another stray component like that
one before assuming the code is broken.

---

## Known working state
- 0 CS compile errors
- `SMOKE OK 8/8` (cases A–F as before, G stir maths, H mortar → alembic → drop chain)
- Shop.unity plays: dialogue panel visible, continue/choice buttons clickable
- MCP Unity connected on port 8090
- `BrewView` compiles and validates correctly with zero inspector fields assigned
  (logs one error, disables itself, no crash) — not yet confirmed with a *fully* wired
  panel in play mode, since the user is still building `demo_Scene`'s layout by hand

## What is NOT yet done
- **The user's hand-built brew panel** — `demo_Scene.unity` has `TextMesh Pro` imported
  and an `Assets/_Project/Prefabs/` folder started; `HerbJar`/`EmotionKnob` prefabs and
  the panel's `BrewView` inspector wiring were still in progress when this session ended.
  Next session: ask where that stands before assuming anything is wired.
- **Play-mode full walkthrough with a real panel** — the gesture chain (grind → pour →
  drip → heat → serve) has not yet been played end to end with a fully wired `BrewView`;
  only the old code-built panel was smoke-tested in play mode, before the inspector-driven
  rewrite.
- **Legacy `Text` vs TextMesh Pro** — `BrewView`/`HerbJar`/`EmotionKnob` all use
  `UnityEngine.UI.Text`. TMP is now imported in the project; if the user's prefabs use
  `TMP_Text` instead, the `GetComponentInChildren<Text>()` calls in
  `RebuildDebugButtons` and the `Text` fields on `HerbJar`/`EmotionKnob` will need a
  TMP variant (not done, not asked for yet).
- **Brewing game feel** — the mortar/alembic/flame gesture chain works, but drops land
  with no sound, no steam or ice particles and no resonance hum (BREWING_DESIGN.md §4)
- **Audio, particles, shaders** — none; `BrewFlaw` state is available for visual/audio hooks
- **Arcweave component rename** — `power_elixir` / `wisdom_elixir` are temporary emotion ids; rename them to real emotion ids (`cesaret`, `kibir`, etc.) in Arcweave, delete the two temp entries from `_brewing.json`, re-import
- **Second customer board** — `ShopLoop` will auto-select it by `order` once a second chapter file exists
- **Profiler GC-alloc check** — `VisibleChoices` list is pre-allocated; not measured yet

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

---

## Authoring loop (next session)
1. Edit board in Arcweave, export → `project_settings.json`
2. **Tools → BGJ26 → Import Arcweave Export…** — picks up new board, validates automatically
3. Check `Logs/story-import.txt` (0 errors) and `Logs/story-validation.txt`
4. **Tools → BGJ26 → Build Shop Scene** (only needed if adding new components; no longer touches BrewView)
5. Press Play

## Brewing panel setup checklist (hand-built, not generated)
On the `BrewView` component in the scene, fill in at minimum the **core** group to get
a working panel: `Panel Root`, `Radar`, `Cursor Knob`, `Mortar` (needs `SwirlGesture`),
`Spout` (needs `DragSource`), `Alembic` (needs `HoldGesture`), `Flame` (needs
`DragGesture`), the four readout labels, `Serve Button`, `Reset Button`. Herb jars,
emotion knobs and the F1 debug row can be added later without touching code — missing
ones only log a warning.

## Key invariants (do not break)
- `DialogueView.Show/Hide` and `BrewView.Show/Hide` must toggle `_canvas`/`_panelRoot`'s GameObject, not `gameObject` — toggling `gameObject` disables the shared ShopLoop object
- `BrewView` must stay inspector-driven: do not reintroduce `UiFactory` calls or runtime widget construction into it
- Verdict nodes must end with a catch-all route `{emotionId:"*", minCloseness:0}` — the validator enforces this
- `_brewing.json` emotion `id` values must match Arcweave component `customId` values exactly
- `StoryDatabase.LoadBrewConfig()` throws `StoryFormatException` if `emotions`, `herbs`, or `tuning` is missing
