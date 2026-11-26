using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// The page of a mod that used the explicit registration API: a strip of tab
    /// buttons, then the selected tab's groups rendered below it.
    ///
    /// The vertical-space contract is the same as <see cref="InstalledModsPage"/>:
    /// <see cref="Build"/> returns the pixels used, and a later tab click reflows
    /// the scroll content to exactly what OptionTabBuilder.Select would have set.
    /// </summary>
    internal static class RegisteredPage
    {
        private const float TabHeight = 30f;
        private const float TabGap = 6f;
        private const float TabRowHeight = 36f;
        private const float AreaGap = 6f;
        private const float GroupGap = 18f;
        private const float GroupTitleHeight = 24f;
        private const float MinSurface = 100f;
        private const float MessageRowHeight = 22f;

        private static RectTransform _content;
        private static RectTransform _area;
        private static RegistrationRegistry.RegisteredMod _mod;
        private static List<RegistrationRegistry.RegisteredTab> _tabs;
        private static Button[] _buttons;
        private static int _active;
        private static float _areaTop;
        private static float _areaHeight;

        public static float Build(RectTransform parent, RegistrationRegistry.RegisteredMod mod, float y)
        {
            _content = parent;
            _area = null;
            _mod = mod;
            _tabs = mod == null
                ? new List<RegistrationRegistry.RegisteredTab>()
                : new List<RegistrationRegistry.RegisteredTab>(mod.Tabs);
            _buttons = new Button[0];
            _active = -1;
            _areaTop = 0f;
            _areaHeight = 0f;

            if (parent == null)
            {
                return y;
            }

            if (_tabs.Count == 0)
            {
                UiFactory.Label(parent, "This mod registers no tab.", 0f, y,
                    InstalledModsPage.PageWidth, 16, false, UiFactory.MutedColor);
                return y + InstalledModsPage.RowHeight;
            }

            int rows = CountRows();
            _buttons = new Button[_tabs.Count];

            float x = 0f;
            int row = 0;
            for (int i = 0; i < _tabs.Count; i++)
            {
                RegistrationRegistry.RegisteredTab tab = _tabs[i];
                float width = TabWidth(tab.Title);
                if (x > 0f && x + width > InstalledModsPage.PageWidth)
                {
                    x = 0f;
                    row++;
                }

                int index = i;
                RegistrationRegistry.RegisteredMod owner = mod;
                Button button = UiFactory.Button(parent, tab.Title, x, y + row * TabRowHeight, width, TabHeight,
                    (UnityAction)delegate { ShowTab(index, owner); });

                _buttons[i] = button;
                x += width + TabGap;
            }

            _areaTop = y + rows * TabRowHeight + AreaGap;

            // Pure layout parent: no background, only a rect the groups sit in.
            _area = UiFactory.Panel(parent, "tab-groups", 0f, _areaTop, InstalledModsPage.PageWidth, 0f, false);

            ShowTab(0, mod);

            return _areaTop + _areaHeight;
        }

        /// <summary>
        /// Swaps the group area for another tab. Called from a button click and
        /// once at build time. Bails out when the page has been destroyed or
        /// replaced since the button was created.
        /// </summary>
        private static void ShowTab(int index, RegistrationRegistry.RegisteredMod owner)
        {
            if (_area == null)
            {
                return;
            }

            if (_mod == null || !ReferenceEquals(_mod, owner))
            {
                return;
            }

            if (_tabs == null || index < 0 || index >= _tabs.Count)
            {
                return;
            }

            // Detach before destroying: Unity defers Destroy to the end of the
            // frame, so a container emptied any other way still reports children.
            for (int i = _area.childCount - 1; i >= 0; i--)
            {
                Transform child = _area.GetChild(i);
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }

            float height = RenderGroups(_area, _tabs[index]);
            _areaHeight = height;
            _area.sizeDelta = new Vector2(InstalledModsPage.PageWidth, height);
            _active = index;

            if (_content != null)
            {
                float surface = Mathf.Max(_areaTop + height + OptionTabBuilder.Padding * 2f, MinSurface);
                _content.sizeDelta = new Vector2(0f, surface);
            }

            for (int i = 0; i < _buttons.Length; i++)
            {
                Button button = _buttons[i];
                if (button == null)
                {
                    continue;
                }

                Image background = button.targetGraphic as Image;
                if (background != null)
                {
                    background.color = i == _active ? UiFactory.ButtonActiveColor : UiFactory.ButtonColor;
                }
            }
        }

        private static float RenderGroups(RectTransform parent, RegistrationRegistry.RegisteredTab tab)
        {
            List<RegistrationRegistry.RegisteredGroup> groups = tab == null
                ? new List<RegistrationRegistry.RegisteredGroup>()
                : new List<RegistrationRegistry.RegisteredGroup>(tab.Groups);

            if (groups.Count == 0)
            {
                UiFactory.Label(parent, "This tab has no group.", 0f, 0f,
                    InstalledModsPage.PageWidth, 16, false, UiFactory.MutedColor);
                return MessageRowHeight;
            }

            float y = 0f;
            for (int i = 0; i < groups.Count; i++)
            {
                if (i > 0)
                {
                    y += GroupGap;
                }

                RegistrationRegistry.RegisteredGroup group = groups[i];
                UiFactory.Label(parent, group.Title, 0f, y, InstalledModsPage.PageWidth, 18, true, UiFactory.TextColor);
                y += GroupTitleHeight;

                List<RegistrationRegistry.RegisteredOption> options =
                    new List<RegistrationRegistry.RegisteredOption>(group.Options);

                for (int j = 0; j < options.Count; j++)
                {
                    // Row returns the absolute y it consumed; assign it, do not
                    // add it, or the gap between rows grows with every row.
                    y = TypedRows.Row(parent, options[j], y);
                }
            }

            return y;
        }

        private static int CountRows()
        {
            int rows = 1;
            float x = 0f;

            for (int i = 0; i < _tabs.Count; i++)
            {
                float width = TabWidth(_tabs[i].Title);
                if (x > 0f && x + width > InstalledModsPage.PageWidth)
                {
                    rows++;
                    x = 0f;
                }

                x += width + TabGap;
            }

            return rows;
        }

        private static float TabWidth(string title)
        {
            int length = title == null ? 0 : title.Length;
            return Mathf.Clamp(28f + length * 8f, 90f, 200f);
        }
    }
}
