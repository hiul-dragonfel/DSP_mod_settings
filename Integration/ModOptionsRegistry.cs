using BepInEx;
using BepInEx.Bootstrap;
using System;
using System.Collections.Generic;
using UnityEngine;
using static DSP_Mod_Settings.DSP_Mod_Settings_Plugin;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// The pages shown in the options window's "Installed Mods" tab, one per mod.
    ///
    /// Extracted from DSP_Speed_and_Consumption_Tweaks (Integration/ModOptionsRegistry.cs),
    /// where the list held a single hard-coded page. Here <see cref="LoadInstalledMods"/>
    /// fills it from BepInEx's plugin table, so the tab really lists what is loaded.
    /// <see cref="Register"/> stays available for a mod that wants a custom page
    /// (render into the given parent and return the vertical space used).
    /// </summary>
    internal static class ModOptionsRegistry
    {
        internal sealed class ModPage
        {
            public string Name;
            public Func<RectTransform, float> Build;
        }

        private static readonly List<ModPage> Pages = new List<ModPage>();

        public static IReadOnlyList<ModPage> All
        {
            get { return Pages; }
        }

        /// <summary>
        /// Rebuilds the page list from the plugins BepInEx has loaded. Our own
        /// plugin is skipped: the tab is about the other mods.
        /// </summary>
        public static int LoadInstalledMods()
        {
            Pages.Clear();

            List<PluginInfo> plugins = new List<PluginInfo>();
            try
            {
                foreach (KeyValuePair<string, PluginInfo> pair in Chainloader.PluginInfos)
                {
                    PluginInfo info = pair.Value;
                    if (info == null || info.Metadata == null)
                    {
                        continue;
                    }

                    if (string.Equals(info.Metadata.GUID, ManifesteInfos.GUID, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    plugins.Add(info);
                }
            }
            catch (Exception e)
            {
                Log.LogError("[ModSettings] could not read the plugin table: " + e);
                return 0;
            }

            plugins.Sort(CompareByName);

            foreach (PluginInfo info in plugins)
            {
                PluginInfo captured = info;
                string name = captured.Metadata.Name;
                if (string.IsNullOrEmpty(name))
                {
                    name = captured.Metadata.GUID;
                }

                Pages.Add(new ModPage
                {
                    Name = name,
                    Build = delegate (RectTransform parent) { return InstalledModsPage.Build(parent, captured); }
                });
            }

            return Pages.Count;
        }

        public static void Register(string name, Func<RectTransform, float> build)
        {
            if (string.IsNullOrEmpty(name) || build == null)
            {
                return;
            }

            Pages.Add(new ModPage { Name = name, Build = build });
        }

        private static int CompareByName(PluginInfo a, PluginInfo b)
        {
            return string.Compare(a.Metadata.Name, b.Metadata.Name, StringComparison.OrdinalIgnoreCase);
        }
    }
}