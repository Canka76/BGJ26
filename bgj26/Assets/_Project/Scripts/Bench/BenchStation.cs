using UnityEngine;
using BGJ26.Potion;

namespace BGJ26.Bench
{
    /// <summary>
    /// Scene root for the physical bench: binds the world herb jars to the current
    /// BrewConfig and gives bench objects (leaves, pestle, mortar, alembic) a way to
    /// reach the BrewController without each hunting for it.
    /// </summary>
    public sealed class BenchStation : MonoBehaviour
    {
        [SerializeField] private WorldHerbJar[] _jars;
        [SerializeField] private AlembicIntake _alembic;
        [SerializeField] private AlembicFaucet _faucet;
        [SerializeField] private PotionBottleIntake _bottle;

        private BrewConfig _config;

        public BrewController Brew { get; private set; }

        /// <summary>Binds the four world jars (and the alembic) from the brew config.</summary>
        public void Setup(BrewController brew, BrewConfig config)
        {
            Brew = brew;
            _config = config;

            if (_alembic != null) _alembic.Bind(brew, config);
            if (_faucet != null) _faucet.Bind(brew, _alembic);
            if (_bottle != null) _bottle.Bind(brew);

            if (_jars == null) return;

            int count = Mathf.Min(_jars.Length, config.herbs.Length);
            for (int i = 0; i < count; i++)
            {
                var herb = config.herbs[i];
                if (_jars[i] == null) continue;
                _jars[i].Bind(herb.id, herb.displayName, ParseHex(herb.colorHex));
            }
        }

        /// <summary>Full "start this brew over": drops whatever the hand holds, despawns every
        /// loose leaf/fragment and droplet, re-rests the mortar, empties the alembic queue and
        /// the cauldron, then re-binds the jars/alembic/faucet/bottle (which also clears the
        /// bottle's fill and the faucet's pour state).</summary>
        public void ResetBench()
        {
            if (Brew == null || _config == null) return;

            if (BenchHand.Instance != null) BenchHand.Instance.Release();

            var leaves = FindObjectsByType<HerbLeaf>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < leaves.Length; i++) leaves[i].Despawn();

            var droplets = FindObjectsByType<LiquidDroplet>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < droplets.Length; i++) droplets[i].ReturnToPool();

            var bowl = FindFirstObjectByType<MortarBowl>(FindObjectsInactive.Include);
            if (bowl != null) bowl.ClearContents();

            var mortar = FindFirstObjectByType<MortarHandling>(FindObjectsInactive.Include);
            if (mortar != null) mortar.ResetToRest();

            Brew.Bench.Clear();
            Brew.ResetCauldron();

            Setup(Brew, _config);
        }

        private static Color ParseHex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.white;
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;
        }
    }
}
