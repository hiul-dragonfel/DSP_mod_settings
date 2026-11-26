using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static DSP_Mod_Settings.DSP_Mod_Settings_Plugin;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// Shell of the options window's "Installed Mods" tab: a column of mod names
    /// on the left, the selected mod's page scrolling on the right.
    ///
    /// The page is emptied by the caller before this runs (detaching before
    /// destroying, because Unity defers Destroy to the end of the frame). From
    /// there everything is constructed — no vanilla widget is reused except the
    /// font.
    ///
    /// Extracted from DSP_Speed_and_Consumption_Tweaks (Integration/OptionTabBuilder.cs).
    /// The only behavioural change: the registry is filled from the loaded
    /// BepInEx plugins instead of a hard-coded single page.
    /// </summary>
    internal static class OptionTabBuilder
    {
        private const float LeftWidth = 290f;
        private const float Gutter = 18f;
        private const float Top = 8f;
        private const float NavRowHeight = 32f;
        private const float NavRowGap = 4f;
        // Reused by the registered page to reflow the scroll content after a
        // tab click, so both paths share one padding.
        internal const float Padding = 8f;
        // One fixed line above the scroll view: the .cfg is written at once, but
        // most mods only read it at startup.
        private const float BannerHeight = 26f;
        private const string BannerText = "Changes are saved to the .cfg files - restart the game to apply them.";

        private static readonly Color BannerColor = new Color(1f, 0.80f, 0.42f, 1f);

        private static RectTransform _scrollContent;
        private static RectTransform _navPanel;
        private static readonly Dictionary<ModOptionsRegistry.ModPage, Button> NavButtons =
            new Dictionary<ModOptionsRegistry.ModPage, Button>();

        public static void Build(RectTransform page)
        {
            if (page == null)
            {
                return;
            }

            UiFactory.AdoptFontFrom(page);

            if (!UiFactory.IsReady)
            {
                Log.LogError("[ModSettings] options tab: no font available, page left empty");
                return;
            }

            float height = page.rect.height;
            if (height < 100f)
            {
                height = 900f;
            }

            float width = page.rect.width;
            if (width < LeftWidth + Gutter + 200f)
            {
                width = 1200f;
            }

            int count = ModOptionsRegistry.LoadInstalledMods();

            NavButtons.Clear();

            _navPanel = UiFactory.Panel(page, "modsettings-nav", 0f, Top, LeftWidth, height - Top * 2f, true);

            float scrollWidth = width - LeftWidth - Gutter - Top;
            float scrollTop = Top + BannerHeight;
            UiFactory.Label(page, BannerText, LeftWidth + Gutter, Top - 2f, scrollWidth, 15, false, BannerColor);
            UiFactory.ScrollView(page, "modsettings-scroll", LeftWidth + Gutter, scrollTop, scrollWidth, height - scrollTop - Top, out _scrollContent);

            float y = Padding;
            foreach (ModOptionsRegistry.ModPage mod in ModOptionsRegistry.All)
            {
                ModOptionsRegistry.ModPage pageDef = mod;
                Button button = UiFactory.Button(_navPanel, pageDef.Name, Padding, y, LeftWidth - Padding * 2f, NavRowHeight - 4f,
                    (UnityAction)delegate { Select(pageDef); });

                if (button != null)
                {
                    NavButtons[pageDef] = button;
                }

                y += NavRowHeight + NavRowGap;
            }

            Log.LogInfo("[ModSettings] options tab: " + count
                + " mod page(s), nav " + LeftWidth.ToString("0") + "px, scroll " + scrollWidth.ToString("0")
                + "x" + (height - Top * 2f).ToString("0") + "px");

            if (count > 0)
            {
                Select(ModOptionsRegistry.All[0]);
            }
            else
            {
                UiFactory.Label(_scrollContent, "No other mod was loaded by BepInEx.", 8f, 8f, scrollWidth - 16f, 16, false, UiFactory.MutedColor);
                _scrollContent.sizeDelta = new Vector2(0f, 60f);
            }
        }

        private static void Select(ModOptionsRegistry.ModPage mod)
        {
            if (mod == null || _scrollContent == null)
            {
                return;
            }

            // A modal item selector belongs to the page being replaced.
            ItemListWindow.Close();

            for (int i = _scrollContent.childCount - 1; i >= 0; i--)
            {
                Transform child = _scrollContent.GetChild(i);
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }

            Highlight(mod);

            float used = 0f;
            try
            {
                used = mod.Build(_scrollContent);
            }
            catch (Exception e)
            {
                Log.LogError(e.ToString());
            }

            _scrollContent.sizeDelta = new Vector2(0f, Math.Max(used + Padding * 2f, 100f));

            Log.LogInfo("[ModSettings] options tab: page '" + mod.Name + "' used " + used.ToString("0")
                + "px (scroll content " + _scrollContent.sizeDelta.y.ToString("0") + "px)");
        }

        private static void Highlight(ModOptionsRegistry.ModPage selected)
        {
            foreach (KeyValuePair<ModOptionsRegistry.ModPage, Button> pair in NavButtons)
            {
                if (pair.Value == null)
                {
                    continue;
                }

                Image background = pair.Value.targetGraphic as Image;
                if (background != null)
                {
                    background.color = pair.Key == selected
                        ? UiFactory.ButtonActiveColor
                        : UiFactory.ButtonColor;
                }
            }
        }
    }
}