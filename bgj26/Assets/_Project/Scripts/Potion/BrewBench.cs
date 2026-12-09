using UnityEngine;

namespace BGJ26.Potion
{
    /// <summary>
    /// The preparation bench: the mortar the player grinds a herb in, and the alembic the
    /// ground essence is poured into before it is distilled into the cauldron drop by drop.
    /// Plain C# so it can be exercised without a scene (see BREWING_DESIGN.md §2C and §2D).
    /// </summary>
    public sealed class BrewBench
    {
        private readonly BrewConfig _config;

        public BrewBench(BrewConfig config)
        {
            _config = config;
        }

        // ── Mortar ───────────────────────────────────────────────────────────

        /// <summary>Herb currently in the mortar, empty when the mortar is clean.</summary>
        public string MortarHerbId { get; private set; } = string.Empty;

        /// <summary>How far the herb has been ground: 0 = whole leaf, 1 = powder.</summary>
        public float MortarProgress { get; private set; }

        public bool MortarLoaded => !string.IsNullOrEmpty(MortarHerbId);

        /// <summary>Concentration the mortar would yield right now, grindFine..grindPowder.</summary>
        public float MortarGrind =>
            Mathf.Lerp(_config.tuning.grindFine, _config.tuning.grindPowder, MortarProgress);

        // ── Alembic ──────────────────────────────────────────────────────────

        /// <summary>Herb loaded into the alembic, empty when there is nothing to distil.</summary>
        public string AlembicHerbId { get; private set; } = string.Empty;

        /// <summary>Concentration frozen in when the mortar was poured in.</summary>
        public float AlembicGrind { get; private set; }

        public bool AlembicLoaded => !string.IsNullOrEmpty(AlembicHerbId);

        // ── Operations. Each returns true when something actually changed. ───

        /// <summary>Puts a whole herb into the mortar, replacing whatever was there.</summary>
        public bool Load(string herbId)
        {
            if (string.IsNullOrEmpty(herbId)) return false;
            MortarHerbId   = herbId;
            MortarProgress = 0f;
            return true;
        }

        /// <summary>
        /// Grinds the herb. progressDelta is a fraction of a full grind, so a quarter turn
        /// of the pestle passes 0.25. Grinding an empty or fully ground mortar does nothing.
        /// </summary>
        public bool Grind(float progressDelta)
        {
            if (!MortarLoaded || progressDelta <= 0f) return false;

            float next = Mathf.Clamp01(MortarProgress + progressDelta);
            if (next <= MortarProgress) return false;

            MortarProgress = next;
            return true;
        }

        /// <summary>
        /// Tips the mortar into the alembic, freezing in the concentration ground so far
        /// and leaving the mortar clean. False when there is nothing to pour.
        /// </summary>
        public bool Pour()
        {
            if (!MortarLoaded) return false;

            AlembicHerbId  = MortarHerbId;
            AlembicGrind   = MortarGrind;
            MortarHerbId   = string.Empty;
            MortarProgress = 0f;
            return true;
        }

        /// <summary>Empties both vessels.</summary>
        public void Clear()
        {
            MortarHerbId   = string.Empty;
            MortarProgress = 0f;
            AlembicHerbId  = string.Empty;
            AlembicGrind   = 0f;
        }
    }
}
