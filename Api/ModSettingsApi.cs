using System;
using DSP_Mod_Settings.Integration;
using static DSP_Mod_Settings.DSP_Mod_Settings_Plugin;
using RegisteredGroup = DSP_Mod_Settings.Integration.RegistrationRegistry.RegisteredGroup;
using RegisteredOption = DSP_Mod_Settings.Integration.RegistrationRegistry.RegisteredOption;
using RegisteredTab = DSP_Mod_Settings.Integration.RegistrationRegistry.RegisteredTab;

namespace DSP_Mod_Settings
{
    /// <summary>
    /// The public, opt-in settings API other mods call from their Awake.
    ///
    /// A mod that registers nothing keeps the config-section page it has today.
    /// A mod that calls <see cref="RegisterTab"/> gets a tab strip at the top of
    /// its page, its groups rendered below, and one control per typed option.
    ///
    /// Every registration entry point is null-safe: a bad call logs a warning
    /// and yields an inert handle instead of throwing inside the caller's
    /// plugin load.
    /// </summary>
    public static class ModSettingsApi
    {
        /// <summary>
        /// Registers a tab for <paramref name="modGuid"/> and returns a fluent
        /// handle. Registering the same title twice reuses the first tab.
        /// </summary>
        public static TabHandle RegisterTab(string modGuid, string title, int order = 0)
        {
            if (string.IsNullOrEmpty(modGuid) || string.IsNullOrEmpty(title))
            {
                Warn("RegisterTab needs a non-empty mod GUID and title; call ignored.");
                return new TabHandle(null);
            }

            RegisteredTab tab = RegistrationRegistry.GetOrCreateTab(modGuid, title, order);
            return new TabHandle(tab);
        }

        internal static void Warn(string message)
        {
            if (Log != null)
            {
                Log.LogWarning("[ModSettings] " + message);
            }
        }

        internal static TabHandle Inert()
        {
            return new TabHandle(null);
        }
    }

    /// <summary>
    /// Fluent handle on a registered tab. Never null from
    /// <see cref="ModSettingsApi.RegisterTab"/>, even on a rejected call.
    /// </summary>
    public sealed class TabHandle
    {
        internal readonly RegisteredTab Target;

        internal TabHandle(RegisteredTab target)
        {
            Target = target;
        }

        public string Title
        {
            get { return Target == null ? string.Empty : Target.Title; }
        }

        /// <summary>
        /// Registers a group inside this tab. Same-title calls reuse the group.
        /// </summary>
        public GroupHandle Group(string title, int order = 0)
        {
            if (Target == null)
            {
                return new GroupHandle(null);
            }

            if (string.IsNullOrEmpty(title))
            {
                ModSettingsApi.Warn("Group needs a non-empty title; call ignored.");
                return new GroupHandle(null);
            }

            RegisteredGroup group = RegistrationRegistry.GetOrCreateGroup(Target, title, order);
            return new GroupHandle(group);
        }
    }

    /// <summary>
    /// Fluent handle on a registered group. Every option method returns this so
    /// calls can be chained; a rejected call is a logged no-op.
    /// </summary>
    public sealed class GroupHandle
    {
        internal readonly RegisteredGroup Target;

        internal GroupHandle(RegisteredGroup target)
        {
            Target = target;
        }

        public string Title
        {
            get { return Target == null ? string.Empty : Target.Title; }
        }

        public GroupHandle Int(string label, Func<int> get, Action<int> set)
        {
            if (!Valid(label, get != null, set != null, "Int"))
            {
                return this;
            }

            Func<int> read = get;
            Action<int> write = set;

            RegisteredOption option = NewOption(RegistrationRegistry.OptionKind.Int, label);
            option.Whole = true;
            option.GetNumber = delegate { return read(); };
            option.SetNumber = delegate (float value) { write((int)Math.Round(value, MidpointRounding.AwayFromZero)); };
            Store(option);
            return this;
        }

        public GroupHandle Float(string label, Func<float> get, Action<float> set)
        {
            if (!Valid(label, get != null, set != null, "Float"))
            {
                return this;
            }

            Func<float> read = get;
            Action<float> write = set;

            RegisteredOption option = NewOption(RegistrationRegistry.OptionKind.Float, label);
            option.GetNumber = delegate { return read(); };
            option.SetNumber = delegate (float value) { write(value); };
            Store(option);
            return this;
        }

