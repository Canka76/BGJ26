# Alembic Faucet & Pooled Droplet Pouring Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the UI-hold `Drip()` mechanic with a world-space faucet on the alembic that pours pooled 2D physics droplets into a potion bottle, advancing `cursor_knob` step-by-step along the combined diagonal vector of all herbs in the alembic.

**Architecture:** `BrewBench` computes the combined vector of all queued grains and tracks remaining pour progress. `AlembicFaucet` spawns pooled `LiquidDroplet`s (`Rigidbody2D` + `CircleCollider2D`) tinted with the alembic's blended color while held. `PotionBottleIntake` catches droplets, updates the bottle's fill visual, and calls `BrewController.PourStep()` to advance `BrewSimulation.Position` diagonally.

**Tech Stack:** Unity 6000.0.71f1 · URP 2D · `UnityEngine.Input` · `StorySmokeTest`

## Global Constraints

- No `asmdef` files; all runtime scripts live in `Assets/_Project/Scripts/`.
- No `Newtonsoft.Json` or external fluid packages.
- Existing `HerbLeaf` -> `AlembicIntake` intake and `AlembicIntake` blended liquid color remain intact.

## Review Focus

- **Empty alembic faucet hold:** Holding the faucet when `BrewBench.Count == 0` must not spawn droplets.
- **Missed droplets:** Droplets that miss the bottle mouth must despawn/return to pool below `_tableBottomY` so the pool never leaks.
- **Mixed-herb diagonal movement:** 3 North + 4 East grains must move `cursor_knob` diagonally along `(4, 3)` on every step, not 3× North then 4× East.
- **Reset mid-pour:** Calling `BrewController.ResetBrew()` must clear remaining pour state and reset bottle fill.
- **Zero-vector cancellation:** Equal opposite herbs (e.g., 1 North + 1 South) yield `(0, 0)` combined vector and must not produce `NaN`.

---

### Task 1: Combined Vector & Step-by-Step Pour in `BrewSimulation` / `BrewController`

**Files:**
- Modify: `Assets/_Project/Scripts/Potion/BrewSimulation.cs`
- Modify: `Assets/_Project/Scripts/Potion/BrewController.cs`
- Test: `Assets/_Project/Scripts/Editor/StorySmokeTest.cs`

**Interfaces:**
- Consumes: `BrewBench.Grains`, `BrewConfig.Herb(string id)`, `BrewTuning.grindWhole`, `BrewTuning.grindGround`
- Produces: `BrewSimulation.AddVectorStep(Vector2 step)`, `BrewController.PourStep() -> bool`

- [ ] **Step 1: Add failing smoke test Case I in `StorySmokeTest.cs`**
  Assert that queuing 3 North (`dirY = +1`) + 4 East (`dirX = +1`) grains and calling `PourStep()` 7 times moves `Sim.Position` diagonally on step 1 (`Position.x > 0 && Position.y > 0`) and lands on `(4, 3)` after 7 steps.
- [ ] **Step 2: Implement `AddVectorStep(Vector2 step)` in `BrewSimulation.cs`**
  Apply `step * Mobility` to `Position`, clamp to `mapRadius`, and preserve existing temperature/flaw rules.
- [ ] **Step 3: Implement `PourStep()` in `BrewController.cs`**
  Sum `(dirX, dirY) * grind * portion` across `Bench.Grains`, divide by `Bench.Count` for the per-step vector, dequeue one grain (or decrement remaining steps), call `Sim.AddVectorStep(step)`, and invoke `Changed`.
- [ ] **Step 4: Run `StorySmokeTest` in Unity**
  Expected: `SMOKE OK 9/9`
- [ ] **Step 5: Commit**
  `git commit -m "feat(potion): add combined-vector PourStep for diagonal cursor movement"`

---

### Task 2: Pooled `LiquidDroplet` & `LiquidDropletPool`

**Files:**
- Create: `Assets/_Project/Scripts/Bench/LiquidDroplet.cs`
- Create: `Assets/_Project/Scripts/Bench/LiquidDropletPool.cs`

**Interfaces:**
- Consumes: `LiquidDropletPool.Get() -> LiquidDroplet`, `LiquidDropletPool.Return(LiquidDroplet)`
- Produces: `LiquidDroplet.Launch(Vector2 pos, Color tint, LiquidDropletPool pool)`

- [ ] **Step 1: Create `LiquidDroplet.cs`**
  `[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(SpriteRenderer))]`. Implement `Launch(Vector2 pos, Color tint, LiquidDropletPool pool)` and return to pool in `Update()` if `transform.position.y < _despawnY`.
- [ ] **Step 2: Create `LiquidDropletPool.cs`**
  Pre-warm / rent `LiquidDroplet` instances from a `Stack<LiquidDroplet>` using a serialized `_dropletPrefab`.
- [ ] **Step 3: Commit**
  `git commit -m "feat(bench): add pooled LiquidDroplet for faucet pouring"`

---

### Task 3: `AlembicFaucet` & `PotionBottleIntake`

**Files:**
- Create: `Assets/_Project/Scripts/Bench/AlembicFaucet.cs`
- Create: `Assets/_Project/Scripts/Bench/PotionBottleIntake.cs`
- Modify: `Assets/_Project/Scripts/Bench/AlembicIntake.cs` (expose `CurrentColor`)
- Modify: `Assets/_Project/Scripts/Bench/BenchStation.cs` (bind `_faucet` and `_bottle`)

**Interfaces:**
- Consumes: `AlembicIntake.CurrentColor`, `LiquidDropletPool.Get()`, `BrewController.PourStep()`
- Produces: `AlembicFaucet.Bind(BrewController, AlembicIntake)`, `PotionBottleIntake.Bind(BrewController)`

- [ ] **Step 1: Expose `public Color CurrentColor => _liquidSprite != null ? _liquidSprite.color : _emptyColor;` in `AlembicIntake.cs`**
- [ ] **Step 2: Create `AlembicFaucet.cs`**
  On mouse down/hold over its `Collider2D` (when `!BenchHand.PointerOverUi` and `_brew.Bench.AlembicLoaded`), spawn pooled `LiquidDroplet`s at `_spout.position` at `_dropsPerSecond` rate.
- [ ] **Step 3: Create `PotionBottleIntake.cs`**
  On `OnTriggerEnter2D(Collider2D other)`, if `other.GetComponent<LiquidDroplet>()` is present, return droplet to pool, call `_brew.PourStep()`, and update `_fillSprite` scale/color.
- [ ] **Step 4: Wire `Bind` calls in `BenchStation.Setup(...)`**
- [ ] **Step 5: Commit**
  `git commit -m "feat(bench): add AlembicFaucet and PotionBottleIntake"`
