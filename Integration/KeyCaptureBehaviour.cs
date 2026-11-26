using System;
using UnityEngine;
using UnityEngine.UI;
using static DSP_Mod_Settings.DSP_Mod_Settings_Plugin;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// Polls UnityEngine.Input while a key or keyCombination button is armed.
    ///
    /// The component is attached to the row button itself, so destroying the
    /// page (and with it the button) destroys this component and
    /// <see cref="OnDestroy"/> disarms it. It must never be attached to the
    /// plugin GameObject or any scene-persistent object: an Update that kept
    /// polling after the page was gone would steal keystrokes for the rest of
    /// the session.
    ///
    /// Exactly one instance can be armed at a time. Escape cancels without a
    /// write.
    /// </summary>
    internal sealed class KeyCaptureBehaviour : MonoBehaviour
    {
        /// <summary>
        /// Structured capture for a config entry: the main key plus which
        /// modifier keys were held. The explicit API path keeps its string form.
        /// </summary>
        internal delegate void KeyCaptureSink(KeyCode key, bool ctrl, bool alt, bool shift);

        private const string Prompt = "Press a key... (Esc cancels)";
        private const string Empty = "\u2014";

        private static KeyCaptureBehaviour _active;
        private static KeyCode[] _keys;

        private RegistrationRegistry.RegisteredOption _option;
        private KeyCaptureSink _sink;
        private Func<string> _read;
        private Text _caption;
        private bool _armed;
        private bool _combination;
        private int _armedFrame;

        public void Arm(RegistrationRegistry.RegisteredOption option, bool combination, Text caption)
        {
            if (option == null)
            {
                return;
            }

            Begin(option, null, null, combination, caption);
        }

        /// <summary>
        /// Arms a capture that reports the structured key instead of a string.
        /// <paramref name="read"/> returns the value to redraw after a capture or
        /// a cancel, so a config entry keeps its own display format.
        /// </summary>
        public void Arm(KeyCaptureSink sink, Func<string> read, bool combination, Text caption)
        {
            if (sink == null)
            {
                return;
            }

            Begin(null, sink, read, combination, caption);
        }

        private void Begin(
            RegistrationRegistry.RegisteredOption option,
            KeyCaptureSink sink,
            Func<string> read,
            bool combination,
            Text caption)
        {
            if (_active != null && _active != this)
            {
                _active.Cancel();
            }

            _option = option;
            _sink = sink;
            _read = read;
            _combination = combination;
            _caption = caption;
            _armed = true;
            _armedFrame = Time.frameCount;
            _active = this;

            if (_caption != null)
            {
                _caption.text = Prompt;
            }
        }

        private void Update()
        {
            if (!_armed)
            {
                return;
            }

            // The click that armed the control lands in this same frame and
            // would otherwise be read as a captured key/mouse event.
            if (Time.frameCount == _armedFrame)
            {
                return;
            }

            if (!Input.anyKeyDown)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Cancel();
                return;
            }

            KeyCode[] keys = Keys;
            KeyCode captured = KeyCode.None;
            for (int i = 0; i < keys.Length; i++)
            {
                if (IsModifier(keys[i]))
                {
                    continue;
                }

                if (Input.GetKeyDown(keys[i]))
                {
                    captured = keys[i];
                    break;
                }
            }

            if (captured == KeyCode.None)
            {
                // Only a modifier was pressed: stay armed for the real key.
                return;
            }

            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            if (_option != null)
            {
                string value = _combination ? Combination(captured, ctrl, alt, shift) : captured.ToString();

                if (_option.TryWriteText(value) && Log != null)
                {
                    Log.LogInfo("[ModSettings] captured '" + value + "' for " + _option.Label);
                }
            }
            else if (_sink != null)
            {
                _sink(captured, ctrl, alt, shift);
            }

            Cancel();
        }

        /// <summary>
        /// Disarms, restores the button caption from the option's current value
        /// and clears the static reference. Safe to call during page teardown:
        /// every caption access is null-checked because Unity defers Destroy.
        /// </summary>
        private void Cancel()
        {
            if (_caption != null)
            {
                string current = null;

                if (_read != null)
                {
                    try
                    {
                        current = _read();
                    }
                    catch (Exception)
                    {
                        current = null;
                    }
                }
                else if (_option != null)
                {
                    _option.TryReadText(out current);
                }

                _caption.text = string.IsNullOrEmpty(current) ? Empty : current;
            }

            _armed = false;
            _option = null;
            _sink = null;
            _read = null;
            _caption = null;

            if (_active == this)
            {
                _active = null;
            }
        }

        private void OnDestroy()
        {
            // The required cleanup: no polling may survive the page, a tab
            // switch or a mod switch.
            Cancel();

            _armed = false;
            _option = null;
            _sink = null;
            _read = null;
            _caption = null;

            if (_active == this)
            {
                _active = null;
            }
        }

        private static string Combination(KeyCode key, bool ctrl, bool alt, bool shift)
        {
            string prefix = string.Empty;
            if (ctrl)
            {
                prefix += "Ctrl+";
            }

            if (alt)
            {
                prefix += "Alt+";
            }

            if (shift)
            {
                prefix += "Shift+";
            }

            return prefix + key.ToString();
        }

        private static bool IsModifier(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.LeftControl:
                case KeyCode.RightControl:
                case KeyCode.LeftShift:
                case KeyCode.RightShift:
                case KeyCode.LeftAlt:
                case KeyCode.RightAlt:
                case KeyCode.LeftCommand:
                case KeyCode.RightCommand:
                    return true;
                default:
                    return false;
            }
        }

        private static KeyCode[] Keys
        {
            get
            {
                if (_keys == null)
                {
                    KeyCode[] all = (KeyCode[])Enum.GetValues(typeof(KeyCode));
                    int count = 0;
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i] != KeyCode.None)
                        {
                            count++;
                        }
                    }

                    KeyCode[] filtered = new KeyCode[count];
                    int next = 0;
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i] != KeyCode.None)
                        {
                            filtered[next++] = all[i];
                        }
                    }

                    _keys = filtered;
                }

                return _keys;
            }
        }
    }
}
