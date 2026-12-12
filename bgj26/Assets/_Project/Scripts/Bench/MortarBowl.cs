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
        [SerializeField] private float _clampMargin = 0.02f;

        private readonly HashSet<HerbLeaf> _contents = new HashSet<HerbLeaf>();

        public IReadOnlyCollection<HerbLeaf> Contents => _contents;

        /// <summary>True while the lid is sealed shut (containment active).</summary>
        public bool LidOpen { get; private set; }

        /// <summary>Opens or seals the mouth. Binary toggle — see plan's lid contingency.</summary>
        public void SetLidOpen(bool open)
        {
            LidOpen = open;
            if (_lid != null) _lid.enabled = !open;
        }

        /// <summary>Forgets every tracked leaf. The bench reset despawns the leaves themselves,
        /// so OnTriggerExit2D will never fire for them.</summary>
        public void ClearContents()
        {
            foreach (var leaf in _contents)
                if (leaf != null) leaf.InMortar = false;
            _contents.Clear();
        }

        private void FixedUpdate()
        {
            if (LidOpen || _interiorTrigger == null) return;

            var box = _interiorTrigger as BoxCollider2D;
            if (box == null) return;

            Transform interiorTx = box.transform;
            Vector2 offset = box.offset;
            Vector2 size = box.size;

            foreach (var leaf in _contents)
            {
                if (!leaf.IsGround) continue;

                var body = leaf.Body;
                Vector2 vel = body.linearVelocity;
                Vector2 pos = ClampToInterior(interiorTx, offset, size, body.position, ref vel, _clampMargin);
                body.position = pos;
                body.linearVelocity = vel;
            }
        }

        /// <summary>
        /// Rotation-correct containment: transforms <paramref name="worldPos"/>/
        /// <paramref name="worldVel"/> into the interior collider's own local
        /// (unrotated, unscaled) space before clamping against its true box
        /// (<paramref name="offset"/>/<paramref name="size"/>, both collider-local),
        /// then transforms the result back out. Using the collider's world-space
        /// axis-aligned <c>bounds</c> instead would grow looser than the box's real
        /// footprint the moment the mortar tilts, letting fragments sit outside the
        /// visible wall while still "contained".
        /// </summary>
        public static Vector2 ClampToInterior(Transform interiorTransform, Vector2 offset, Vector2 size,
            Vector2 worldPos, ref Vector2 worldVel, float margin)
        {
            Vector2 localPos = interiorTransform.InverseTransformPoint(worldPos);
            Vector2 localVel = interiorTransform.InverseTransformDirection(worldVel);

            var localBounds = new Bounds(offset, new Vector3(size.x, size.y, 0f));
            Vector2 clampedLocal = ClampToInterior(localBounds, localPos, ref localVel, margin);

            worldVel = interiorTransform.TransformDirection(localVel);
            return interiorTransform.TransformPoint(clampedLocal);
        }

        /// <summary>
        /// Snaps <paramref name="pos"/> inside <paramref name="interior"/> (shrunk by
        /// <paramref name="margin"/> on every side) and zeroes only the component of
        /// <paramref name="vel"/> pointing further out of whichever bound was crossed.
        /// Pure value-type math; no Unity object access.
        /// </summary>
        public static Vector2 ClampToInterior(Bounds interior, Vector2 pos, ref Vector2 vel, float margin)
        {
            Vector2 min = interior.min + new Vector3(margin, margin, 0f);
            Vector2 max = interior.max - new Vector3(margin, margin, 0f);

            if (pos.x < min.x) { pos.x = min.x; if (vel.x < 0f) vel.x = 0f; }
            else if (pos.x > max.x) { pos.x = max.x; if (vel.x > 0f) vel.x = 0f; }

            if (pos.y < min.y) { pos.y = min.y; if (vel.y < 0f) vel.y = 0f; }
            else if (pos.y > max.y) { pos.y = max.y; if (vel.y > 0f) vel.y = 0f; }

            return pos;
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
