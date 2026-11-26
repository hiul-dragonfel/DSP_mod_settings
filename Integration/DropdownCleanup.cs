using UnityEngine;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// Destroys the vanilla ComboBox popup when its row is destroyed while the
    /// popup is open.
    ///
    /// UIComboBox reparents its dropdown group to the canvas while open and only
    /// restores it on the next Update. A page rebuild (mod switch, tab switch)
    /// destroys the combo first, so the group would otherwise be left behind as
    /// a disabled child of the canvas.
    /// </summary>
    internal sealed class DropdownCleanup : MonoBehaviour
    {
        public RectTransform Group;

        private void OnDestroy()
        {
            if (Group != null && Group.parent != transform)
            {
                Destroy(Group.gameObject);
            }
        }
    }
}
