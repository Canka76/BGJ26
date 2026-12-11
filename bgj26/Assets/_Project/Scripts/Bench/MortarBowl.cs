using System.Collections.Generic;
using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// The mortar's sealed interior. A trigger covering the bowl tracks which leaves are
    /// resting inside (flips HerbLeaf.InMortar); a separate lid collider blocks the mouth
    /// so hammering can never fling a leaf out. The lid only opens once MortarHandling
    /// tilts the bowl past its opening threshold.
    /// </summary>
    public sealed class MortarBowl : MonoBehaviour
    {
        [SerializeField] private Collider2D _interiorTrigger;
        [SerializeField] private Collider2D _lid;

        private readonly HashSet<HerbLeaf> _contents = new HashSet<HerbLeaf>();

        public IReadOnlyCollection<HerbLeaf> Contents => _contents;

        /// <summary>Opens or seals the mouth. Binary toggle — see plan's lid contingency.</summary>
        public void SetLidOpen(bool open)
        {
            if (_lid != null) _lid.enabled = !open;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var leaf = other.GetComponent<HerbLeaf>();
            if (leaf == null) return;
            leaf.InMortar = true;
            _contents.Add(leaf);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            var leaf = other.GetComponent<HerbLeaf>();
            if (leaf == null) return;
            leaf.InMortar = false;
            _contents.Remove(leaf);
        }
    }
}
