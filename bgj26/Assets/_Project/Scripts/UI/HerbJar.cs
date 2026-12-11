using UnityEngine;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// One draggable herb jar on the bench. Put this on the root of the herb jar prefab
    /// and wire its three parts in the inspector; BrewView only ever calls Bind.
    /// </summary>
    public sealed class HerbJar : MonoBehaviour
    {
        [Tooltip("Image tinted with the herb colour. Must have Raycast Target on.")]
        [SerializeField] private Image _icon;

        [Tooltip("Label showing the herb name. Should have Raycast Target off.")]
        [SerializeField] private Text _label;

        [Tooltip("DragSource on this prefab; BrewView listens to its Dropped event.")]
        [SerializeField] private DragSource _source;

        /// <summary>The drag source the view subscribes to. Null when the prefab is misconfigured.</summary>
        public DragSource Source => _source;

        /// <summary>Fills in the jar for one herb from the brewing config.</summary>
        public void Bind(string herbId, string displayName, Color color)
        {
            if (_icon   != null) _icon.color = color;
            if (_label  != null) _label.text = displayName;
            if (_source != null) _source.Payload = herbId;

            name = "HerbJar_" + herbId;
        }
    }
}
