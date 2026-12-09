# Handoff — Potion Shop Dialogue + Brewing Pipeline

**Commit:** `a76883b49a` on `main`  
**Date:** 2026-12-09  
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
| Smoke test | Tools/BGJ26/Run Story Smoke Test | `Logs/story-smoke.txt` — ends `SMOKE OK 6/6` |
| Scene builder | Tools/BGJ26/Build Shop Scene | `Assets/_Project/Scenes/Shop.unity` |

### Runtime
- **DialogueRuntime** — data-driven chapter playback, plain C#, no MonoBehaviour
- **BrewSimulation** — vector cursor maths (mobility, drop, temperature push/pull, closeness resolve)
- **BrewController** — MonoBehaviour wrapper; `Drop / Heat / Serve / ForceResult`
- **ShopLoop** — `Boot→ChapterStart→Dialogue↔Brewing→ChapterEnd→Done` FSM
- **DialogueView** — 42%-screen panel, 22px body, 54px buttons with LayoutElement; Show/Hide toggles `_canvas` (sortingOrder 10)
- **BrewView** — radar + herb/grind/temp/serve/debug buttons; Show/Hide toggles `_canvas` (sortingOrder 20)

### Data files
| File | Purpose |
|------|---------|
| `Resources/Story/_brewing.json` | 8 emotions, 4 herbs, all tuning constants — no recompile to tune |
| `Resources/Story/_defaults.json` | Wrong-potion fallback text + outcome |
| `Resources/Story/main_board.json` | Imported chapter: prologue + first customer, 15 nodes |
| `Assets/_Project/Story/SCHEMA.md` | Authoring rules (read before next Arcweave export) |

---

## Known working state
- 0 CS compile errors
- `SMOKE OK 6/6` (cases A–F: dialogue walk, power_elixir, wisdom_elixir, miss, 4-drop maths, overheat, crystallize)
- Shop.unity plays: dialogue panel visible, continue/choice buttons clickable
- MCP Unity connected on port 8090

## What is NOT yet done
- **Play-mode full walkthrough** — dialogue→brew→ending loop verified structurally but not played all the way through by a human
- **Brewing gesture input** — currently buttons only; `BrewSimulation` exposes `Position / Temperature / CursorRadius / Mobility / CurrentFlaw / DropCount` for future mortar/alembic gesture layer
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
4. **Tools → BGJ26 → Build Shop Scene** (only needed if adding new components)
5. Press Play

## Key invariants (do not break)
- `DialogueView.Show/Hide` and `BrewView.Show/Hide` must toggle `_canvas.gameObject`, not `gameObject` — toggling `gameObject` disables the shared ShopLoop object
- Verdict nodes must end with a catch-all route `{emotionId:"*", minCloseness:0}` — the validator enforces this
- `_brewing.json` emotion `id` values must match Arcweave component `customId` values exactly
- `StoryDatabase.LoadBrewConfig()` throws `StoryFormatException` if `emotions`, `herbs`, or `tuning` is missing
