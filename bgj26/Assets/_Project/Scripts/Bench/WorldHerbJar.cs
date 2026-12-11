using UnityEngine;

namespace BGJ26.Bench
{
    /// <summary>
    /// One herb jar on the table. An infinite source: clicking it while the hand is
    /// empty spawns a leaf that follows the cursor. Clicking it while the hand is busy
    /// does nothing.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class WorldHerbJar : MonoBehaviour
    {
        [SerializeField] private string _herbId;
        [SerializeField] private SpriteRenderer _icon;
        [SerializeField] private HerbLeaf _leafPrefab;
        [SerializeField] private Transform _mouth;

        private Color _color = Color.white;

        /// <summary>Fills in the jar for one herb from the brewing config.</summary>
        public void Bind(string herbId, string displayName, Color color)
        {
            _herbId = herbId;
            _color  = color;
            if (_icon != null) _icon.color = color;
            name = "WorldHerbJar_" + (string.IsNullOrEmpty(displayName) ? herbId : displayName);
        }

        private void OnMouseDown()
        {
            if (BenchHand.PointerOverUi) return;
            if (BenchHand.Instance == null || BenchHand.Instance.State != HandState.Empty) return;
            if (_leafPrefab == null || string.IsNullOrEmpty(_herbId)) return;

            Vector3 spawnAt = _mouth != null ? _mouth.position : transform.position;
            var leaf = Instantiate(_leafPrefab, spawnAt, Quaternion.identity);
            leaf.Initialize(_herbId, _color);

            var follow = leaf.GetComponent<CarriedFollow>();
            if (follow != null)
                BenchHand.Instance.TryClaim(HandState.CarryingLeaf, follow);
        }
    }
}
