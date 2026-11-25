using BepInEx;
using BepInEx.Configuration;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static DSP_Mod_Settings.DSP_Mod_Settings_Plugin;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// One installed mod's page: identity, assembly, then every setting the mod
    /// registered in its BepInEx config file, grouped by section.
    ///
    /// Read-only on purpose. Writing another mod's ConfigEntry may not apply live
    /// (most mods read the value once at startup and cache it), so the page
    /// reports what is configured instead of pretending to change it.
    /// </summary>
    internal static class InstalledModsPage
    {
        private const float PageWidth = 760f;
        private const float TitleHeight = 36f;
        private const float RowHeight = 22f;
        private const float SectionHeight = 28f;
        private const float LabelWidth = 280f;
        private const float ValueX = 290f;
        private const float ValueWidth = 470f;
        private const int MaxValueChars = 160;

        public static float Build(RectTransform parent, PluginInfo info)
        {
            if (parent == null || info == null || info.Metadata == null)
            {
                return 0f;
            }

            float y = 0f;

            UiFactory.Label(parent, info.Metadata.Name, 0f, y, PageWidth, 20, true, UiFactory.TextColor);
            y += TitleHeight;

            y = InfoRow(parent, "GUID", info.Metadata.GUID, y);
            y = InfoRow(parent, "Version", info.Metadata.Version != null ? info.Metadata.Version.ToString() : "?", y);

            string location = info.Location;
            y = InfoRow(parent, "Assembly", string.IsNullOrEmpty(location) ? "?" : Path.GetFileName(location), y);
            y += 8f;

            List<KeyValuePair<ConfigDefinition, ConfigEntryBase>> entries = ReadEntries(info);
            if (entries.Count == 0)
            {
                string message = info.Instance == null
                    ? "Settings unavailable: the plugin has no live instance."
                    : "This mod registered no setting in its config file.";
                UiFactory.Label(parent, message, 0f, y, PageWidth, 16, false, UiFactory.MutedColor);
                return y + RowHeight;
            }

            UiFactory.Label(parent, "Settings (" + entries.Count + ")", 0f, y, PageWidth, 18, true, UiFactory.TextColor);
            y += SectionHeight;

            string section = null;
            for (int i = 0; i < entries.Count; i++)
            {
                KeyValuePair<ConfigDefinition, ConfigEntryBase> entry = entries[i];
                string current = entry.Key.Section ?? string.Empty;

                if (!string.Equals(current, section, StringComparison.Ordinal))
                {
                    section = current;
                    UiFactory.Label(parent, section.Length == 0 ? "(no section)" : section, 0f, y, PageWidth, 16, true, UiFactory.TextColor);
                    y += SectionHeight - 4f;
                }

                y = KeyRow(parent, entry.Key.Key, entry.Value, y);
            }

            return y;
        }

        /// <summary>
        /// Copies the plugin's config entries out of the dictionary before
        /// rendering: another mod may still be writing its config, and a
        /// collection-modified exception mid-build would leave a half page.
        /// </summary>
        private static List<KeyValuePair<ConfigDefinition, ConfigEntryBase>> ReadEntries(PluginInfo info)
        {
            List<KeyValuePair<ConfigDefinition, ConfigEntryBase>> entries =
                new List<KeyValuePair<ConfigDefinition, ConfigEntryBase>>();

            ConfigFile config = info.Instance == null ? null : info.Instance.Config;
            if (config == null)
            {
                return entries;
            }

            try
            {
                foreach (KeyValuePair<ConfigDefinition, ConfigEntryBase> pair in config)
                {
                    if (pair.Value != null)
                    {
                        entries.Add(pair);
                    }
                }
            }
            catch (Exception e)
            {
                Log.LogError("[ModSettings] could not read the config of " + info.Metadata.GUID + ": " + e);
                return entries;
            }

            entries.Sort(CompareEntries);
            return entries;
        }

        private static int CompareEntries(
            KeyValuePair<ConfigDefinition, ConfigEntryBase> a,
            KeyValuePair<ConfigDefinition, ConfigEntryBase> b)
        {
            int section = string.Compare(a.Key.Section, b.Key.Section, StringComparison.OrdinalIgnoreCase);
            if (section != 0)
            {
                return section;
            }

            return string.Compare(a.Key.Key, b.Key.Key, StringComparison.OrdinalIgnoreCase);
        }

        private static float InfoRow(RectTransform parent, string label, string value, float y)
        {
            UiFactory.Label(parent, label, 0f, y, LabelWidth, 15, false, UiFactory.MutedColor);
            UiFactory.Label(parent, value ?? string.Empty, ValueX, y, ValueWidth, 15, false, UiFactory.TextColor);
            return y + RowHeight;
        }

        private static float KeyRow(RectTransform parent, string key, ConfigEntryBase entry, float y)
        {
            UiFactory.Label(parent, key, 16f, y, LabelWidth, 15, false, UiFactory.MutedColor);
            UiFactory.Label(parent, FormatValue(entry), ValueX, y, ValueWidth, 15, false, UiFactory.TextColor);
            return y + RowHeight;
        }

        /// <summary>
        /// BepInEx's own TOML serialisation is the canonical rendering for every
        /// setting type (bool, enum, Vector2, Color...), so prefer it and fall
        /// back to BoxedValue only if it throws.
        /// </summary>
        private static string FormatValue(ConfigEntryBase entry)
        {
            string text;
            try
            {
                text = entry.GetSerializedValue();
            }
            catch (Exception)
            {
                object boxed = entry.BoxedValue;
                text = boxed == null ? "null" : boxed.ToString();
            }

            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            text = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (text.Length > MaxValueChars)
            {
                text = text.Substring(0, MaxValueChars) + "…";
            }

            return text;
        }
    }
}