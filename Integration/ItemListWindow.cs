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
    /// Rows are grouped by EItemType, with icon + name + vanilla checkbox.
    /// Clicking the row toggles it. The search field filters names live.
    /// </summary>
    internal static class ItemListWindow
    {
        private const float PanelWidth = 760f;
        private const float PanelHeight = 600f;
        private const float RowHeight = 44f;
        private const float HeaderHeight = 28f;
        private const float IconSize = 32f;

        private sealed class RowView
        {
            public ItemProto Proto;
            public RectTransform Rect;
        }

        private sealed class CategoryView
        {
            public string Title;
            public RectTransform Header;
            public readonly List<RowView> Rows = new List<RowView>();
        }

        // Game order, with Unknown ("Other") last.
        private static readonly EItemType[] CategoryOrder =
        {
            EItemType.Resource,
            EItemType.Material,
            EItemType.Component,
            EItemType.Product,
            EItemType.Logistics,
            EItemType.Production,
            EItemType.Decoration,
            EItemType.Turret,
            EItemType.Defense,
            EItemType.DarkFog,
            EItemType.Matrix,
            EItemType.Unknown
        };

        private static GameObject _root;
        private static RectTransform _content;
        private static RectTransform _emptyRow;
        private static Text _emptyText;
        private static bool _multiSelect;
        private static UnityAction<int[]> _onPicked;
        private static readonly List<CategoryView> Categories = new List<CategoryView>();
        private static readonly HashSet<int> Selected = new HashSet<int>();
        private static readonly List<Toggle> Toggles = new List<Toggle>();
        private static readonly List<int> ToggleIds = new List<int>();
        private static InputField _idField;
        private static string _filter = string.Empty;
        private static bool _syncing;
        private static bool _quitting;

        static ItemListWindow()
        {
            Application.quitting += delegate { _quitting = true; };
        }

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
            InputField searchField = UiFactory.TextField(panel, "search", 76f, 40f, 380f, 28f, string.Empty);
            UiFactory.Button(panel, "Clear", 470f, 40f, 70f, 28f, (UnityAction)delegate
            {
                searchField.text = string.Empty;
                ApplyFilter(string.Empty);
            });

            searchField.onValueChanged.AddListener((UnityAction<string>)delegate (string text)
            {
                ApplyFilter(text);
            });

            UiFactory.ScrollView(panel, "list", 16f, 80f, PanelWidth - 32f, 438f, out _content);

            _emptyRow = UiFactory.Panel(_content, "empty", 0f, 0f, PanelWidth - 32f, 24f, false);
            _emptyText = UiFactory.Label(_emptyRow, string.Empty, 8f, 0f, PanelWidth - 48f, 16, false, UiFactory.MutedColor);

            BuildCategories();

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

            ApplyFilter(string.Empty);

            _root = blocker.gameObject;
        }

        public static void Close()
        {
            // During application quit Unity destroys the whole Overlay Canvas.
            // Destroying this large hierarchy from a quit hook can re-enter
            // teardown; just drop our references and let Unity do it.
            if (!_quitting && _root != null)
            {
                UnityEngine.Object.Destroy(_root);
            }

            _root = null;
            _content = null;
            _emptyRow = null;
            _emptyText = null;
            _onPicked = null;
            Categories.Clear();
            Selected.Clear();
            Toggles.Clear();
            ToggleIds.Clear();
            _idField = null;
            _filter = string.Empty;
            _syncing = false;
        }

        /// <summary>Called from the plugin on application quit.</summary>
        internal static void Shutdown()
        {
            _quitting = true;
            Close();
            Log.LogWarning("[ModSettings] shutdown: item selector released");
        }

        private static void BuildCategories()
        {
            Categories.Clear();
            Toggles.Clear();
            ToggleIds.Clear();

            Dictionary<EItemType, List<ItemProto>> groups = new Dictionary<EItemType, List<ItemProto>>();

            try
            {
                ItemProto[] protos = LDB.items != null ? LDB.items.dataArray : null;
                if (protos != null)
                {
                    for (int i = 0; i < protos.Length; i++)
                    {
                        ItemProto proto = protos[i];
                        if (proto == null || proto.ID <= 0 || string.IsNullOrEmpty(proto.name))
                        {
                            continue;
                        }

                        List<ItemProto> group;
                        if (!groups.TryGetValue(proto.Type, out group))
                        {
                            group = new List<ItemProto>();
                            groups[proto.Type] = group;
                        }

                        group.Add(proto);
                    }
                }
            }
            catch (Exception e)
            {
                Log.LogWarning("[ModSettings] item list: could not read LDB.items: " + e.Message);
            }

            for (int i = 0; i < CategoryOrder.Length; i++)
            {
                List<ItemProto> items;
                if (!groups.TryGetValue(CategoryOrder[i], out items) || items.Count == 0)
                {
                    continue;
                }

                items.Sort(CompareItems);

                CategoryView category = new CategoryView();
                category.Title = CategoryName(CategoryOrder[i]);
                Categories.Add(category);

                RectTransform header = UiFactory.Panel(_content, "category", 0f, 0f, PanelWidth - 32f, HeaderHeight, false);
                UiFactory.Label(header, category.Title, 8f, 0f, PanelWidth - 48f, 18, true, UiFactory.TextColor);
                category.Header = header;

                for (int j = 0; j < items.Count; j++)
                {
                    category.Rows.Add(BuildRow(items[j]));
                }
            }
        }

        private static RowView BuildRow(ItemProto proto)
        {
            RowView view = new RowView();
            view.Proto = proto;

            RectTransform row = UiFactory.Panel(_content, "row", 0f, 0f, PanelWidth - 32f, RowHeight, false);
            view.Rect = row;

            Toggle toggle = null;

            UiFactory.InvisibleButton(row, "hit", 0f, 0f, PanelWidth - 32f, 40f,
                (UnityAction)delegate
                {
                    if (toggle != null)
                    {
                        toggle.isOn = !toggle.isOn;
                    }
                });

            UiFactory.Icon(row, "icon", 8f, 6f, IconSize, proto.iconSprite);
            UiFactory.Label(row, proto.name + "  (" + proto.ID + ")",
                48f, 10f, 610f, 16, false, UiFactory.TextColor);

            bool isOn = Selected.Contains(proto.ID);
            toggle = UiFactory.CheckBox(row, PanelWidth - 84f, 2f, isOn, null);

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

            return view;
        }

        private static void ApplyFilter(string text)
        {
            if (_content == null)
            {
                return;
            }

            _filter = text ?? string.Empty;
            string query = _filter.Trim();
            float rowY = 4f;
            int visible = 0;

            for (int c = 0; c < Categories.Count; c++)
            {
                CategoryView category = Categories[c];
                bool headerShown = false;

                for (int r = 0; r < category.Rows.Count; r++)
                {
                    RowView row = category.Rows[r];
                    bool match = query.Length == 0
                        || row.Proto.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

                    row.Rect.gameObject.SetActive(match);
                    if (!match)
                    {
                        continue;
                    }

                    if (!headerShown)
                    {
                        category.Header.gameObject.SetActive(true);
                        category.Header.anchoredPosition = new Vector2(0f, -rowY);
                        rowY += HeaderHeight;
                        headerShown = true;
                    }

                    row.Rect.anchoredPosition = new Vector2(0f, -rowY);
                    rowY += RowHeight;
                    visible++;
                }

                if (!headerShown)
                {
                    category.Header.gameObject.SetActive(false);
                }
            }

            if (_emptyRow != null)
            {
                bool showEmpty = visible == 0;
                _emptyRow.gameObject.SetActive(showEmpty);
                if (showEmpty)
                {
                    _emptyRow.anchoredPosition = new Vector2(0f, -rowY);
                    _emptyText.text = Categories.Count == 0
                        ? "Item list unavailable. Type an ID below."
                        : "No item matches this search.";
                    rowY += 30f;
                }
            }

            _content.sizeDelta = new Vector2(0f, Mathf.Max(rowY + 8f, 438f));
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

        private static string CategoryName(EItemType type)
        {
            return type == EItemType.Unknown ? "Other" : type.ToString();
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
