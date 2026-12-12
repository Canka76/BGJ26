using System;
using System.Collections.Generic;
using BGJ26.Story;
using UnityEngine;

namespace BGJ26.Potion
{
    /// <summary>
    /// MonoBehaviour wrapper owning one BrewSimulation. Loads BrewConfig in Awake.
    /// Exposes events so UI and ShopLoop can react without coupling to the simulation internals.
    /// </summary>
    public sealed class BrewController : MonoBehaviour
    {
        public BrewConfig Config { get; private set; }
        public BrewSimulation Sim { get; private set; }

        /// <summary>Raised after every drop, temperature change, or reset.</summary>
        public event Action Changed;

        /// <summary>Raised once per Serve/ForceResult with the final result.</summary>
        public event Action<BrewResult> Brewed;

        /// <summary>
        /// Concentration used by the debug Drop shortcut. The player-facing path takes its
        /// concentration from the mortar instead (see BREWING_DESIGN.md §2C).
        /// </summary>
        public float CurrentGrind { get; set; }

        /// <summary>Mortar and alembic the player prepares essences on.</summary>
        public BrewBench Bench { get; private set; }

        private void Awake()
        {
            Config = StoryDatabase.LoadBrewConfig();
            EmotionLayout.Randomize(Config, new System.Random());
            Sim = new BrewSimulation(Config);
            Bench = new BrewBench();
            CurrentGrind = Config.tuning.grindWhole;
        }

        /// <summary>Debug shortcut: adds one drop of a herb using CurrentGrind.</summary>
        public void Drop(string herbId)
        {
            Sim.AddDrop(herbId, CurrentGrind);
            Changed?.Invoke();
        }

        /// <summary>Queues a grain of material into the alembic. See BrewBench.AddGrain.</summary>
        public bool AddToAlembic(string herbId, bool isGround, float portion = 1f)
        {
            if (!Bench.AddGrain(herbId, isGround, portion)) return false;
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Releases one distilled drop into the cauldron, moving the cursor by the herb
        /// vector scaled by the grain's concentration (ground counts double) and heat
        /// mobility. False when the alembic is empty.
        /// </summary>
        public bool Drip()
        {
            if (!Bench.TryTakeGrain(out var grain)) return false;
            float grind = (grain.IsGround ? Config.tuning.grindGround : Config.tuning.grindWhole) * grain.Portion;
            Sim.AddDrop(grain.HerbId, grind);
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Advances the cursor by one step along the combined vector of all grains
        /// currently in the alembic, consuming one grain's worth of capacity.
        /// </summary>
        public bool PourStep()
        {
            int count = Bench.Count;
            if (count == 0) return false;

            Vector2 total = Vector2.zero;
            foreach (var g in Bench.Grains)
            {
                var herb = Config.Herb(g.HerbId);
                if (herb == null)
                {
                    Debug.LogWarning($"[BrewController] PourStep: unknown herb id '{g.HerbId}' in alembic — contribution skipped.");
                    continue;
                }
                float grind = (g.IsGround ? Config.tuning.grindGround : Config.tuning.grindWhole) * g.Portion;
                total += herb.Direction * grind;
            }

            if (!Bench.TryTakeGrain(out _)) return false;

            Sim.AddVectorStep(total / count);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Changes temperature by delta degrees.</summary>
        public void Heat(float delta)
        {
            Sim.ChangeTemperature(delta);
            Changed?.Invoke();
        }

        /// <summary>
        /// Debug shortcut: shoves the cursor straight to a position by a map-unit delta.
        /// Not a player mechanic — the cursor is only ever moved by distilled drops and
        /// heat in normal play, so free dragging would trivialise the puzzle
        /// (BREWING_DESIGN.md §2D).
        /// </summary>
        public void Stir(Vector2 deltaMapUnits)
        {
            Sim.Stir(deltaMapUnits);
            Changed?.Invoke();
        }

        /// <summary>Resets the cauldron to neutral state.</summary>
        public void ResetCauldron()
        {
            Sim.Reset();
            Changed?.Invoke();
        }

        /// <summary>
        /// Resolves the current cursor position against the given emotion targets,
        /// fires Brewed, then resets.
        /// </summary>
        public void Serve(IReadOnlyList<string> targetEmotionIds)
        {
            var result = Sim.Resolve(targetEmotionIds);
            Debug.Log($"[BrewController] Serve → {result}");
            Brewed?.Invoke(result);
            Sim.Reset();
            Changed?.Invoke();
        }

        /// <summary>Debug shortcut: bypass simulation and hand a fixed result directly.</summary>
        public void ForceResult(BrewResult result)
        {
            Debug.Log($"[BrewController] ForceResult → {result}");
            Brewed?.Invoke(result);
            Sim.Reset();
            Changed?.Invoke();
        }
    }
}
