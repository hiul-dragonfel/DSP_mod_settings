using DSP_Mod_Settings.Integration;
using DSP_Mod_Settings.Utils;
using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static DSP_Mod_Settings.DSP_Mod_Settings_Plugin;

namespace DSP_Mod_Settings.Patches
{
    /// <summary>
    /// Adds an "Installed Mods" tab to the game's own options window.
    ///
    /// The technique is the one GalacticScale 2 uses (Touhma/DSP_Galactic_Scale,
    /// Scripts/Patches/UIOptionWindow and SettingsUI.CreateGalacticScaleSettingsPage):
    /// the game builds its tabs from a naming convention, so a mod clones the last
    /// tab button and a content page, then appends to the window's arrays.
    /// Two invariants come from that code and are kept here:
    ///
    ///  - tabButtons and revertButtons must stay the same length, or
    ///    UIOptionWindow._OnRegEvent throws IndexOutOfRange when the window closes;
    ///  - the cloned page must be the LAST child of "details" so that its sibling
    ///    index matches the index appended to the arrays.
    ///
    /// Unlike GS, indices are never hard-coded: the template is whatever the last
    /// child is, so a game update that renumbers the tabs does not silently attach
    /// us to the wrong page.
    ///
    /// Extracted from DSP_Speed_and_Consumption_Tweaks (Patches/ExtraOptionWindow.cs),
    /// with the tab caption and the page builder replaced by the mod-list ones.
    /// </summary>
    [HarmonyPatch(typeof(UIOptionWindow))]
    internal static class OptionWindowPatch
    {
        private const string TabLinePath = "Top Windows/Option Window/tab-line";
        private const string TabLineFallbackPath = "Option Window/tab-line";
        private const string DetailsPath = "Top Windows/Option Window/details";
        private const string DetailsFallbackPath = "Option Window/details";
        private const string PageName = "content-modsettings";
        private const string TabName = "tab-button-modsettings";
        private const string TabCaption = "Installed Mods";

        private static bool _attempted;
        private static UIOptionWindow _window;
        private static int _tabIndex = -1;
        private static RectTransform _page;
        private static CanvasGroup _pageGroup;

