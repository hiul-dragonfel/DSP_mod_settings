using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// Backup pointer handling for the vanilla item picker's grid.
    ///
    /// The picker detects the hovered cell through a private <c>mouseInBox</c>
    /// flag set by an EventTrigger on its RawImage. When the picker is opened
    /// from another window that flag can stay false, and the picker then closes
    /// on the first click ("grid unresponsive"). This component sets the flag
    /// from real pointer enter/exit events and, if the game's own trigger did
    /// not select anything, selects the cell under the pointer itself.
    /// </summary>
    internal sealed class ItemPickerInput : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler
    {
        private const int ColCount = 14;
        private const int RowCount = 8;
        private const float CellSize = 46f;

        private static FieldInfo _mouseInBox;
        private static FieldInfo _protoArray;

        public UIItemPicker Picker;

        public void OnPointerEnter(PointerEventData eventData)
        {
            SetMouseInBox(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            SetMouseInBox(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            Select(eventData.position);
        }

        /// <summary>
        /// Marks the grid as hovered when it opens under a stationary pointer,
        /// before the first click can be treated as "outside".
        /// </summary>
        public void Prime()
        {
            if (Picker == null || Picker.iconImage == null)
            {
                return;
            }

            Vector2 point;
            if (UIRoot.ScreenPointIntoRect(Input.mousePosition, Picker.iconImage.rectTransform, out point)
                && Picker.iconImage.rectTransform.rect.Contains(point))
            {
                SetMouseInBox(true);
            }
        }

        private void Select(Vector3 screenPosition)
        {
            if (Picker == null || Picker.iconImage == null)
            {
                return;
            }

            // The game's own handler already closed the picker: nothing to do.
            Action<ItemProto> onReturn = Picker.onReturn;
            if (onReturn == null)
            {
                return;
            }

            ItemProto proto = ProtoAt(screenPosition);
            if (proto == null)
            {
                return;
            }

            Picker.onReturn = null;
            Picker._Close();
            onReturn(proto);
        }

        private ItemProto ProtoAt(Vector3 screenPosition)
        {
            Vector2 point;
            if (!UIRoot.ScreenPointIntoRect(screenPosition, Picker.iconImage.rectTransform, out point))
            {
                return null;
            }

            int col = Mathf.FloorToInt(point.x / CellSize);
            int row = Mathf.FloorToInt(-point.y / CellSize);
            if (col < 0 || col >= ColCount || row < 0 || row >= RowCount)
            {
                return null;
            }

            if (_protoArray == null)
            {
                _protoArray = typeof(UIItemPicker).GetField(
                    "protoArray", BindingFlags.Instance | BindingFlags.NonPublic);
            }

            ItemProto[] protos = _protoArray == null ? null : _protoArray.GetValue(Picker) as ItemProto[];
            int index = col + row * ColCount;
            if (protos == null || index < 0 || index >= protos.Length)
            {
                return null;
            }

            return protos[index];
        }

        private void SetMouseInBox(bool value)
        {
            if (Picker == null)
            {
                return;
            }

            if (_mouseInBox == null)
            {
                _mouseInBox = typeof(UIItemPicker).GetField(
                    "mouseInBox", BindingFlags.Instance | BindingFlags.NonPublic);
            }

            if (_mouseInBox != null)
            {
                _mouseInBox.SetValue(Picker, value);
            }
        }
    }
}
