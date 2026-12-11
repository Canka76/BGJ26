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

        public BrewController Brew { get; private set; }

        /// <summary>Binds the four world jars (and the alembic) from the brew config.</summary>
        public void Setup(BrewController brew, BrewConfig config)
        {
            Brew = brew;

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

        private static Color ParseHex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.white;
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;
        }
    }
}