        /// <summary>
        /// The window's page switch does not know about our cloned page, so follow
        /// the index ourselves: visible for ours, hidden for every other tab.
        /// </summary>
        [HarmonyPostfix]
        [HarmonyPatch("SetTabIndex")]
        public static void Postfix_SetTabIndex(int index, bool immediate, UIOptionWindow __instance)
        {
            if (_page == null)
            {
                return;
            }

            bool mine = index == _tabIndex;
            if (_page.gameObject.activeSelf != mine)
            {
                _page.gameObject.SetActive(mine);
            }

            if (mine)
            {
                ForceVisible();
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch("_OnOpen")]
        public static void Postfix_OnOpen(UIOptionWindow __instance)
        {
            if (__instance == null || _attempted)
            {
                return;
            }

            try
            {
                _attempted = true;
                _window = __instance;

                if (GameObject.Find(DetailsPath + "/" + PageName) != null
                    || GameObject.Find(DetailsFallbackPath + "/" + PageName) != null)
                {
                    return;
                }

                Inject(__instance);
            }
            catch (Exception e)
            {
                Log.LogError(e.ToString());
            }
        }

        private static void Inject(UIOptionWindow window)
        {
            Transform tabLine = FindTabLine();
            if (tabLine == null || tabLine.childCount == 0)
            {
                Log.LogWarning("[ModSettings] options tab: tab-line not found, skipping");
                return;
            }

            GameObject detailsObject = FindObject(DetailsPath, DetailsFallbackPath);
            if (detailsObject == null)
            {
                Log.LogWarning("[ModSettings] options tab: details container not found, skipping");
                return;
            }

            Transform details = detailsObject.transform;

            Transform buttonTemplate = tabLine.GetChild(tabLine.childCount - 1);
            RectTransform button = UnityEngine.Object.Instantiate(buttonTemplate, tabLine, false) as RectTransform;
            if (button == null)
            {
                Log.LogWarning("[ModSettings] options tab: could not clone the tab button, skipping");
                return;
            }

            button.name = TabName;
            button.anchoredPosition = new Vector2(button.anchoredPosition.x + 160f, button.anchoredPosition.y);

            // The clone carries a Localizer that would replace our caption with a
            // missing translation key.
            Component localizer = button.GetComponent("Localizer");
            if (localizer != null)
            {
                UnityEngine.Object.Destroy(localizer);
            }

            Text caption = button.GetComponentInChildren<Text>();
            if (caption != null)
            {
                caption.text = TabCaption;
            }

            Button clickable = button.GetComponent<Button>();
            if (clickable == null)
            {
                Log.LogWarning("[ModSettings] options tab: cloned button has no Button component, skipping");
                UnityEngine.Object.Destroy(button.gameObject);
                return;
            }

            clickable.onClick.RemoveAllListeners();

            // The page must be the last child of "details" so its sibling index is
            // the index we append at.
            // Not simply the last page: GalacticScale appends its own page first, so
            // the last child may be another mod's UI. Prefer a page that actually
            // contains a slider, which is also what we need as a theme reference.
            Transform pageTemplate = VanillaPage(details);
            if (pageTemplate == null)
            {
                Log.LogWarning("[ModSettings] options tab: no content page to clone, skipping");
                UnityEngine.Object.Destroy(button.gameObject);
                return;
            }

            RectTransform page = UnityEngine.Object.Instantiate(pageTemplate, details, false) as RectTransform;
            if (page == null)
            {
                Log.LogWarning("[ModSettings] options tab: could not clone the content page, skipping");
                UnityEngine.Object.Destroy(button.gameObject);
                return;
            }

            // Capture the revert button before clearing the page.
            Transform revertButton = page.Find("revert-button");

            page.gameObject.name = PageName;
            page.gameObject.SetActive(true);
            page.SetAsLastSibling();

            // The page still holds the vanilla controls: take their sprites, tints
            // and font now, before clearing it.
            UiFactory.AdoptTheme(page);
            UiProbe.Dump(page, "cloned page (vanilla rows)");

            GameObject tabLineForProbe = FindObject(TabLinePath, TabLineFallbackPath);
            if (tabLineForProbe != null)
            {
                UiProbe.Dump(tabLineForProbe.transform, "tab-line", 3);
            }

            for (int i = page.childCount - 1; i >= 0; i--)
            {
                Transform child = page.GetChild(i);
                if (child == revertButton)
                {
                    continue;
                }

                // Unity defers Destroy to the end of the frame, so a later
                // GetComponentInChildren would still find the vanilla scroll view
                // and build into a container that is about to disappear. Detaching
                // first makes the hierarchy empty synchronously.
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }

            if (revertButton != null)
            {
                revertButton.gameObject.SetActive(false);
            }

            int index = window.tabButtons.Length;
            _tabIndex = index;

            AppendArrayField(window, "tabTweeners", page.GetComponent("Tweener"));
            AppendArrayField(window, "tabButtons", button.GetComponent<UIButton>());
            AppendArrayField(window, "tabTexts", caption);

            if (revertButton != null)
            {
                // Required: tabButtons and revertButtons must stay the same length.
                AppendArrayField(window, "revertButtons", revertButton.GetComponent<UIButton>());
            }

            clickable.onClick.AddListener((UnityAction)SelectTab);

            OptionTabBuilder.Build(page);

            _page = page;

            // The window opens on whatever tab the game (or GalacticScale) selects,
            // so stay hidden until our own tab is picked.
            page.gameObject.SetActive(false);

            Log.LogInfo("[ModSettings] options tab injected at index " + index
                + " (active=" + page.gameObject.activeSelf
                + " children=" + page.childCount
                + " size=" + page.rect.width.ToString("0") + "x" + page.rect.height.ToString("0") + ")");
        }

        private static Transform FindTabLine()
        {
            GameObject found = FindObject(TabLinePath, TabLineFallbackPath);
            return found == null ? null : found.transform;
        }

        private static GameObject FindObject(params string[] paths)
        {
            for (int i = 0; i < paths.Length; i++)
            {
                GameObject found = GameObject.Find(paths[i]);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>
        /// The game's first content page. It is the richest one - dropdowns, a
        /// slider and a checkbox - so it serves both as the clone source and as the
        /// theme reference for every control type the mod renders.
        /// </summary>
        private static Transform VanillaPage(Transform details)
        {
            Transform first = null;
            int firstNumber = int.MaxValue;

            for (int i = 0; i < details.childCount; i++)
            {
                Transform child = details.GetChild(i);
                int number = ContentPageNumber(child.name);
                if (number <= 0)
                {
                    continue;
                }

                if (number < firstNumber)
                {
                    firstNumber = number;
                    first = child;
                }
            }

            return first;
        }

        /// <summary>
        /// Parses "content-3" into 3. Returns 0 for anything else, which is how a
        /// mod's page ("content-gs", "content-modsettings") is skipped.
        /// </summary>
        private static int ContentPageNumber(string name)
        {
            const string prefix = "content-";
            if (name == null || !name.StartsWith(prefix, StringComparison.Ordinal))
            {
                return 0;
            }

            int number;
            return int.TryParse(name.Substring(prefix.Length), out number) ? number : 0;
        }

        /// <summary>
        /// The page's own Tweener animates a CanvasGroup from zero, and a page the
        /// window does not know about is never faded in. Forcing the group keeps
        /// the content visible when our tab is the selected one.
        /// </summary>
        private static void ForceVisible()
        {
            if (_page == null)
            {
                return;
            }

            _page.gameObject.SetActive(true);
            _page.SetAsLastSibling();

            if (_pageGroup == null)
            {
                _pageGroup = _page.gameObject.GetComponent<CanvasGroup>();
                if (_pageGroup == null)
                {
                    _pageGroup = _page.gameObject.AddComponent<CanvasGroup>();
                }
            }

            _pageGroup.alpha = 1f;
            _pageGroup.blocksRaycasts = true;
            _pageGroup.interactable = true;

            if (_page.rect.width < 10f || _page.rect.height < 10f)
            {
                _page.anchorMin = Vector2.zero;
                _page.anchorMax = Vector2.one;
                _page.offsetMin = Vector2.zero;
                _page.offsetMax = Vector2.zero;
            }
        }

        private static void SelectTab()
        {
            if (_window == null || _tabIndex < 0)
            {
                return;
            }

            Log.LogInfo("[ModSettings] options tab: select requested for index " + _tabIndex);

            try
            {
                // SetTabIndex is private in UIOptionWindow; GalacticScale publicizes
                // the assembly, this project does not.
                MethodInfo setTab = AccessTools.Method(typeof(UIOptionWindow), "SetTabIndex", new[] { typeof(int), typeof(bool) });
                if (setTab != null)
                {
                    setTab.Invoke(_window, new object[] { _tabIndex, false });
                }
                else
                {
                    Log.LogWarning("[ModSettings] options tab: SetTabIndex not found; page forced visible only");
                }
            }
            catch (Exception e)
            {
                Log.LogError(e.ToString());
            }
        }

        private static void AppendArrayField(object target, string fieldName, object value)
        {
            if (value == null)
            {
                return;
            }

            FieldInfo field = AccessTools.Field(typeof(UIOptionWindow), fieldName);
            if (field == null)
            {
                return;
            }

            Array current = (Array)field.GetValue(target);
            Type elementType = current.GetType().GetElementType();
            Array grown = Array.CreateInstance(elementType, current.Length + 1);
            Array.Copy(current, grown, current.Length);
            grown.SetValue(value, current.Length);
            field.SetValue(target, grown);
        }
    }
}