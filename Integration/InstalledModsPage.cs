using BepInEx;
using BepInEx.Configuration;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using GameComboBox = UnityEngine.UI.Youthcat.UIComboBox;
using static DSP_Mod_Settings.DSP_Mod_Settings_Plugin;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// One installed mod's page: identity, assembly, then every setting the mod
    /// registered in its BepInEx config file, grouped by section and editable.
    ///
    /// Writing goes straight through <see cref="ConfigEntryBase.BoxedValue"/> (or
    /// SetSerializedValue for exotic types), so BepInEx persists the value and
    /// fires SettingChanged for that mod. Most mods read their config once at
    /// startup, hence the "restart" banner in the tab: a restart is what actually
    /// makes the new value take effect.
    /// </summary>
    internal static class InstalledModsPage
    {
        // Shared with the registered page and its typed rows so both paths use
        // the same geometry.
        internal const float PageWidth = 760f;
        private const float TitleHeight = 36f;
        internal const float RowHeight = 30f;
        internal const float SliderRowHeight = 40f;
        private const float SectionHeight = 28f;
        internal const float LabelWidth = 250f;
        internal const float ControlX = 264f;
        internal const float ControlWidth = 210f;
        internal const float FieldWidth = 96f;
        internal const float TextFieldWidth = 320f;
        private const int MaxValueChars = 160;

        // Guards the programmatic control writes (slider <-> field sync) from
        // feeding back into the config entry.
        private static bool _syncing;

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

            // Explicit registrations take precedence over the config-derived
            // page. A mod that registered a tab with the API gets the tab/group
            // layout; one that registered nothing keeps the legacy path below
            // byte-for-byte.
            RegistrationRegistry.RegisteredMod registered;
            if (RegistrationRegistry.TryGet(info.Metadata.GUID, out registered) && registered.Tabs.Count > 0)
            {
                return RegisteredPage.Build(parent, registered, y);
            }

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

                y = EntryRow(parent, entry.Key.Key, entry.Value, y);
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
            UiFactory.Label(parent, label, 0f, y, 120f, 15, false, UiFactory.MutedColor);
            UiFactory.Label(parent, value ?? string.Empty, 130f, y, PageWidth - 130f, 15, false, UiFactory.TextColor);
            return y + RowHeight;
        }

        /// <summary>Picks the editor for the entry's declared type.</summary>
        private static float EntryRow(RectTransform parent, string key, ConfigEntryBase entry, float y)
        {
            Type type = entry.SettingType;

            if (type == typeof(KeyCode))
            {
                return CaptureRow(parent, key, entry, y, false);
            }

            if (type == typeof(KeyboardShortcut))
            {
                return CaptureRow(parent, key, entry, y, true);
            }

            if (type == typeof(bool))
            {
                return BoolRow(parent, key, entry, y);
            }

            if ((IsNumeric(type) || type == typeof(string)) && UiFactory.LooksLikeId(key))
            {
                return IdRow(parent, key, entry, y);
            }

            if (IsNumeric(type))
            {
                float min;
                float max;
                if (TryGetRange(entry, out min, out max))
                {
                    return RangedRow(parent, key, entry, min, max, y);
                }

                return NumberRow(parent, key, entry, y);
            }

            List<object> options = GetOptions(entry);
            if (options.Count > 0)
            {
                return OptionsRow(parent, key, entry, options, y);
            }

            return TextRow(parent, key, entry, y);
        }

        /// <summary>
        /// Enum or AcceptableValueList: the game's own ComboBox. Falls back to
        /// the cycle button only when the vanilla ComboBox could not be cloned.
        /// </summary>
        private static float OptionsRow(
            Transform parent, string key, ConfigEntryBase entry, List<object> options, float y)
        {
            string[] labels = new string[options.Count];
            for (int i = 0; i < options.Count; i++)
            {
                labels[i] = ToDisplay(options[i]);
            }

            int selected = IndexOf(options, entry.BoxedValue);

            GameComboBox combo = UiFactory.Dropdown(parent, ControlX, y, UiFactory.DropdownWidth, UiFactory.DropdownHeight, labels, selected,
                delegate (int index)
                {
                    if (index >= 0 && index < options.Count)
                    {
                        Write(entry, options[index]);
                    }
                });

            if (combo == null)
            {
                return CycleRow(parent, key, entry, options, y);
            }

            UiFactory.Label(parent, key, 16f, y + 5f, LabelWidth, 15, false, UiFactory.MutedColor);
            return y + RowHeight;
        }

        private static float BoolRow(Transform parent, string key, ConfigEntryBase entry, float y)
        {
            UiFactory.Label(parent, key, 16f, y + 7f, LabelWidth, 15, false, UiFactory.MutedColor);

            UiFactory.CheckBox(parent, ControlX, y,
                entry.BoxedValue is bool && (bool)entry.BoxedValue,
                delegate (bool value) { Write(entry, value); });

            // The vanilla checkbox is 40x40, so a boolean row is 40 px tall.
            return y + UiFactory.ToggleRowHeight;
        }

        /// <summary>
        /// A setting whose name is an id (ItemId, Ids, item_id...): a button
        /// showing the current item, opening the game's item picker on click.
        /// A plural/string list appends the picked id instead of replacing the
        /// existing comma-separated values.
        /// </summary>
        private static float IdRow(Transform parent, string key, ConfigEntryBase entry, float y)
        {
            UiFactory.Label(parent, key, 16f, y + 4f, LabelWidth, 15, false, UiFactory.MutedColor);

            bool list = entry.SettingType == typeof(string)
                && (UiFactory.IsPluralId(key) || ValueIsIdList(entry.BoxedValue));

            int id;
            string captionText;
            if (list)
            {
                captionText = IdListCaption(entry.BoxedValue);
            }
            else if (UiFactory.TryGetItemId(entry.BoxedValue, out id))
            {
                captionText = UiFactory.ItemName(id);
            }
            else
            {
                captionText = entry.BoxedValue == null ? "None" : entry.BoxedValue.ToString();
            }

            Button button = UiFactory.Button(parent, captionText, ControlX, y + 2f, TextFieldWidth, 26f, null);
            if (button == null)
            {
                return y + RowHeight;
            }

            Text caption = button.GetComponentInChildren<Text>();
            button.onClick.AddListener((UnityAction)delegate
            {
                Log.LogWarning("[ModSettings] id field clicked: " + key + (list ? " (list)" : string.Empty));

                int[] currentIds;
                if (list)
                {
                    currentIds = ParseIds(entry.BoxedValue);
                }
                else
                {
                    int current;
                    currentIds = UiFactory.TryGetItemId(entry.BoxedValue, out current) && current > 0
                        ? new int[] { current }
                        : new int[0];
                }

                ItemListWindow.Open(parent, list, currentIds, delegate (int[] picked)
                {
                    if (list)
                    {
                        Write(entry, JoinIds(picked));
                        if (caption != null)
                        {
                            caption.text = IdListCaption(entry.BoxedValue);
                        }
                    }
                    else
                    {
                        int pickedId = picked != null && picked.Length > 0 ? picked[0] : 0;
                        Write(entry, pickedId);

                        int now;
                        if (UiFactory.TryGetItemId(entry.BoxedValue, out now) && caption != null)
                        {
                            caption.text = UiFactory.ItemName(now);
                        }
                    }
                });
            });

            return y + RowHeight;
        }

        private static bool ValueIsIdList(object value)
        {
            string text = value as string;
            return !string.IsNullOrEmpty(text)
                && (text.IndexOf(',') >= 0 || text.IndexOf(';') >= 0 || text.IndexOf('|') >= 0);
        }

        private static List<string> SplitIds(string text)
        {
            List<string> tokens = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return tokens;
            }

            string[] parts = text.Split(
                new char[] { ',', ';', '|', ' ' },
                StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < parts.Length; i++)
            {
                string token = parts[i].Trim();
                if (token.Length > 0)
                {
                    tokens.Add(token);
                }
            }

            return tokens;
        }

        private static string IdListCaption(object value)
        {
            string text = value as string;
            if (string.IsNullOrEmpty(text))
            {
                return "Add item...";
            }

            string preview = text.Trim();
            if (preview.Length > 32)
            {
                preview = preview.Substring(0, 32) + "...";
            }

            return SplitIds(text).Count + " id(s): " + preview;
        }

        private static int[] ParseIds(object value)
        {
            List<string> tokens = SplitIds(value as string);
            List<int> ids = new List<int>();

            for (int i = 0; i < tokens.Count; i++)
            {
                int id;
                if (int.TryParse(tokens[i], out id) && id > 0)
                {
                    ids.Add(id);
                }
            }

            return ids.ToArray();
        }

        private static string JoinIds(int[] ids)
        {
            if (ids == null || ids.Length == 0)
            {
                return string.Empty;
            }

            string[] parts = new string[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                parts[i] = ids[i].ToString(CultureInfo.InvariantCulture);
            }

            return string.Join(",", parts);
        }

        /// <summary>
        /// A Unity KeyCode entry (CommonAPI's icon-shot button, and every
        /// setting BepInEx declares as KeyCode). Without this branch it fell
        /// through to the enum cycle button, which meant clicking through the
        /// whole KeyCode enum to reach a shortcut.
        /// </summary>
        private static float CaptureRow(Transform parent, string key, ConfigEntryBase entry, float y, bool combination)
        {
            UiFactory.Label(parent, key, 16f, y + 5f, LabelWidth, 15, false, UiFactory.MutedColor);

            Button button = UiFactory.Button(parent, KeyDisplay(entry), ControlX, y + 2f, ControlWidth, 26f, null);
            if (button == null)
            {
                return y + RowHeight;
            }

            Text caption = button.GetComponentInChildren<Text>();
            KeyCaptureBehaviour capture = button.gameObject.AddComponent<KeyCaptureBehaviour>();

            button.onClick.AddListener((UnityAction)delegate
            {
                capture.Arm(
                    delegate (KeyCode main, bool ctrl, bool alt, bool shift)
                    {
                        if (combination)
                        {
                            WriteShortcut(entry, main, ctrl, alt, shift);
                        }
                        else
                        {
                            Write(entry, main);
                        }
                    },
                    delegate { return KeyDisplay(entry); },
                    combination,
                    caption);
            });

            return y + RowHeight;
        }

        private static string KeyDisplay(ConfigEntryBase entry)
        {
            if (entry == null)
            {
                return "Not set";
            }

            object value = entry.BoxedValue;
            if (value == null)
            {
                return "Not set";
            }

            string text = value.ToString();
            return string.IsNullOrEmpty(text) ? "Not set" : text;
        }

        /// <summary>
        /// Rebuilds a BepInEx KeyboardShortcut from the captured key and the
        /// held modifiers. BepInEx itself serialises it as "Main + Modifier".
        /// </summary>
        private static void WriteShortcut(
            ConfigEntryBase entry, KeyCode main, bool ctrl, bool alt, bool shift)
        {
            if (main == KeyCode.None)
            {
                return;
            }

            List<KeyCode> modifiers = new List<KeyCode>();
            if (ctrl)
            {
                modifiers.Add(KeyCode.LeftControl);
            }

            if (alt)
            {
                modifiers.Add(KeyCode.LeftAlt);
            }

            if (shift)
            {
                modifiers.Add(KeyCode.LeftShift);
            }

            Write(entry, new KeyboardShortcut(main, modifiers.ToArray()));
        }

        /// <summary>Integer/number bounded by an AcceptableValueRange: slider + field.</summary>
        private static float RangedRow(Transform parent, string key, ConfigEntryBase entry, float min, float max, float y)
        {
            if (max <= min)
            {
                max = min + 1f;
            }

            float current = ToSingle(entry.BoxedValue);
            float clamped = current < min ? min : (current > max ? max : current);

            UiFactory.Label(parent, key, 16f, y + 9f, LabelWidth, 15, false, UiFactory.MutedColor);

            Slider slider = UiFactory.Slider(parent, "slider", ControlX, y + 9f, ControlWidth, 20f, null);
            slider.wholeNumbers = IsIntegral(entry.SettingType);
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = clamped;

            InputField field = UiFactory.NumericField(parent,
                "input", ControlX + ControlWidth + 12f, y + 5f, FieldWidth, 28f, clamped, null);

            Slider capturedSlider = slider;
            InputField capturedField = field;

            slider.onValueChanged.AddListener((UnityAction<float>)delegate (float raw)
            {
                if (_syncing)
                {
                    return;
                }

                float applied = WriteNumber(entry, raw, min, max);
                ShowNumber(capturedField, applied);
            });

            field.onEndEdit.AddListener((UnityAction<string>)delegate (string text)
            {
                if (_syncing)
                {
                    return;
                }

                double parsed;
                if (!TryParse(text, out parsed))
                {
                    Log.LogWarning("[ModSettings] rejected " + entry.Definition.Key + ": '" + text + "'");
                    ShowNumber(capturedField, ToSingle(entry.BoxedValue));
                    return;
                }

                float applied = WriteNumber(entry, (float)parsed, min, max);
                ShowNumber(capturedField, applied);
                ShowSlider(capturedSlider, applied);
            });

            return y + SliderRowHeight;
        }

        /// <summary>Number with no declared range: a plain field, no slider.</summary>
        private static float NumberRow(Transform parent, string key, ConfigEntryBase entry, float y)
        {
            UiFactory.Label(parent, key, 16f, y + 4f, LabelWidth, 15, false, UiFactory.MutedColor);

            float current = ToSingle(entry.BoxedValue);
            InputField field = UiFactory.NumericField(parent, "input", ControlX, y + 3f, FieldWidth, 28f, current, null);

            InputField capturedField = field;
            field.onEndEdit.AddListener((UnityAction<string>)delegate (string text)
            {
                if (_syncing)
                {
                    return;
                }

                double parsed;
                if (!TryParse(text, out parsed))
                {
                    Log.LogWarning("[ModSettings] rejected " + entry.Definition.Key + ": '" + text + "'");
                    ShowNumber(capturedField, ToSingle(entry.BoxedValue));
                    return;
                }

                float applied = WriteNumber(entry, (float)parsed, float.NegativeInfinity, float.PositiveInfinity);
                ShowNumber(capturedField, applied);
            });

            return y + RowHeight;
        }

        /// <summary>Enum / AcceptableValueList: one button that cycles the values.</summary>
        private static float CycleRow(Transform parent, string key, ConfigEntryBase entry, List<object> options, float y)
        {
            UiFactory.Label(parent, key, 16f, y + 5f, LabelWidth, 15, false, UiFactory.MutedColor);

            Button button = UiFactory.Button(parent, ToDisplay(entry.BoxedValue), ControlX, y + 2f, ControlWidth, 26f, null);
            if (button == null)
            {
                return y + RowHeight;
            }

            Text caption = button.GetComponentInChildren<Text>();
            button.onClick.AddListener((UnityAction)delegate { Advance(entry, options, caption); });

            return y + RowHeight;
        }

        private static void Advance(ConfigEntryBase entry, List<object> options, Text caption)
        {
            if (options == null || options.Count == 0)
            {
                return;
            }

            int index = IndexOf(options, entry.BoxedValue);
            object next = options[(index + 1) % options.Count];

            if (!Write(entry, next))
            {
                return;
            }

            if (caption != null)
            {
                caption.text = ToDisplay(entry.BoxedValue);
            }
        }

        private static int IndexOf(List<object> options, object value)
        {
            string wanted = ToDisplay(value);
            for (int i = 0; i < options.Count; i++)
            {
                if (string.Equals(ToDisplay(options[i]), wanted, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// Anything else (string, Vector2, Color...): a text field committed
        /// through BepInEx's own TOML converter, so the accepted syntax is
        /// exactly the one in the .cfg file.
        /// </summary>
        private static float TextRow(Transform parent, string key, ConfigEntryBase entry, float y)
        {
            UiFactory.Label(parent, key, 16f, y + 4f, LabelWidth, 15, false, UiFactory.MutedColor);

            InputField field = UiFactory.TextField(parent, "input", ControlX, y + 3f, TextFieldWidth, 28f, Serialized(entry));

            InputField capturedField = field;
            field.onEndEdit.AddListener((UnityAction<string>)delegate (string text)
            {
                if (_syncing)
                {
                    return;
                }

                try
                {
                    entry.SetSerializedValue(text ?? string.Empty);
                }
                catch (Exception e)
                {
                    Log.LogWarning("[ModSettings] rejected " + entry.Definition.Key + ": '" + text + "' (" + e.Message + ")");
                }

                _syncing = true;
                try
                {
                    capturedField.text = Serialized(entry);
                }
                finally
                {
                    _syncing = false;
                }
            });

            return y + RowHeight;
        }

        private static float WriteNumber(ConfigEntryBase entry, float raw, float min, float max)
        {
            float clamped = raw;
            if (clamped < min)
            {
                clamped = min;
            }

            if (clamped > max)
            {
                clamped = max;
            }

            Write(entry, clamped);
            return ToSingle(entry.BoxedValue);
        }

        private static bool Write(ConfigEntryBase entry, object value)
        {
            try
            {
                if (value != null && !entry.SettingType.IsInstanceOfType(value))
                {
                    value = Convert.ChangeType(value, entry.SettingType, CultureInfo.InvariantCulture);
                }

                entry.BoxedValue = value;
                return true;
            }
            catch (Exception e)
            {
                Log.LogError("[ModSettings] could not write " + entry.Definition.Section + "/"
                    + entry.Definition.Key + ": " + e);
                return false;
            }
        }

        internal static void ShowNumber(InputField field, float value)
        {
            if (field == null)
            {
                return;
            }

            _syncing = true;
            try
            {
                field.text = FormatNumber(value);
            }
            finally
            {
                _syncing = false;
            }
        }

        private static void ShowSlider(Slider slider, float value)
        {
            if (slider == null)
            {
                return;
            }

            _syncing = true;
            try
            {
                slider.value = value;
            }
            finally
            {
                _syncing = false;
            }
        }

        private static bool TryGetRange(ConfigEntryBase entry, out float min, out float max)
        {
            min = 0f;
            max = 0f;

            object acceptable = entry.Description == null ? null : entry.Description.AcceptableValues;
            if (acceptable == null)
            {
                return false;
            }

            PropertyInfo minProperty = acceptable.GetType().GetProperty("MinValue");
            PropertyInfo maxProperty = acceptable.GetType().GetProperty("MaxValue");
            if (minProperty == null || maxProperty == null)
            {
                return false;
            }

            try
            {
                min = ToSingle(minProperty.GetValue(acceptable, null));
                max = ToSingle(maxProperty.GetValue(acceptable, null));
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Enum members, or the entries of an AcceptableValueList. Ranges are not
        /// enumerable and yield nothing here, which is what keeps them on sliders.
        /// AcceptableValueList&lt;T&gt; itself is not IEnumerable; it exposes a typed
        /// AcceptableValues array, so that property is read first.
        /// </summary>
        private static List<object> GetOptions(ConfigEntryBase entry)
        {
            List<object> options = new List<object>();

            Type type = entry.SettingType;
            if (type.IsEnum)
            {
                foreach (object value in Enum.GetValues(type))
                {
                    options.Add(value);
                }

                return options;
            }

            object acceptable = entry.Description == null ? null : entry.Description.AcceptableValues;
            if (acceptable == null)
            {
                return options;
            }

            PropertyInfo valuesProperty = acceptable.GetType().GetProperty("AcceptableValues");
            if (valuesProperty != null)
            {
                IEnumerable values = valuesProperty.GetValue(acceptable, null) as IEnumerable;
                if (values != null)
                {
                    foreach (object value in values)
                    {
                        options.Add(value);
                    }
                }

                return options;
            }

            IEnumerable sequence = acceptable as IEnumerable;
            if (sequence == null)
            {
                return options;
            }

            foreach (object value in sequence)
            {
                options.Add(value);
            }

            return options;
        }

        private static bool IsNumeric(Type type)
        {
            switch (Type.GetTypeCode(type))
            {
                case TypeCode.SByte:
                case TypeCode.Byte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                case TypeCode.UInt64:
                case TypeCode.Single:
                case TypeCode.Double:
                case TypeCode.Decimal:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsIntegral(Type type)
        {
            switch (Type.GetTypeCode(type))
            {
                case TypeCode.SByte:
                case TypeCode.Byte:
                case TypeCode.Int16:
                case TypeCode.UInt16:
                case TypeCode.Int32:
                case TypeCode.UInt32:
                case TypeCode.Int64:
                case TypeCode.UInt64:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Accepts both decimal separators: the current culture first (it knows
        /// its own group separators), then a ','-to-'.' normalised invariant
        /// parse. No AllowThousands: in a comma-decimal culture "9,5" would
        /// otherwise be read as 95.
        /// </summary>
        internal static bool TryParse(string text, out double value)
        {
            value = 0d;
            string trimmed = (text ?? string.Empty).Trim();
            if (trimmed.Length == 0)
            {
                return false;
            }

            return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.CurrentCulture, out value)
                || double.TryParse(trimmed.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static float ToSingle(object value)
        {
            return Convert.ToSingle(value, CultureInfo.InvariantCulture);
        }

        internal static string FormatNumber(float value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string ToDisplay(object value)
        {
            return value == null ? "null" : value.ToString();
        }

        /// <summary>
        /// BepInEx's own TOML serialisation is the canonical rendering for every
        /// setting type (bool, enum, Vector2, Color...), so prefer it and fall
        /// back to BoxedValue only if it throws.
        /// </summary>
        private static string Serialized(ConfigEntryBase entry)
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
                text = text.Substring(0, MaxValueChars) + "...";
            }

            return text;
        }
    }
}