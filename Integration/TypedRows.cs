using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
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

        internal static float Row(Transform parent, RegistrationRegistry.RegisteredOption option, float y)
        {
            if (parent == null || option == null)
            {
                return 0f;
            }

            switch (option.Kind)
            {
                case RegistrationRegistry.OptionKind.Int:
                case RegistrationRegistry.OptionKind.Float:
                    return NumberRow(parent, option, y);
                case RegistrationRegistry.OptionKind.IntRange:
                case RegistrationRegistry.OptionKind.FloatRange:
                    return RangedRow(parent, option, y);
                default:
                    return FallbackRow(parent, option, y);
            }
        }

        /// <summary>Plain numeric field, no declared range.</summary>
        private static float NumberRow(Transform parent, RegistrationRegistry.RegisteredOption option, float y)
        {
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
        /// Placeholder for a kind this build does not render yet. Keeps a late
        /// registration from crashing the page; Task 2 replaces it for the
        /// remaining kinds.
        /// </summary>
        private static float FallbackRow(Transform parent, RegistrationRegistry.RegisteredOption option, float y)
        {
            UiFactory.Label(parent, option.Label + " - " + option.Kind + " control is not available yet.",
                16f, y + 4f, InstalledModsPage.PageWidth - 16f, 15, false, UiFactory.MutedColor);
            return InstalledModsPage.RowHeight;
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
