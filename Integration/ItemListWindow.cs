using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static DSP_Mod_Settings.DSP_Mod_Settings_Plugin;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// Modal item selector built by the mod itself.
    ///
    /// The game's UIItemPicker lives under "In Game" and is unavailable while
    /// the options window is open from the main menu; moving or force-opening
    /// it also disturbed the game's shutdown. This window only uses LDB.items
    /// (icons, names and IDs) and a direct ID field, so it works everywhere.
    ///
    /// Each row is icon + name + vanilla checkbox. A single-id setting uses
    /// exclusive checkboxes; a plural/list setting uses multiple checkboxes.
    /// </summary>
    internal static class ItemListWindow
    {
        private const float PanelWidth = 760f;
        private const float PanelHeight = 600f;
        private const float RowHeight = 44f;
        private const float IconSize = 32f;

        private static GameObject _root;
        private static bool _multiSelect;
        private static UnityAction<int[]> _onPicked;
        private static readonly List<Toggle> Toggles = new List<Toggle>();
        private static readonly List<int> ToggleIds = new List<int>();
        private static readonly List<int> ExtraIds = new List<int>();
        private static bool _syncing;

        public static void Open(
            Transform owner, bool multiSelect, int[] selectedIds, UnityAction<int[]> onPicked)
        {
            Close();

            Canvas overlay = UIRoot.instance != null ? UIRoot.instance.overlayCanvas : null;
            Transform parent = overlay != null
                ? overlay.transform
                : (owner != null ? owner.root : null);

            if (parent == null)
            {
                return;
            }

            _multiSelect = multiSelect;
            _onPicked = onPicked;

            HashSet<int> selected = new HashSet<int>();
            if (selectedIds != null)
            {
                for (int i = 0; i < selectedIds.Length; i++)
                {
                    if (selectedIds[i] > 0)
                    {
                        selected.Add(selectedIds[i]);
                    }
                }
            }

            // Preserved on Apply when the id is not present in LDB.items.
            foreach (int id in selected)
            {
                ExtraIds.Add(id);
            }

            RectTransform parentRect = parent as RectTransform;
            float width = parentRect != null && parentRect.rect.width > 10f ? parentRect.rect.width : 1920f;
            float height = parentRect != null && parentRect.rect.height > 10f ? parentRect.rect.height : 1080f;

            RectTransform blocker = UiFactory.Panel(parent, "modsettings-item-list", 0f, 0f, width, height, true);
            if (blocker == null)
            {
                return;
            }

            Image blockerImage = blocker.GetComponent<Image>();
            if (blockerImage != null)
            {
                blockerImage.color = new Color(0f, 0f, 0f, 0.65f);
                blockerImage.raycastTarget = true;
            }

            Button blockButton = blocker.gameObject.AddComponent<Button>();
            blockButton.targetGraphic = blockerImage;
            blockButton.transition = Selectable.Transition.None;
            blockButton.onClick.AddListener((UnityAction)Close);

            float x = (width - PanelWidth) * 0.5f;
            float y = (height - PanelHeight) * 0.5f;
            RectTransform panel = UiFactory.Panel(blocker, "panel", x, y, PanelWidth, PanelHeight, true);
            Image panelImage = panel.GetComponent<Image>();
            if (panelImage != null)
            {
                panelImage.color = new Color(0.05f, 0.07f, 0.09f, 0.98f);
                panelImage.raycastTarget = true;
            }

            UiFactory.Label(panel, multiSelect ? "Select items" : "Select an item",
                16f, 10f, 500f, 20, true, UiFactory.TextColor);
            UiFactory.Button(panel, "X", PanelWidth - 44f, 8f, 28f, 28f, (UnityAction)Close);

            RectTransform content;
            UiFactory.ScrollView(panel, "list", 16f, 48f, PanelWidth - 32f, 478f, out content);

            float rowY = 4f;
            int count = 0;

            try
            {
                ItemProto[] protos = LDB.items != null ? LDB.items.dataArray : null;
                if (protos != null)
                {
                    List<ItemProto> items = new List<ItemProto>();
                    for (int i = 0; i < protos.Length; i++)
                    {
                        ItemProto proto = protos[i];
                        if (proto != null && proto.ID > 0 && !string.IsNullOrEmpty(proto.name))
                        {
                            items.Add(proto);
                        }
                    }

                    items.Sort(CompareItems);

                    for (int i = 0; i < items.Count; i++)
                    {
                        ItemProto captured = items[i];
                        bool isOn = selected.Contains(captured.ID);

                        UiFactory.Icon(content, "icon", 8f, rowY + 6f, IconSize, captured.iconSprite);
                        UiFactory.Label(content, captured.name + "  (" + captured.ID + ")",
                            48f, rowY + 10f, 610f, 16, false, UiFactory.TextColor);

                        Toggle toggle = UiFactory.CheckBox(content,
                            PanelWidth - 84f, rowY + 2f, isOn, null);

                        if (toggle != null)
                        {
                            int id = captured.ID;
                            toggle.onValueChanged.AddListener((UnityAction<bool>)delegate (bool on)
                            {
                                OnToggle(id, on);
                            });

                            Toggles.Add(toggle);
                            ToggleIds.Add(id);

                            if (isOn)
                            {
                                ExtraIds.Remove(id);
                            }
                        }

                        rowY += RowHeight;
                        count++;
                    }
                }
            }
            catch (Exception e)
            {
                Log.LogWarning("[ModSettings] item list: could not read LDB.items: " + e.Message);
            }

            if (count == 0)
            {
                UiFactory.Label(content, "Item list unavailable. Type an ID below.",
                    8f, 4f, PanelWidth - 48f, 16, false, UiFactory.MutedColor);
                rowY = 60f;
            }

            content.sizeDelta = new Vector2(0f, Mathf.Max(rowY + 8f, 478f));

            string idText = !multiSelect && selectedIds != null && selectedIds.Length > 0
                ? selectedIds[0].ToString()
                : string.Empty;

            UiFactory.Label(panel, "ID", 16f, 544f, 28f, 16, false, UiFactory.MutedColor);
            InputField idField = UiFactory.TextField(panel, "id", 48f, 540f, 120f, 28f, idText);
            UiFactory.Button(panel, "Use ID", 180f, 540f, 90f, 28f, (UnityAction)delegate
            {
                UseId(idField);
            });
            UiFactory.Button(panel, "Apply", 560f, 540f, 88f, 28f, (UnityAction)Apply);
            UiFactory.Button(panel, "Cancel", 656f, 540f, 88f, 28f, (UnityAction)Close);

            ItemListWatcher watcher = blocker.gameObject.AddComponent<ItemListWatcher>();
            watcher.SetOwner(FindOwnerPage(owner));

            _root = blocker.gameObject;
        }

        public static void Close()
        {
            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root);
            }

            _root = null;
            _onPicked = null;
            Toggles.Clear();
            ToggleIds.Clear();
            ExtraIds.Clear();
            _syncing = false;
        }

        private static void OnToggle(int id, bool on)
        {
            if (_syncing || _multiSelect || !on)
            {
                return;
            }

            // Single-id setting: checkboxes behave like radio buttons.
            _syncing = true;
            for (int i = 0; i < Toggles.Count; i++)
            {
                Toggle toggle = Toggles[i];
                if (toggle != null && ToggleIds[i] != id && toggle.isOn)
                {
                    toggle.isOn = false;
                }
            }

            _syncing = false;
        }

        private static void Apply()
        {
            List<int> ids = new List<int>();

            for (int i = 0; i < Toggles.Count; i++)
            {
                if (Toggles[i] != null && Toggles[i].isOn)
                {
                    ids.Add(ToggleIds[i]);
                }
            }

            for (int i = 0; i < ExtraIds.Count; i++)
            {
                if (!ids.Contains(ExtraIds[i]))
                {
                    ids.Add(ExtraIds[i]);
                }
            }

            if (!_multiSelect && ids.Count > 1)
            {
                ids.RemoveRange(1, ids.Count - 1);
            }

            UnityAction<int[]> callback = _onPicked;
            int[] result = ids.ToArray();

            Close();

            if (callback != null)
            {
                callback(result);
            }
        }

        private static void UseId(InputField field)
        {
            int parsed;
            if (field == null || !int.TryParse(field.text, out parsed))
            {
                return;
            }

            if (!_multiSelect)
            {
                UnityAction<int[]> callback = _onPicked;
                Close();
                if (callback != null)
                {
                    callback(new int[] { parsed });
                }

                return;
            }

            int index = ToggleIds.IndexOf(parsed);
            if (index >= 0)
            {
                if (Toggles[index] != null)
                {
                    Toggles[index].isOn = true;
                }
            }
            else if (parsed > 0 && !ExtraIds.Contains(parsed))
            {
                ExtraIds.Add(parsed);
            }

            Apply();
        }

        private static Transform FindOwnerPage(Transform owner)
        {
            Transform page = owner;
            while (page != null && !page.name.StartsWith("content-", StringComparison.Ordinal))
            {
                page = page.parent;
            }

            if (page == null && owner != null)
            {
                UIOptionWindow window = owner.GetComponentInParent<UIOptionWindow>(true);
                if (window != null)
                {
                    page = window.transform;
                }
            }

            return page;
        }

        private static int CompareItems(ItemProto a, ItemProto b)
        {
            return string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Closes the selector when its options page is hidden or destroyed.</summary>
    internal sealed class ItemListWatcher : MonoBehaviour
    {
        public Transform Owner;
        private bool _hasOwner;

        public void SetOwner(Transform owner)
        {
            Owner = owner;
            _hasOwner = owner != null;
        }

        private void Update()
        {
            if (_hasOwner && (Owner == null || !Owner.gameObject.activeInHierarchy))
            {
                ItemListWindow.Close();
            }
        }
    }
}