        public GroupHandle IntRange(string label, Func<int> get, Action<int> set, int min, int max)
        {
            if (!Valid(label, get != null, set != null, "IntRange"))
            {
                return this;
            }

            NormaliseRange(ref min, ref max);

            Func<int> read = get;
            Action<int> write = set;

            RegisteredOption option = NewOption(RegistrationRegistry.OptionKind.IntRange, label);
            option.Whole = true;
            option.Min = min;
            option.Max = max;
            option.GetNumber = delegate { return read(); };
            option.SetNumber = delegate (float value) { write((int)Math.Round(value, MidpointRounding.AwayFromZero)); };
            Store(option);
            return this;
        }

        public GroupHandle FloatRange(string label, Func<float> get, Action<float> set, float min, float max)
        {
            if (!Valid(label, get != null, set != null, "FloatRange"))
            {
                return this;
            }

            if (max < min)
            {
                float swap = min;
                min = max;
                max = swap;
            }

            if (max <= min)
            {
                max = min + 1f;
            }

            Func<float> read = get;
            Action<float> write = set;

            RegisteredOption option = NewOption(RegistrationRegistry.OptionKind.FloatRange, label);
            option.Min = min;
            option.Max = max;
            option.GetNumber = delegate { return read(); };
            option.SetNumber = delegate (float value) { write(value); };
            Store(option);
            return this;
        }

        public GroupHandle Text(string label, Func<string> get, Action<string> set)
        {
            if (!Valid(label, get != null, set != null, "Text"))
            {
                return this;
            }

            Func<string> read = get;
            Action<string> write = set;

            RegisteredOption option = NewOption(RegistrationRegistry.OptionKind.Text, label);
            option.GetText = delegate { return read(); };
            option.SetText = delegate (string value) { write(value); };
            Store(option);
            return this;
        }

        public GroupHandle Selection(string label, Func<string> get, Action<string> set, string[] options)
        {
            if (!Valid(label, get != null, set != null, "Selection") || options == null)
            {
                if (options == null)
                {
                    ModSettingsApi.Warn("Selection('" + label + "') ignored: an options array is required.");
                }

                return this;
            }

            Func<string> read = get;
            Action<string> write = set;

            // Copied so a caller mutating its own array cannot change the page.
            string[] copy = new string[options.Length];
            Array.Copy(options, copy, options.Length);

            RegisteredOption option = NewOption(RegistrationRegistry.OptionKind.Selection, label);
            option.Options = copy;
            option.GetText = delegate { return read(); };
            option.SetText = delegate (string value) { write(value); };
            Store(option);
            return this;
        }

        public GroupHandle Key(string label, Func<string> get, Action<string> set)
        {
            return TextLike(RegistrationRegistry.OptionKind.Key, label, get, set);
        }

        public GroupHandle KeyCombination(string label, Func<string> get, Action<string> set)
        {
            return TextLike(RegistrationRegistry.OptionKind.KeyCombination, label, get, set);
        }

        private GroupHandle TextLike(RegistrationRegistry.OptionKind kind, string label, Func<string> get, Action<string> set)
        {
            if (!Valid(label, get != null, set != null, kind.ToString()))
            {
                return this;
            }

            Func<string> read = get;
            Action<string> write = set;

            RegisteredOption option = NewOption(kind, label);
            option.GetText = delegate { return read(); };
            option.SetText = delegate (string value) { write(value); };
            Store(option);
            return this;
        }

        private RegisteredOption NewOption(RegistrationRegistry.OptionKind kind, string label)
        {
            RegisteredOption option = new RegisteredOption();
            option.Kind = kind;
            option.Label = label;
            option.Min = float.NegativeInfinity;
            option.Max = float.PositiveInfinity;
            return option;
        }

        private void Store(RegisteredOption option)
        {
            if (Target == null)
            {
                return;
            }

            RegistrationRegistry.SetOption(Target, option);
        }

        private static bool Valid(string label, bool hasGet, bool hasSet, string kind)
        {
            if (string.IsNullOrEmpty(label) || !hasGet || !hasSet)
            {
                ModSettingsApi.Warn(kind + "('" + (label ?? "?") + "') ignored: a label and both get/set are required.");
                return false;
            }

            return true;
        }

        private static void NormaliseRange(ref int min, ref int max)
        {
            if (max < min)
            {
                int swap = min;
                min = max;
                max = swap;
            }

            if (max <= min)
            {
                max = min + 1;
            }
        }
    }
}
