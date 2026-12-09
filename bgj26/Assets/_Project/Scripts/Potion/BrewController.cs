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

        /// <summary>Current grind concentration. Set to grindFine, grindMedium or grindPowder.</summary>
        public float CurrentGrind { get; set; }

        private void Awake()
        {
            Config = StoryDatabase.LoadBrewConfig();
            Sim = new BrewSimulation(Config);
            CurrentGrind = Config.tuning.grindMedium;
        }

        /// <summary>Adds one drop of the given herb using CurrentGrind as concentration.</summary>
        public void Drop(string herbId)
        {
            Sim.AddDrop(herbId, CurrentGrind);
            Changed?.Invoke();
        }

        /// <summary>Changes temperature by delta degrees.</summary>
        public void Heat(float delta)
        {
            Sim.ChangeTemperature(delta);
            Changed?.Invoke();
        }

        /// <summary>Stirs the mixture by a delta in map units; raises Changed.</summary>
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
