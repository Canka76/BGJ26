using UnityEngine;
using BGJ26.Potion;

namespace BGJ26.Bench
{
    /// <summary>
    /// The alembic funnel. Accepts any leaf that touches its mouth, ground or not —
    /// grinding is optional, not gating (see plan §context).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class AlembicIntake : MonoBehaviour
    {
        [SerializeField] private ParticleSystem _puff;

        private BrewController _brew;

        public void Bind(BrewController brew) => _brew = brew;

        private void OnTriggerEnter2D(Collider2D other)
        {
            var leaf = other.GetComponent<HerbLeaf>();
            if (leaf == null || _brew == null) return;

            _brew.AddToAlembic(leaf.HerbId, leaf.IsGround, leaf.Portion);
            if (_puff != null) _puff.Play();
            leaf.Despawn();
        }
    }
}
