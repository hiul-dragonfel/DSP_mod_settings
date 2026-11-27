using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using GameComboBox = UnityEngine.UI.Youthcat.UIComboBox;
using static DSP_Mod_Settings.DSP_Mod_Settings_Plugin;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// One renderer per registered option kind, each returning the vertical
    /// pixels used so the page can keep an absolute layout.
    ///
    /// Reads and writes go only through
    /// <see cref="RegistrationRegistry.RegisteredOption"/>'s Try* methods, which
    /// are the single guarded doorway into another mod's delegates.
    /// </summary>
    internal static class TypedRows
    {
        // Guards the programmatic control writes (slider <-> field sync) from
        // feeding a second write through the option's setter. Separate from the
        // legacy page's flag: the GUID branch means the two never share a page.
        private static bool _syncing;

        // Width of the trailing "requires restart" hint on a row.
        private const float RestartHintWidth = 132f;

        internal static float Row(Transform parent, RegistrationRegistry.RegisteredOption option, float y)
        {
            if (parent == null || option == null)
            {
                return 0f;
            }

            float height = BuildRow(parent, option, y);

            if (option.RequiresRestart)
            {
                RestartHint(parent, y, height - y);
            }

            return height;
        }

        /// <summary>
        /// Draws the right-hand hint for an option the consuming mod only reads
        /// after a restart. Purely informational: the write already happened.
        /// </summary>
        private static void RestartHint(Transform parent, float y, float rowHeight)
        {
            float top = rowHeight > InstalledModsPage.RowHeight ? y + 12f : y + 7f;
            UiFactory.Label(parent, "requires restart",
                InstalledModsPage.PageWidth - RestartHintWidth, top,
                RestartHintWidth, 13, false, UiFactory.MutedColor);
        }

        private static float BuildRow(Transform parent, RegistrationRegistry.RegisteredOption option, float y)
        {
            switch (option.Kind)
            {
                case RegistrationRegistry.OptionKind.Int:
                    if (UiFactory.LooksLikeId(option.Label))
                    {
                        return IdRow(parent, option, y);
                    }

                    return NumberRow(parent, option, y);
                case RegistrationRegistry.OptionKind.Float:
                    return NumberRow(parent, option, y);
                case RegistrationRegistry.OptionKind.IntRange:
                case RegistrationRegistry.OptionKind.FloatRange:
                    return RangedRow(parent, option, y);
                case RegistrationRegistry.OptionKind.Text:
                    return TextRow(parent, option, y);
                case RegistrationRegistry.OptionKind.Selection:
                    return SelectionRow(parent, option, y);
                case RegistrationRegistry.OptionKind.Key:
                case RegistrationRegistry.OptionKind.KeyCombination:
                    return KeyRow(parent, option, y);
                default:
                    return FallbackRow(parent, option, y);
            }
        }

        /// <summary>
        /// A registered integer whose label is an id: a button showing the
        /// current item, opening the game's item picker on click.
        /// </summary>
        private static float IdRow(Transform parent, RegistrationRegistry.RegisteredOption option, float y)
        {
            UiFactory.Label(parent, option.Label, 16f, y + 4f,
                InstalledModsPage.LabelWidth, 15, false, UiFactory.MutedColor);

            float raw;
            int id = option.TryReadNumber(out raw) ? (int)raw : 0;

            Button button = UiFactory.Button(parent, UiFactory.ItemName(id),
                InstalledModsPage.ControlX, y + 2f, InstalledModsPage.TextFieldWidth, 26f, null);
            if (button == null)
            {
                return y + InstalledModsPage.RowHeight;
            }

            Text caption = button.GetComponentInChildren<Text>();
            button.onClick.AddListener((UnityAction)delegate
            {
                Log.LogWarning("[ModSettings] id field clicked: " + option.Label);

                float value;
                int current = option.TryReadNumber(out value) ? (int)value : 0;

                ItemListWindow.Open(parent, false,
                    current > 0 ? new int[] { current } : new int[0],
                    delegate (int[] picked)
                    {
                        int pickedId = picked != null && picked.Length > 0 ? picked[0] : 0;
                        option.TryWriteNumber(pickedId);
                        if (caption != null)
                        {
                            caption.text = UiFactory.ItemName(pickedId);
                        }
                    });
            });

            return y + InstalledModsPage.RowHeight;
        }

        /// <summary>Plain numeric field, no declared range.</summary>
        private static float NumberRow(Transform parent, RegistrationRegistry.RegisteredOption option, float y)        {
            UiFactory.Label(parent, option.Label, 16f, y + 4f,
                InstalledModsPage.LabelWidth, 15, false, UiFactory.MutedColor);

            float current = ReadNumber(option, 0f);
            InputField field = UiFactory.NumericField(parent, "input",
                InstalledModsPage.ControlX, y + 3f, InstalledModsPage.FieldWidth, 28f, current, null);

            InputField captured = field;
            field.onEndEdit.AddListener((UnityAction<string>)delegate (string text)
            {
                if (_syncing)
                {
                    return;
                }

                double parsed;
                if (!InstalledModsPage.TryParse(text, out parsed))
                {
                    Warn("rejected " + option.Label + ": '" + text + "'");
                    RestoreNumber(captured, option);
                    return;
                }

                float applied = Clamp((float)parsed, option.Min, option.Max);
                option.TryWriteNumber(applied);
                ShowNumber(captured, ReadNumber(option, applied));
            });

            return y + InstalledModsPage.RowHeight;
        }

        /// <summary>Ranged numeric: slider + field, like the legacy RangedRow.</summary>
        private static float RangedRow(Transform parent, RegistrationRegistry.RegisteredOption option, float y)
        {
            float min = option.Min;
            float max = option.Max;
            if (max <= min)
            {
                max = min + 1f;
            }

            float current = Clamp(ReadNumber(option, min), min, max);

            UiFactory.Label(parent, option.Label, 16f, y + 9f,
                InstalledModsPage.LabelWidth, 15, false, UiFactory.MutedColor);

            Slider slider = UiFactory.Slider(parent, "slider", InstalledModsPage.ControlX, y + 9f,
                InstalledModsPage.ControlWidth, 20f, null);
            slider.wholeNumbers = option.Whole;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = current;

            InputField field = UiFactory.NumericField(parent, "input",
                InstalledModsPage.ControlX + InstalledModsPage.ControlWidth + 12f,
                y + 5f, InstalledModsPage.FieldWidth, 28f, current, null);

            Slider capturedSlider = slider;
            InputField capturedField = field;

            slider.onValueChanged.AddListener((UnityAction<float>)delegate (float raw)
            {
                if (_syncing)
                {
                    return;
                }

                float applied = Clamp(raw, min, max);
                option.TryWriteNumber(applied);
                ShowNumber(capturedField, ReadNumber(option, applied));
            });

            field.onEndEdit.AddListener((UnityAction<string>)delegate (string text)
            {
                if (_syncing)
                {
                    return;
                }

                double parsed;
                if (!InstalledModsPage.TryParse(text, out parsed))
                {
                    Warn("rejected " + option.Label + ": '" + text + "'");
                    float restored = ReadNumber(option, current);
                    ShowNumber(capturedField, restored);
                    ShowSlider(capturedSlider, restored);
                    return;
                }

                float applied = Clamp((float)parsed, min, max);
                option.TryWriteNumber(applied);
                float after = ReadNumber(option, applied);
                ShowNumber(capturedField, after);
                ShowSlider(capturedSlider, after);
            });

            return y + InstalledModsPage.SliderRowHeight;
        }

        /// <summary>
        /// Placeholder for a kind this build does not render. Keeps a late
        /// registration from crashing the page.
        /// </summary>
        private static float FallbackRow(Transform parent, RegistrationRegistry.RegisteredOption option, float y)
        {
            UiFactory.Label(parent, option.Label + " - " + option.Kind + " control is not available yet.",
                16f, y + 4f, InstalledModsPage.PageWidth - 16f, 15, false, UiFactory.MutedColor);
            return InstalledModsPage.RowHeight;
        }

        /// <summary>Free-text field, written on end-edit.</summary>
        private static float TextRow(Transform parent, RegistrationRegistry.RegisteredOption option, float y)
        {
            UiFactory.Label(parent, option.Label, 16f, y + 4f,
                InstalledModsPage.LabelWidth, 15, false, UiFactory.MutedColor);

            string current;
            if (!option.TryReadText(out current))
            {
                current = string.Empty;
            }

            InputField field = UiFactory.TextField(parent, "input", InstalledModsPage.ControlX, y + 3f,
                InstalledModsPage.TextFieldWidth, 28f, current ?? string.Empty);

            InputField captured = field;
            field.onEndEdit.AddListener((UnityAction<string>)delegate (string text)
            {
                if (_syncing)
                {
                    return;
                }

                option.TryWriteText(text);

                string normalised;
                if (option.TryReadText(out normalised))
                {
                    ShowText(captured, normalised ?? string.Empty);
                }
            });

            return y + InstalledModsPage.RowHeight;
        }

        /// <summary>
        /// The game's own ComboBox for a registered selection. Falls back to a
        /// cycle button when the vanilla ComboBox could not be cloned. Values
        /// are strings owned by the mod, not config entries.
        /// </summary>
        private static float SelectionRow(Transform parent, RegistrationRegistry.RegisteredOption option, float y)
        {
            UiFactory.Label(parent, option.Label, 16f, y + 5f,
                InstalledModsPage.LabelWidth, 15, false, UiFactory.MutedColor);

            string[] choices = option.Options;
            if (choices == null || choices.Length == 0)
            {
                UiFactory.Label(parent, "(no option registered)", InstalledModsPage.ControlX, y + 4f,
                    InstalledModsPage.ControlWidth, 15, false, UiFactory.MutedColor);
                return y + InstalledModsPage.RowHeight;
            }

            string current;
            if (!option.TryReadText(out current))
            {
                current = null;
            }

            int selected = IndexOf(choices, current);

            GameComboBox combo = UiFactory.Dropdown(parent,
                InstalledModsPage.ControlX, y, UiFactory.DropdownWidth, UiFactory.DropdownHeight,
                choices, selected,
                delegate (int index)
                {
                    if (index >= 0 && index < choices.Length)
                    {
                        option.TryWriteText(choices[index]);
                    }
                });

            if (combo != null)
            {
                return y + InstalledModsPage.RowHeight;
            }

            // Fallback: the previous cycle button, used only when the vanilla
            // ComboBox is unavailable.
            Button button = UiFactory.Button(parent, Display(current), InstalledModsPage.ControlX, y + 2f,
                InstalledModsPage.ControlWidth, 26f, null);
            if (button == null)
            {
                return y + InstalledModsPage.RowHeight;
            }

            Text caption = button.GetComponentInChildren<Text>();
            button.onClick.AddListener((UnityAction)delegate
            {
                string value;
                if (!option.TryReadText(out value))
                {
                    value = null;
                }

                int index = IndexOf(choices, value);
                string next = choices[(index + 1) % choices.Length];

                if (!option.TryWriteText(next))
                {
                    return;
                }

                string after;
                if (!option.TryReadText(out after))
                {
                    after = next;
                }

                if (caption != null)
                {
                    caption.text = Display(after);
                }
            });

            return y + InstalledModsPage.RowHeight;
        }

        /// <summary>
        /// Key and keyCombination share one capture button. The polling
        /// component lives on that button, so the page's destruction takes it
        /// with it.
        /// </summary>
        private static float KeyRow(Transform parent, RegistrationRegistry.RegisteredOption option, float y)
        {
            UiFactory.Label(parent, option.Label, 16f, y + 5f,
                InstalledModsPage.LabelWidth, 15, false, UiFactory.MutedColor);

            string current;
            if (!option.TryReadText(out current))
            {
                current = null;
            }

            Button button = UiFactory.Button(parent, Display(current), InstalledModsPage.ControlX, y + 2f,
                InstalledModsPage.ControlWidth, 26f, null);
            if (button == null)
            {
                return y + InstalledModsPage.RowHeight;
            }

            Text caption = button.GetComponentInChildren<Text>();
            KeyCaptureBehaviour capture = button.gameObject.AddComponent<KeyCaptureBehaviour>();
            bool combination = option.Kind == RegistrationRegistry.OptionKind.KeyCombination;

            button.onClick.AddListener((UnityAction)delegate { capture.Arm(option, combination, caption); });

            return y + InstalledModsPage.RowHeight;
        }

        private static int IndexOf(string[] choices, string value)
        {
            for (int i = 0; i < choices.Length; i++)
            {
                if (string.Equals(choices[i], value, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        private static string Display(string value)
        {
            return string.IsNullOrEmpty(value) ? "\u2014" : value;
        }

        private static float ReadNumber(RegistrationRegistry.RegisteredOption option, float fallback)
        {
            float value;
            return option.TryReadNumber(out value) ? value : fallback;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min)
            {
                return min;
            }

            if (value > max)
            {
                return max;
            }

            return value;
        }

        private static void RestoreNumber(InputField field, RegistrationRegistry.RegisteredOption option)
        {
            float value;
            if (option.TryReadNumber(out value))
            {
                ShowNumber(field, value);
            }
        }

        private static void ShowNumber(InputField field, float value)
        {
            if (field == null)
            {
                return;
            }

            _syncing = true;
            try
            {
                field.text = InstalledModsPage.FormatNumber(value);
            }
            finally
            {
                _syncing = false;
            }
        }

        private static void ShowText(InputField field, string value)
        {
            if (field == null)
            {
                return;
            }

            _syncing = true;
            try
            {
                field.text = value ?? string.Empty;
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

        private static void Warn(string message)
        {
            if (Log != null)
            {
                Log.LogWarning("[ModSettings] " + message);
            }
        }
    }
}
