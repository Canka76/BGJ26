using BGJ26.Audio;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BGJ26.Bench
{
    /// <summary>What the player's single hand is doing right now. Mutually exclusive —
    /// only one of carry/pestle/mortar can be held at a time.</summary>
    public enum HandState
    {
        Empty,
        CarryingLeaf,
        HoldingPestle,
        HoldingMortar
    }

    /// <summary>
    /// One hand per scene. Owns the claim/release protocol every grabbable bench object
    /// uses, so a jar click while the pestle is held (or vice versa) is simply refused.
    /// Clicks that land on UI (the radar, the debug row) never reach the bench.
    /// </summary>
    public sealed class BenchHand : MonoBehaviour
    {
        public static BenchHand Instance { get; private set; }

        public HandState State { get; private set; } = HandState.Empty;
        public IBenchGrabbable Current { get; private set; }

        [SerializeField] private Camera _camera;

        private void Awake()
        {
            Instance = this;
            InputLocked = false;
            if (_camera == null) _camera = Camera.main;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>World position of the cursor on the bench's z-plane (z = 0 locally).</summary>
        public Vector2 CursorWorld
        {
            get
            {
                if (_camera == null) return Vector2.zero;
                Vector3 screen = Input.mousePosition;
                screen.z = -_camera.transform.position.z;
                return _camera.ScreenToWorldPoint(screen);
            }
        }

        /// <summary>True when the pointer is over a UI element (radar, debug row, …).</summary>
        public static bool PointerOverUi =>
            EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        /// <summary>Set while a modal menu owns the screen; every bench interaction is refused.</summary>
        public static bool InputLocked { get; set; }

        /// <summary>True when bench clicks must be ignored: pointer over UI, or a menu is open.</summary>
        public static bool Blocked => InputLocked || PointerOverUi;

        /// <summary>
        /// Attempts to claim the hand for the given state/target. Fails when the hand is
        /// already busy, or the pointer is over UI.
        /// </summary>
        public bool TryClaim(HandState state, IBenchGrabbable target)
        {
            if (State != HandState.Empty) return false;
            if (Blocked) return false;

            State = state;
            Current = target;
            target.OnGrabbed();
            ShopAudio.PlayEffect("Item.select");
            return true;
        }

        /// <summary>Releases the hand, whoever is holding it.</summary>
        public void Release()
        {
            var target = Current;
            State = HandState.Empty;
            Current = null;
            target?.OnReleased();
        }
    }
}
