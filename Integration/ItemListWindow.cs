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
    /// (names and IDs) and a direct ID field, so it works everywhere.
    /// </summary>
    internal static class ItemListWindow
    {
        private const float PanelWidth = 760f;
        private const float PanelHeight = 600f;

        private static GameObject _root;

        public static void Open(Transform owner, int selectedId, UnityAction<int> onPicked)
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

            UiFactory.Label(panel, "Select an item", 16f, 10f, 500f, 20, true, UiFactory.TextColor);
            UiFactory.Button(panel, "X", PanelWidth - 44f, 8f, 28f, 28f, (UnityAction)Close);

            RectTransform content;
            UiFactory.ScrollView(panel, "list", 16f, 48f, PanelWidth - 32f, 470f, out content);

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
                        UiFactory.Button(content, captured.name + "  (" + captured.ID + ")",
                            8f, rowY, PanelWidth - 48f, 26f,
                            (UnityAction)delegate { Select(captured.ID, onPicked); },
                            captured.ID == selectedId);
                        rowY += 28f;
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

            content.sizeDelta = new Vector2(0f, Mathf.Max(rowY + 8f, 470f));

            UiFactory.Label(panel, "ID", 16f, 528f, 28f, 16, false, UiFactory.MutedColor);
            InputField idField = UiFactory.TextField(panel, "id", 48f, 524f, 120f, 28f,
                selectedId.ToString());
            UiFactory.Button(panel, "Use ID", 180f, 524f, 90f, 28f, (UnityAction)delegate
            {
                int parsed;
                if (int.TryParse(idField.text, out parsed))
                {
                    Select(parsed, onPicked);
                }
            });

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
        }

        private static void Select(int id, UnityAction<int> onPicked)
        {
            Close();

            if (onPicked != null)
            {
                onPicked(id);
            }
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
