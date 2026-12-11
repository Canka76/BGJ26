using System.Collections.Generic;

namespace BGJ26.Potion
{
    /// <summary>One herb's worth of material that landed in the alembic.</summary>
    public readonly struct Grain
    {
        public readonly string HerbId;
        public readonly bool   IsGround;
        public readonly float  Portion;

        public Grain(string herbId, bool isGround, float portion)
        {
            HerbId   = herbId;
            IsGround = isGround;
            Portion  = portion;
        }
    }

    /// <summary>
    /// The alembic's grain queue. Physical grinding happens in the world-space mortar;
    /// the bowl is the only truth for ground state, so by the time a leaf reaches the
    /// alembic it is already resolved to whole or ground. First in, first out.
    /// </summary>
    public sealed class BrewBench
    {
        private readonly Queue<Grain> _grains = new Queue<Grain>();

        public int Count => _grains.Count;

        public IReadOnlyCollection<Grain> Grains => _grains;

        public bool AlembicLoaded => Count > 0;

        /// <summary>Queues one grain. False (no-op) when herbId is empty.</summary>
        public bool AddGrain(string herbId, bool isGround, float portion = 1f)
        {
            if (string.IsNullOrEmpty(herbId)) return false;
            _grains.Enqueue(new Grain(herbId, isGround, portion));
            return true;
        }

        /// <summary>Dequeues the oldest grain. False when the alembic is empty.</summary>
        public bool TryTakeGrain(out Grain grain)
        {
            if (_grains.Count == 0)
            {
                grain = default;
                return false;
            }

            grain = _grains.Dequeue();
            return true;
        }

        /// <summary>Empties the queue.</summary>
        public void Clear() => _grains.Clear();
    }
}
