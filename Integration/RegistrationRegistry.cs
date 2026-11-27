using System;
using System.Collections.Generic;
using static DSP_Mod_Settings.DSP_Mod_Settings_Plugin;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// Storage for the explicit registrations made through
    /// <see cref="ModSettingsApi"/>. Keyed by plugin GUID, sorted at insert time
    /// by (order, registration sequence) so rendering never sorts.
    ///
    /// Registration happens once at Awake on the main thread and rendering also
    /// happens on the main thread, so no locking is used. Every renderer copies
    /// the list it walks before iterating, the same defensive pattern
    /// <see cref="InstalledModsPage"/> uses for config entries.
    ///
    /// No registry method throws: a broken registration or foreign delegate is
    /// logged and skipped, never allowed to abort a page build.
    /// </summary>
    internal static class RegistrationRegistry
    {
        internal enum OptionKind
        {
            Int,
            Float,
            IntRange,
            FloatRange,
            Text,
            Selection,
            Key,
            KeyCombination
        }

        internal sealed class RegisteredOption
        {
            public OptionKind Kind;
            public string Label;
            public int Sequence;

            // Set by the API when changing this value needs a game restart.
            // Rendering shows a hint on the row; nothing is enforced here.
            public bool RequiresRestart;

            // Numeric kinds. Int kinds are wrapped so writing 3.6 stores 4.
            public Func<float> GetNumber;
            public Action<float> SetNumber;
            public float Min = float.NegativeInfinity;
            public float Max = float.PositiveInfinity;
            public bool Whole;

            // Text-like kinds, including key and keyCombination.
            public Func<string> GetText;
            public Action<string> SetText;
            public string[] Options;

            /// <summary>
            /// The only place a foreign numeric getter runs. A throwing mod
            /// cannot abort the page build; the caller sees false and uses its
            /// own fallback.
            /// </summary>
            public bool TryReadNumber(out float value)
            {
                value = 0f;

                Func<float> read = GetNumber;
                if (read == null)
                {
                    return false;
                }

                try
                {
                    value = read();
                    return true;
                }
                catch (Exception e)
                {
                    Warn("could not read '" + Label + "': " + e.Message);
                    return false;
                }
            }

            /// <summary>The only place a foreign text getter runs.</summary>
            public bool TryReadText(out string value)
            {
                value = null;

                Func<string> read = GetText;
                if (read == null)
                {
                    return false;
                }

                try
                {
                    value = read();
                    return true;
                }
                catch (Exception e)
                {
                    Warn("could not read '" + Label + "': " + e.Message);
                    return false;
                }
            }

            /// <summary>The only place a foreign numeric setter runs.</summary>
            public bool TryWriteNumber(float value)
            {
                Action<float> write = SetNumber;
                if (write == null)
                {
                    return false;
                }

                try
                {
                    write(value);
                    return true;
                }
                catch (Exception e)
                {
                    Warn("could not write '" + Label + "': " + e.Message);
                    return false;
                }
            }

            /// <summary>The only place a foreign text setter runs.</summary>
            public bool TryWriteText(string value)
            {
                Action<string> write = SetText;
                if (write == null)
                {
                    return false;
                }

                try
                {
                    write(value);
                    return true;
                }
                catch (Exception e)
                {
                    Warn("could not write '" + Label + "': " + e.Message);
                    return false;
                }
            }
        }

        internal sealed class RegisteredGroup
        {
            public string Title;
            public int Order;
            public int Sequence;
            public readonly List<RegisteredOption> Options = new List<RegisteredOption>();

            public RegisteredOption Find(string label)
            {
                for (int i = 0; i < Options.Count; i++)
                {
                    if (string.Equals(Options[i].Label, label, StringComparison.OrdinalIgnoreCase))
                    {
                        return Options[i];
                    }
                }

                return null;
            }
        }

        internal sealed class RegisteredTab
        {
            public string Title;
            public int Order;
            public int Sequence;
            public readonly List<RegisteredGroup> Groups = new List<RegisteredGroup>();

            public RegisteredGroup Find(string title)
            {
                for (int i = 0; i < Groups.Count; i++)
                {
                    if (string.Equals(Groups[i].Title, title, StringComparison.OrdinalIgnoreCase))
                    {
                        return Groups[i];
                    }
                }

                return null;
            }
        }

        internal sealed class RegisteredMod
        {
            public string Guid;
            public readonly List<RegisteredTab> Tabs = new List<RegisteredTab>();

            public RegisteredTab Find(string title)
            {
                for (int i = 0; i < Tabs.Count; i++)
                {
                    if (string.Equals(Tabs[i].Title, title, StringComparison.OrdinalIgnoreCase))
                    {
                        return Tabs[i];
                    }
                }

                return null;
            }
        }

        private static readonly Dictionary<string, RegisteredMod> Mods =
            new Dictionary<string, RegisteredMod>(StringComparer.Ordinal);

        private static int _sequence;

        /// <summary>
        /// Returns the tab with this title for the GUID, creating it on first
        /// call. The same-title reuse is what makes a repeated Awake
        /// idempotent.
        /// </summary>
        public static RegisteredTab GetOrCreateTab(string guid, string title, int order)
        {
            if (string.IsNullOrEmpty(guid) || string.IsNullOrEmpty(title))
            {
                return null;
            }

            try
            {
                RegisteredMod mod;
                if (!Mods.TryGetValue(guid, out mod))
                {
                    mod = new RegisteredMod();
                    mod.Guid = guid;
                    Mods[guid] = mod;
                }

                RegisteredTab existing = mod.Find(title);
                if (existing != null)
                {
                    return existing;
                }

                RegisteredTab tab = new RegisteredTab();
                tab.Title = title;
                tab.Order = order;
                tab.Sequence = _sequence++;
                mod.Tabs.Add(tab);
                mod.Tabs.Sort(CompareTabs);
                return tab;
            }
            catch (Exception e)
            {
                Warn("could not register tab '" + title + "': " + e.Message);
                return null;
            }
        }

        public static RegisteredGroup GetOrCreateGroup(RegisteredTab tab, string title, int order)
        {
            if (tab == null || string.IsNullOrEmpty(title))
            {
                return null;
            }

            try
            {
                RegisteredGroup existing = tab.Find(title);
                if (existing != null)
                {
                    return existing;
                }

                RegisteredGroup group = new RegisteredGroup();
                group.Title = title;
                group.Order = order;
                group.Sequence = _sequence++;
                tab.Groups.Add(group);
                tab.Groups.Sort(CompareGroups);
                return group;
            }
            catch (Exception e)
            {
                Warn("could not register group '" + title + "': " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// Stores an option, replacing the entry with the same label in place
        /// (keeping its slot) or appending it.
        /// </summary>
        public static void SetOption(RegisteredGroup group, RegisteredOption option)
        {
            if (group == null || option == null || string.IsNullOrEmpty(option.Label))
            {
                return;
            }

            try
            {
                RegisteredOption existing = group.Find(option.Label);
                if (existing != null)
                {
                    option.Sequence = existing.Sequence;
                    int index = group.Options.IndexOf(existing);
                    if (index >= 0)
                    {
                        group.Options[index] = option;
                    }

                    return;
                }

                option.Sequence = _sequence++;
                group.Options.Add(option);
                group.Options.Sort(CompareOptions);
            }
            catch (Exception e)
            {
                Warn("could not register option '" + option.Label + "': " + e.Message);
            }
        }

        public static bool TryGet(string guid, out RegisteredMod mod)
        {
            mod = null;

            if (string.IsNullOrEmpty(guid))
            {
                return false;
            }

            try
            {
                RegisteredMod found;
                if (!Mods.TryGetValue(guid, out found) || found.Tabs.Count == 0)
                {
                    return false;
                }

                mod = found;
                return true;
            }
            catch (Exception e)
            {
                Warn("could not read the registrations of '" + guid + "': " + e.Message);
                return false;
            }
        }

        private static int CompareTabs(RegisteredTab a, RegisteredTab b)
        {
            int order = a.Order.CompareTo(b.Order);
            return order != 0 ? order : a.Sequence.CompareTo(b.Sequence);
        }

        private static int CompareGroups(RegisteredGroup a, RegisteredGroup b)
        {
            int order = a.Order.CompareTo(b.Order);
            return order != 0 ? order : a.Sequence.CompareTo(b.Sequence);
        }

        private static int CompareOptions(RegisteredOption a, RegisteredOption b)
        {
            return a.Sequence.CompareTo(b.Sequence);
        }

        private static void Warn(string message)
        {
            if (Log != null)
            {
                Log.LogWarning("[ModSettings] " + message);
            }
        }
    }
}
