using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// Each row is icon + name + vanilla checkbox; clicking the row toggles it.
    /// A single-id setting uses exclusive checkboxes, a plural/list setting
    /// uses multiple checkboxes. The search field filters names and IDs.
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
        private static readonly List<ItemProto> Items = new List<ItemProto>();
        private static readonly HashSet<int> Selected = new HashSet<int>();
        private static readonly List<Toggle> Toggles = new List<Toggle>();
        private static readonly List<int> ToggleIds = new List<int>();
        private static InputField _idField;
        private static string _filter = string.Empty;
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
            _filter = string.Empty;

            if (selectedIds != null)
            {
                for (int i = 0; i < selectedIds.Length; i++)
                {
                    if (selectedIds[i] > 0)
                    {
                        Selected.Add(selectedIds[i]);
                    }
                }
            }

            ReadItems();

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

            UiFactory.Label(panel, "Search", 16f, 44f, 56f, 16, false, UiFactory.MutedColor);
            InputField searchField = UiFactory.TextField(panel, "search", 76f, 40f, 300f, 28f, string.Empty);

            RectTransform content;
            UiFactory.ScrollView(panel, "list", 16f, 80f, PanelWidth - 32f, 438f, out content);

            UiFactory.Button(panel, "Search", 384f, 40f, 80f, 28f, (UnityAction)delegate
            {
                _filter = searchField.text;
                RebuildList(content);
            });
            UiFactory.Button(panel, "Clear", 470f, 40f, 70f, 28f, (UnityAction)delegate
            {
                searchField.text = string.Empty;
                _filter = string.Empty;
                RebuildList(content);
            });

            searchField.onEndEdit.AddListener((UnityAction<string>)delegate (string text)
            {
                _filter = text;
                RebuildList(content);
            });

            RebuildList(content);

            string idText = !multiSelect && selectedIds != null && selectedIds.Length > 0
                ? selectedIds[0].ToString(CultureInfo.InvariantCulture)
                : string.Empty;

            UiFactory.Label(panel, "ID", 16f, 544f, 28f, 16, false, UiFactory.MutedColor);
            InputField idField = UiFactory.TextField(panel, "id", 48f, 540f, 120f, 28f, idText);
            _idField = idField;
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
            Items.Clear();
            Selected.Clear();
            Toggles.Clear();
            ToggleIds.Clear();
            _idField = null;
            _filter = string.Empty;
            _syncing = false;
        }

        private static void ReadItems()
        {
            Items.Clear();

            try
            {
                ItemProto[] protos = LDB.items != null ? LDB.items.dataArray : null;
                if (protos == null)
                {
                    return;
                }

                for (int i = 0; i < protos.Length; i++)
                {
                    ItemProto proto = protos[i];
                    if (proto != null && proto.ID > 0 && !string.IsNullOrEmpty(proto.name))
                    {
                        Items.Add(proto);
                    }
                }

                Items.Sort(CompareItems);
            }
            catch (Exception e)
            {
                Log.LogWarning("[ModSettings] item list: could not read LDB.items: " + e.Message);
            }
        }

        private static void RebuildList(RectTransform content)
        {
            if (content == null)
            {
                return;
            }

            for (int i = content.childCount - 1; i >= 0; i--)
            {
                Transform child = content.GetChild(i);
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }

            Toggles.Clear();
            ToggleIds.Clear();

            string query = _filter == null ? string.Empty : _filter.Trim();
            float rowY = 4f;
            int count = 0;

            for (int i = 0; i < Items.Count; i++)
            {
                ItemProto proto = Items[i];

                if (query.Length > 0)
                {
                    string idText = proto.ID.ToString(CultureInfo.InvariantCulture);
                    if (proto.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0
                        && idText.IndexOf(query, StringComparison.Ordinal) < 0)
                    {
                        continue;
                    }
                }

                BuildRow(content, proto, rowY);
                rowY += RowHeight;
                count++;
            }

            if (count == 0)
            {
                UiFactory.Label(content, Items.Count == 0
                        ? "Item list unavailable. Type an ID below."
                        : "No item matches this search.",
                    8f, 4f, PanelWidth - 48f, 16, false, UiFactory.MutedColor);
                rowY = 60f;
            }

            content.sizeDelta = new Vector2(0f, Mathf.Max(rowY + 8f, 438f));
        }

        private static void BuildRow(RectTransform content, ItemProto proto, float rowY)
        {
            Toggle toggle = null;

            // Full-row hit area behind the icon/label; the checkbox stays on top.
            UiFactory.InvisibleButton(content, "row", 8f, rowY, PanelWidth - 48f, 40f,
                (UnityAction)delegate
                {
                    if (toggle != null)
                    {
                        toggle.isOn = !toggle.isOn;
                    }
                });

            UiFactory.Icon(content, "icon", 16f, rowY + 6f, IconSize, proto.iconSprite);
            UiFactory.Label(content, proto.name + "  (" + proto.ID + ")",
                56f, rowY + 10f, 600f, 16, false, UiFactory.TextColor);

            bool isOn = Selected.Contains(proto.ID);
            toggle = UiFactory.CheckBox(content, PanelWidth - 84f, rowY + 2f, isOn, null);

            if (toggle != null)
            {
                int id = proto.ID;
                toggle.onValueChanged.AddListener((UnityAction<bool>)delegate (bool on)
                {
                    OnToggle(id, on);
                });

                Toggles.Add(toggle);
                ToggleIds.Add(id);
            }
        }

        private static void OnToggle(int id, bool on)
        {
            if (_syncing)
            {
                return;
            }

            if (_multiSelect)
            {
                if (on)
                {
                    Selected.Add(id);
                }
                else
                {
                    Selected.Remove(id);
                }

                return;
            }

            // Single-id setting: checkboxes behave like radio buttons.
            Selected.Clear();
            if (on)
            {
                Selected.Add(id);

                if (_idField != null)
                {
                    _idField.text = id.ToString(CultureInfo.InvariantCulture);
                }
            }
            else if (_idField != null)
            {
                _idField.text = string.Empty;
            }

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
            List<int> ids = new List<int>(Selected);
            ids.Sort();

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
                Selected.Clear();
                if (parsed > 0)
                {
                    Selected.Add(parsed);
                }
            }
            else if (parsed > 0)
            {
                Selected.Add(parsed);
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
