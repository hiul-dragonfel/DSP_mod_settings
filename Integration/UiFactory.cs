using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using GameComboBox = UnityEngine.UI.Youthcat.UIComboBox;
using static DSP_Mod_Settings.DSP_Mod_Settings_Plugin;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// Builds the mod's controls from scratch, using the measurements and tints
    /// taken from the game's own settings page.
    ///
    /// The geometry below is not invented: it is the hierarchy dumped by
    /// <see cref="UiProbe"/> from the vanilla "Video" page, reproduced. In
    /// particular the game's sliders carry no sprite at all — they are plain
    /// tinted rectangles — and the current value is a Text child of the handle,
    /// so it rides the thumb instead of sitting beside it.
    ///
    /// Only the font is borrowed as an asset (and only when the built-in lookup
    /// fails); every other value is either measured or constructed.
    /// </summary>
    internal static class UiFactory
    {
        // Vanilla metrics, from the probe dump.
        private const float LabelWidth = 300f;
        private const float ControlWidth = 280f;
        private const float ControlHeight = 20f;
        // The vanilla CheckBox is a 40x40 Image whose sprite swaps between
        // checkbox-off and checkbox-on; it has no child checkmark.
        private const float CheckBoxSize = 40f;
        private const float HandleWidth = 40f;
        private const float InputGap = 12f;
        private const float InputWidth = 100f;
        private const float InputHeight = 28f;

        // The derived value label continues a row past its numeric field. The
        // row already lays that field out beyond PageWidth, so this text extends
        // the same row rather than moving any control (D-23).
        private const float DerivedLabelX = LabelWidth + ControlWidth + InputGap + InputWidth + InputGap;
        private const float DerivedLabelWidth = 160f;

        private static Sprite _white;
        private static Font _font;
        private static Font _fontBold;

        private static Color? _panelTint;
        private static Color? _buttonTint;
        private static Color? _trackTint;
        private static Color? _fillTint;
        private static Color? _handleTint;
        private static Color? _toggleTint;
        private static Color? _checkTint;

        // The game's own checkbox pair, read from a UIToggle on the cloned page:
        // checkbox-off is a hollow 40x40 box, checkbox-on adds the check that
        // breaks out of its top-right corner. When both are available the
        // checkbox is drawn exactly like the game's, with one Image and no child.
        private static Sprite _toggleOnSprite;
        private static Sprite _toggleOffSprite;
        private static Image.Type _toggleImageType = Image.Type.Simple;
        private static Color? _toggleImageColor;

        // Hidden clone of the vanilla ComboBox, used as the template for every
        // selection row. Created while the cloned page still holds its controls.
        private static GameObject _comboBoxTemplate;
        private static Color? _labelTint;
        private static Color? _handleTextTint;

        // Vanilla "APPLY" / "restore" button look, read from the window's own
        // UIButton rather than from the light tab strip.
        private static Sprite _buttonSprite;
        private static Image.Type _buttonImageType = Image.Type.Simple;
        private static Color? _buttonHoverTint;
        private static Color? _buttonPressedTint;
        private static int _buttonTextSize;

        private static int _fontSize;
        private static int _handleTextSize;

        public static Color PanelColor
        {
            get { return _panelTint ?? new Color(0.07f, 0.09f, 0.11f, 0.75f); }
        }

        public static Color TrackColor
        {
            get { return _trackTint ?? new Color(0f, 0f, 0f, 0.43f); }
        }

        public static Color FillColor
        {
            get { return _fillTint ?? new Color(0f, 0f, 0f, 0.43f); }
        }

        public static Color HandleColor
        {
            get { return _handleTint ?? new Color(0.13f, 0.18f, 0.21f, 1f); }
        }

        public static Color TextColor
        {
            get { return _labelTint ?? new Color(1f, 1f, 1f, 0.78f); }
        }

        public static Color MutedColor
        {
            get
            {
                Color text = TextColor;
                return new Color(text.r * 0.72f, text.g * 0.72f, text.b * 0.72f, text.a);
            }
        }

        public static Color HandleTextColor
        {
            get { return _handleTextTint ?? new Color(1f, 1f, 1f, 0.62f); }
        }

        public static Color ButtonColor
        {
            get { return _buttonTint ?? new Color(0.20f, 0.22f, 0.26f, 1f); }
        }

        public static Color ButtonActiveColor
        {
            get
            {
                Color button = ButtonColor;
                return new Color(
                    Math.Min(1f, button.r * 1.45f),
                    Math.Min(1f, button.g * 1.45f),
                    Math.Min(1f, button.b * 1.45f),
                    button.a);
            }
        }

        public static Color ToggleColor
        {
            get { return _toggleTint ?? new Color(1f, 1f, 1f, 0.45f); }
        }

        public static Color CheckColor
        {
            get { return _checkTint ?? new Color(1f, 1f, 1f, 1f); }
        }

        public static int FontSize
        {
            get { return _fontSize > 0 ? _fontSize : 18; }
        }

        public static int HandleTextSize
        {
            get { return _handleTextSize > 0 ? _handleTextSize : 13; }
        }

        /// <summary>Row pitch of the vanilla pages: 40 px, no gap.</summary>
        public const float RowHeight = 40f;

        /// <summary>
        /// The vanilla ComboBox from the first page (Video Resolution) is
        /// 200x30; matching it keeps the closed button and its 200 px popup
        /// aligned.
        /// </summary>
        public const float DropdownWidth = 200f;
        public const float DropdownHeight = 30f;

        public const float ToggleRowHeight = 40f;

        public const float HeaderHeight = 40f;

        public static bool IsReady
        {
            get { return White != null && Font != null; }
        }

        private static Sprite White
        {
            get
            {
                if (_white == null)
                {
                    Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                    texture.SetPixel(0, 0, Color.white);
                    texture.Apply();
                    _white = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f));
                }

                return _white;
            }
        }

        private static Font Font
        {
            get
            {
                if (_font == null)
                {
                    _font = LoadBuiltinFont();
                }

                return _font;
            }
        }

        private static Font BoldFont
        {
            get { return _fontBold != null ? _fontBold : Font; }
        }

        /// <summary>
        /// Borrows the game's font, tints and any sprite it does use. Runs while
        /// the cloned page still holds the vanilla controls.
        ///
        /// A vanilla slider has no sprite at all: the visuals are plain Images
        /// tinted by colour, so a sprite is optional here and the tint is what
        /// matters. Testing only for a sprite is what made every slider fall back
        /// to the mod's own palette.
        /// </summary>
        public static void AdoptTheme(RectTransform page)
        {
            if (page == null)
            {
                return;
            }

            Transform[] roots = BuildRoots(page);

            Text sampleText = FindIn<Text>(roots);
            if (sampleText != null)
            {
                if (_font == null)
                {
                    _font = sampleText.font;
                }

                _labelTint = sampleText.color;
                if (sampleText.fontSize > 0)
                {
                    _fontSize = sampleText.fontSize;
                }
            }

            Slider sampleSlider = FindIn<Slider>(roots);
            if (sampleSlider != null)
            {
                // Background (Image) / Fill Area > Fill / Handle Slide Area > Handle.
                Adopt(sampleSlider.GetComponentInChildren<Image>(true), ref _trackTint);

                if (sampleSlider.fillRect != null)
                {
                    Adopt(sampleSlider.fillRect.GetComponentInChildren<Image>(true), ref _fillTint);
                }

                if (sampleSlider.handleRect != null)
                {
                    Adopt(sampleSlider.handleRect.GetComponentInChildren<Image>(true), ref _handleTint);

                    Text handleText = sampleSlider.handleRect.GetComponentInChildren<Text>(true);
                    if (handleText != null)
                    {
                        _handleTextTint = handleText.color;
                        _fontBold = handleText.font;
                        if (handleText.fontSize > 0)
                        {
                            _handleTextSize = handleText.fontSize;
                        }
                    }
                }
            }

            Toggle sampleToggle = FindIn<Toggle>(roots);
            if (sampleToggle != null)
            {
                Adopt(sampleToggle.targetGraphic as Image, ref _toggleTint);
                Adopt(sampleToggle.graphic as Image, ref _checkTint);
            }

            AdoptToggleSprites(roots);

            AdoptDropdownTemplate(roots);

            GameObject tabLine = FindObject("Top Windows/Option Window/tab-line", "Option Window/tab-line");
            if (!AdoptButtonStyle(FindWindow(page)))
            {
                // Fallback only: the tab strip is light, which is why the nav
                // buttons looked washed out when it was the sole source.
                if (tabLine != null)
                {
                    Adopt(tabLine.GetComponentInChildren<Image>(true), ref _buttonTint);
                }
            }

            GameObject details = FindObject("Top Windows/Option Window/details", "Option Window/details");
            if (details != null)
            {
                Adopt(details.GetComponent<Image>(), ref _panelTint);
                Adopt(details.GetComponentInChildren<Image>(true), ref _panelTint);
            }

            if (_panelTint == null)
            {
                GameObject window = FindObject("Top Windows/Option Window", "Option Window");
                if (window != null)
                {
                    Adopt(window.GetComponent<Image>(), ref _panelTint);
                }
            }

            Log.LogInfo("[ModSettings] options theme: font=" + (_font != null)
                + " bold=" + (_fontBold != null)
                + " panel=" + (_panelTint != null)
                + " button=" + (_buttonTint != null)
                + " buttonSprite=" + (_buttonSprite != null ? _buttonSprite.name : "none")
                + " buttonType=" + _buttonImageType
                + " track=" + (_trackTint != null)
                + " fill=" + (_fillTint != null)
                + " handle=" + (_handleTint != null)
                + " handleText=" + (_handleTextTint != null)
                + " toggle=" + (_toggleTint != null)
                + " toggleSprites=" + (_toggleOnSprite != null && _toggleOffSprite != null)
                + " labelSize=" + FontSize
                + " handleSize=" + HandleTextSize);
        }

        /// <summary>
        /// Last resort: borrow a font from a Text the window already rendered.
        /// </summary>
        public static void AdoptFontFrom(RectTransform page)
        {
            if (_font != null || page == null)
            {
                return;
            }

            Text any = page.GetComponentInChildren<Text>(true);
            if (any != null)
            {
                _font = any.font;
            }
        }

        /// <summary>
        /// The live options window that owns the page, so the vanilla buttons can
        /// be used as the style source. The component sits on an ancestor of the
        /// cloned page; the name lookup is only a fallback.
        /// </summary>
        private static UIOptionWindow FindWindow(RectTransform page)
        {
            UIOptionWindow window = page == null ? null : page.GetComponentInParent<UIOptionWindow>(true);
            if (window != null)
            {
                return window;
            }

            GameObject found = FindObject("Top Windows/Option Window", "Option Window");
            return found == null ? null : found.GetComponent<UIOptionWindow>();
        }

        /// <summary>
        /// Reproduces the "APPLY" / "restore settings" look on our own buttons:
        /// sprite, tint and hover/pressed colours come from the window's UIButton
        /// transitions, the label from its Text. The window's own UIButton is not
        /// cloned, only measured, so its tween/sound behaviour stays out of our
        /// rows.
        /// </summary>
        private static bool AdoptButtonStyle(UIOptionWindow window)
        {
            if (window == null)
            {
                return false;
            }

            UIButton source = window.applyButton != null
                ? window.applyButton
                : window.revertAllButton;
            if (source == null)
            {
                return false;
            }

            UIButton.Transition[] transitions = source.transitions;
            if (transitions != null)
            {
                for (int i = 0; i < transitions.Length; i++)
                {
                    UIButton.Transition transition = transitions[i];
                    if (transition == null)
                    {
                        continue;
                    }

                    Image image = transition.target as Image;
                    if (image == null)
                    {
                        continue;
                    }

                    _buttonTint = transition.normalColor.a > 0.001f ? transition.normalColor : image.color;
                    _buttonSprite = image.sprite;
                    _buttonImageType = image.type;

                    if (transition.mouseoverColor.a > 0.001f)
                    {
                        _buttonHoverTint = transition.mouseoverColor;
                    }

                    if (transition.pressedColor.a > 0.001f)
                    {
                        _buttonPressedTint = transition.pressedColor;
                    }

                    break;
                }
            }

            if (_buttonSprite == null)
            {
                Image image = source.GetComponentInChildren<Image>(true);
                if (image != null)
                {
                    _buttonSprite = image.sprite;
                    _buttonImageType = image.type;
                    if (_buttonTint == null)
                    {
                        _buttonTint = image.color;
                    }
                }
            }

            Text label = source.GetComponentInChildren<Text>(true);
            if (label != null && label.fontSize > 0)
            {
                _buttonTextSize = label.fontSize;
            }

            return _buttonTint != null;
        }

        /// <summary>
        /// Reads the game's checkbox sprite pair from a UIToggle on the cloned
        /// page. Every vanilla checkbox is one Image + Toggle + UIToggle, and
        /// UIToggle.LateUpdate swaps the Image between these two sprites; there
        /// is no child checkmark to copy.
        ///
        /// The page walk is the normal source. If it yields nothing (the page
        /// can still be empty when the window opens), falls back to every
        /// loaded UIToggle, which includes inactive objects and prefab assets.
        /// </summary>
        private static void AdoptToggleSprites(Transform[] roots)
        {
            _toggleOnSprite = null;
            _toggleOffSprite = null;
            _toggleImageColor = null;
            _toggleImageType = Image.Type.Simple;

            int found = 0;

            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null)
                {
                    continue;
                }

                UIToggle[] samples = roots[i].GetComponentsInChildren<UIToggle>(true);
                found += samples.Length;
                if (TakeSprites(samples))
                {
                    LogSprites(found);
                    return;
                }
            }

            UIToggle[] loaded = Resources.FindObjectsOfTypeAll<UIToggle>();
            found += loaded.Length;
            TakeSprites(loaded);
            LogSprites(found);
        }

        private static bool TakeSprites(UIToggle[] samples)
        {
            for (int i = 0; i < samples.Length; i++)
            {
                UIToggle sample = samples[i];
                if (sample == null || sample.onSprite == null || sample.offSprite == null)
                {
                    continue;
                }

                _toggleOnSprite = sample.onSprite;
                _toggleOffSprite = sample.offSprite;

                Image image = sample.image != null ? sample.image : sample.GetComponent<Image>();
                if (image != null)
                {
                    _toggleImageType = image.type;
                    // The sprites are white; only keep a tint that would still
                    // be visible, never an alpha that hides the box.
                    _toggleImageColor = image.color.a > 0.5f ? image.color : Color.white;
                }
                else
                {
                    _toggleImageColor = Color.white;
                }

                return true;
            }

            return false;
        }

        private static void LogSprites(int found)
        {
            // Warning, not Info: the game's disk log only keeps Fatal/Error/
            // Warning, so an Info line here would never be visible.
            Log.LogWarning("[ModSettings] checkbox sprites: " + found + " UIToggle(s) seen, adopted="
                + (_toggleOnSprite != null)
                + (_toggleOnSprite != null ? " (" + _toggleOnSprite.name + " / " + _toggleOffSprite.name + ")" : string.Empty));
        }

        /// <summary>
        /// Clones the vanilla ComboBox once, while the cloned page still holds
        /// it. Every selection row instantiates this hidden template, so the
        /// dropdown keeps the game's own button, arrow, popup, item rows and
        /// scrollbar instead of approximating them.
        /// </summary>
        private static void AdoptDropdownTemplate(Transform[] roots)
        {
            if (_comboBoxTemplate != null)
            {
                return;
            }

            // The cloned page is roots[0]. Its topmost ComboBox is the "Video
            // Resolution" one; GetComponentInChildren alone returns hierarchy
            // order, which is the bottom row, not the one to model.
            GameComboBox sample = TopmostCombo(roots.Length > 0 ? roots[0] : null);
            if (sample == null)
            {
                sample = TopmostCombo(roots);
            }

            if (sample == null)
            {
                GameComboBox[] loaded = Resources.FindObjectsOfTypeAll<GameComboBox>();
                for (int i = 0; i < loaded.Length && sample == null; i++)
                {
                    if (loaded[i] != null)
                    {
                        sample = loaded[i];
                    }
                }
            }

            if (sample == null)
            {
                Log.LogWarning("[ModSettings] no ComboBox on the vanilla page; selections fall back to a cycle button");
                return;
            }

            try
            {
                GameObject template = UnityEngine.Object.Instantiate(sample.gameObject);
                template.name = "modsettings-combo-template";
                template.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(template);
                _comboBoxTemplate = template;

                string caption = sample.mainLabel != null ? sample.mainLabel.text : "?";
                Log.LogWarning("[ModSettings] dropdown template: '" + caption
                    + "' (topmost ComboBox) cloned");
            }
            catch (Exception e)
            {
                Log.LogWarning("[ModSettings] could not clone the vanilla ComboBox: " + e.Message);
            }
        }

        private static GameComboBox TopmostCombo(Transform root)
        {
            if (root == null)
            {
                return null;
            }

            GameComboBox best = null;
            float bestY = float.MinValue;

            GameComboBox[] samples = root.GetComponentsInChildren<GameComboBox>(true);
            for (int i = 0; i < samples.Length; i++)
            {
                GameComboBox candidate = samples[i];
                if (candidate == null)
                {
                    continue;
                }

                // World y, so combos under different parents are comparable.
                float y = candidate.transform.position.y;
                if (best == null || y > bestY)
                {
                    best = candidate;
                    bestY = y;
                }
            }

            return best;
        }

        private static GameComboBox TopmostCombo(Transform[] roots)
        {
            GameComboBox best = null;
            float bestY = float.MinValue;

            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null)
                {
                    continue;
                }

                GameComboBox[] samples = roots[i].GetComponentsInChildren<GameComboBox>(true);
                for (int j = 0; j < samples.Length; j++)
                {
                    GameComboBox candidate = samples[j];
                    if (candidate == null)
                    {
                        continue;
                    }

                    float y = candidate.transform.position.y;
                    if (best == null || y > bestY)
                    {
                        best = candidate;
                        bestY = y;
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Instantiates the vanilla ComboBox template as a selection control.
        /// Returns null when the template is unavailable, so callers can fall
        /// back to the cycle button.
        /// </summary>
        public static GameComboBox Dropdown(
            Transform parent,
            float x,
            float y,
            float width,
            float height,
            string[] options,
            int selectedIndex,
            UnityAction<int> onChanged)
        {
            if (parent == null || options == null || options.Length == 0 || _comboBoxTemplate == null)
            {
                return null;
            }

            GameObject clone;
            try
            {
                clone = UnityEngine.Object.Instantiate(_comboBoxTemplate, parent, false);
            }
            catch (Exception e)
            {
                Log.LogWarning("[ModSettings] could not create a dropdown: " + e.Message);
                return null;
            }

            clone.name = "dropdown";

            RectTransform rect = clone.GetComponent<RectTransform>();
            if (rect != null)
            {
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(x, -y);
                rect.sizeDelta = new Vector2(width, height);
                rect.localScale = Vector3.one;
                rect.localRotation = Quaternion.identity;
            }

            GameComboBox combo = clone.GetComponent<GameComboBox>();
            if (combo == null)
            {
                UnityEngine.Object.Destroy(clone);
                return null;
            }

            // Set before OnEnable so the combo keeps our width and shows the
            // label instead of an editable input field.
            combo.autoWidth = false;
            combo.allowInputText = false;

            DropdownCleanup cleanup = clone.AddComponent<DropdownCleanup>();
            cleanup.Group = combo.dropdownGroup;

            clone.SetActive(true);

            // Option labels are raw (enum names, config values); they must not
            // go through the game's localization table.
            combo.SetTranslator(IdentityText);

            // Keep the popup outside the page's masked scroll view. The vanilla
            // component reparents only its dropdown group while it is open.
            Canvas canvas = parent.GetComponentInParent<Canvas>();
            RectTransform canvasRect = canvas == null ? null : canvas.transform as RectTransform;
            if (canvasRect != null)
            {
                combo.stayOnTop = GameComboBox.EStayOnTop.MoveDropdown;
                combo.targetTransform = canvasRect;
            }
            else
            {
                combo.stayOnTop = GameComboBox.EStayOnTop.None;
            }

            combo.ClearEntries();
            for (int i = 0; i < options.Length; i++)
            {
                combo.AddEntry(new GameComboBox.EntryData(options[i]));
            }

            // Before subscribing: assigning selectedIndex fires the change event.
            combo.selectedIndex = selectedIndex;

            if (onChanged != null)
            {
                combo.onSelectedIndexChange += delegate (int index) { onChanged(index); };
            }

            return combo;
        }

        private static string IdentityText(string text)
        {
            return text;
        }

        private static readonly Vector2 ItemPickerPosition = new Vector2(50f, 350f);
        private static Transform _pickerOriginalParent;
        private static int _pickerOriginalSibling = -1;

        /// <summary>
        /// True when the setting name is an id: "id", "ids", "ItemId",
        /// "ItemIDs", "item_id", "id2"... but not "width" or "grid".
        /// </summary>
        internal static bool LooksLikeId(string name)
        {
            bool plural;
            return FindId(name, out plural);
        }

        /// <summary>True when the matching token is plural ("ids").</summary>
        internal static bool IsPluralId(string name)
        {
            bool plural;
            return FindId(name, out plural) && plural;
        }

        private static bool FindId(string name, out bool plural)
        {
            plural = false;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            int start = 0;
            for (int i = 0; i <= name.Length; i++)
            {
                bool end = i == name.Length;
                bool separator = !end && !char.IsLetterOrDigit(name[i]);
                bool camel = !end && i > start && char.IsUpper(name[i])
                    && (char.IsLower(name[i - 1]) || char.IsDigit(name[i - 1]));

                if (!end && !separator && !camel)
                {
                    continue;
                }

                if (i > start)
                {
                    bool tokenPlural;
                    if (IsIdToken(name, start, i, out tokenPlural))
                    {
                        plural = tokenPlural;
                        return true;
                    }
                }

                if (end)
                {
                    break;
                }

                start = separator ? i + 1 : i;
            }

            return false;
        }

        private static bool IsIdToken(string name, int start, int end, out bool plural)
        {
            plural = false;

            if (end - start < 2)
            {
                return false;
            }

            if (char.ToLowerInvariant(name[start]) != 'i' || char.ToLowerInvariant(name[start + 1]) != 'd')
            {
                return false;
            }

            int i = start + 2;
            if (i < end && char.ToLowerInvariant(name[i]) == 's')
            {
                plural = true;
                i++;
            }

            while (i < end && char.IsDigit(name[i]))
            {
                i++;
            }

            return i == end;
        }

        internal static bool TryGetItemId(object value, out int id)
        {
            id = 0;
            if (value == null)
            {
                return false;
            }

            try
            {
                id = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static string ItemName(int id)
        {
            if (id <= 0)
            {
                return "None";
            }

            try
            {
                if (LDB.items != null)
                {
                    ItemProto proto = LDB.items.Select(id);
                    if (proto != null)
                    {
                        return proto.name + " (" + id.ToString(CultureInfo.InvariantCulture) + ")";
                    }
                }
            }
            catch (Exception)
            {
                // LDB is not ready: show the raw id.
            }

            return id.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Opens the game's item picker and reports the chosen ItemProto.ID.
        /// The picker lives under "In Game", which the options window (under
        /// "Top Windows") covers, so it is moved to Top Windows for the time it
        /// is open and restored when it closes.
        /// </summary>
        internal static void PickItem(UnityAction<int> onPicked)
        {
            try
            {
                if (UIRoot.instance == null)
                {
                    Log.LogWarning("[ModSettings] item picker: no UIRoot");
                    return;
                }

                if (UIRoot.instance.uiGame == null)
                {
                    Log.LogWarning("[ModSettings] item picker: no uiGame");
                    return;
                }

                UIItemPicker picker = UIRoot.instance.uiGame.itemPicker;
                if (picker == null)
                {
                    Log.LogWarning("[ModSettings] item picker: no itemPicker");
                    return;
                }

                // The options window can be opened from the main menu, where
                // the in-game UI has not necessarily created or initialised the
                // picker yet. Both entry points are public on ManualBehaviour.
                if (!picker.created)
                {
                    picker._Create();
                }

                if (!picker.inited)
                {
                    picker._Init(null);
                }

                if (!picker.inited)
                {
                    Log.LogWarning("[ModSettings] item picker: not initialised (GameMain.iconSet not ready?)");
                    return;
                }

                if (picker.active)
                {
                    Log.LogWarning("[ModSettings] item picker: already open");
                    return;
                }

                // The grid is one RawImage with an EventTrigger; make sure it is
                // the raycast target over the selection rectangle, and install
                // the backup pointer handler before opening.
                if (picker.iconImage != null)
                {
                    picker.iconImage.raycastTarget = true;

                    ItemPickerInput input = picker.iconImage.GetComponent<ItemPickerInput>();
                    if (input == null)
                    {
                        input = picker.iconImage.gameObject.AddComponent<ItemPickerInput>();
                    }

                    input.Picker = picker;
                }

                if (picker.selImage != null)
                {
                    picker.selImage.raycastTarget = false;
                }

                ReparentItemPicker();

                UIItemPicker.Popup(ItemPickerPosition, delegate (ItemProto proto)
                {
                    RestoreItemPicker();
                    if (proto != null && onPicked != null)
                    {
                        onPicked(proto.ID);
                    }
                });

                if (picker.active && picker.iconImage != null)
                {
                    ItemPickerInput input = picker.iconImage.GetComponent<ItemPickerInput>();
                    if (input != null)
                    {
                        input.Prime();
                    }
                }

                Log.LogWarning("[ModSettings] item picker: opened=" + UIItemPicker.isOpened);
            }
            catch (Exception e)
            {
                RestoreItemPicker();
                Log.LogWarning("[ModSettings] could not open the item picker: " + e.Message);
            }
        }

        private static void ReparentItemPicker()
        {
            if (_pickerOriginalParent != null)
            {
                return;
            }

            if (UIRoot.instance == null || UIRoot.instance.uiGame == null
                || UIRoot.instance.uiGame.itemPicker == null)
            {
                return;
            }

            // Overlay Canvas is the root of every UI layer, including Top
            // Windows (the options window). As its last child the picker sits
            // above the options window, so its grid receives pointer events.
            Canvas overlay = UIRoot.instance.overlayCanvas;
            if (overlay == null)
            {
                Log.LogWarning("[ModSettings] item picker: Overlay Canvas not found");
                return;
            }

            Transform picker = UIRoot.instance.uiGame.itemPicker.transform;
            _pickerOriginalParent = picker.parent;
            _pickerOriginalSibling = picker.GetSiblingIndex();
            picker.SetParent(overlay.transform, true);
            picker.SetAsLastSibling();
            Log.LogWarning("[ModSettings] item picker: moved under Overlay Canvas (sibling "
                + picker.GetSiblingIndex() + ")");
        }

        private static void RestoreItemPicker()
        {
            if (_pickerOriginalParent == null)
            {
                return;
            }

            try
            {
                if (UIRoot.instance != null && UIRoot.instance.uiGame != null
                    && UIRoot.instance.uiGame.itemPicker != null)
                {
                    Transform picker = UIRoot.instance.uiGame.itemPicker.transform;
                    picker.SetParent(_pickerOriginalParent, true);
                    picker.SetSiblingIndex(_pickerOriginalSibling);
                }
            }
            catch (Exception)
            {
                // The picker is being torn down with the UI; nothing to restore.
            }

            _pickerOriginalParent = null;
            _pickerOriginalSibling = -1;
        }

        public static RectTransform Panel(Transform parent, string name, float x, float y, float width, float height, bool background = false)
        {
            RectTransform rect = Rect(parent, name, x, y, width, height);
            if (background)
            {
                Image image = rect.gameObject.AddComponent<Image>();
                ApplySprite(image, PanelColor);
                image.raycastTarget = false;
            }

            return rect;
        }

        public static Text Label(Transform parent, string text, float x, float y, float width, int size = 0, bool bold = false, Color? color = null)
        {
            int resolved = size > 0 ? size : FontSize;
            RectTransform rect = Rect(parent, "label", x, y, width, resolved + 12f);

            Text label = rect.gameObject.AddComponent<Text>();
            label.font = bold ? BoldFont : Font;
            label.fontSize = resolved;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.color = color ?? TextColor;
            label.text = text;
            label.alignment = TextAnchor.MiddleLeft;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;

            return label;
        }

        /// <summary>
        /// A numeric row in the game's own layout: label on the left, slider at
        /// x=300, and the value written inside the handle so it follows the thumb.
        /// </summary>
        public static Slider SliderRow(Transform parent, string label, float x, float y, float rowWidth, float min, float max, float value, UnityAction<float> onChanged, out Text valueText, out InputField input, out Text derivedText)
        {
            Label(parent, label, x, y, LabelWidth - 10f, FontSize);

            Slider slider = Slider(parent, "slider", x + LabelWidth, y + 10f, ControlWidth, ControlHeight, null);

            // Range and value first, listener last: assigning the value fires
            // onValueChanged, which at build time would write the entry back and
            // emit a phantom change line (and a float round-trip).
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;

            if (onChanged != null)
            {
                slider.onValueChanged.AddListener(onChanged);
            }

            valueText = HandleText(slider.handleRect, value);

            input = NumericField(parent, "input", x + LabelWidth + ControlWidth + InputGap, y + 6f, InputWidth, InputHeight, value, null);

            derivedText = Label(parent, string.Empty, x + DerivedLabelX, y + 10f, DerivedLabelWidth, FontSize - 2);

            return slider;
        }

        /// <summary>
        /// A single-line numeric field. Unity's InputField needs a Text component
        /// and nothing else; the caret is optional and is left out rather than
        /// assembled through private fields.
        /// </summary>
        public static InputField NumericField(Transform parent, string name, float x, float y, float width, float height, float value, UnityAction<string> onEndEdit)
        {
            return TextField(parent, name, x, y, width, height, FormatValue(value), onEndEdit);
        }

        /// <summary>
        /// A single-line free-text field, same chrome as the numeric one. Used for
        /// settings whose type has no dedicated widget (strings, Vector2, ...).
        /// </summary>
        public static InputField TextField(Transform parent, string name, float x, float y, float width, float height, string value, UnityAction<string> onEndEdit = null)
        {
            RectTransform root = Rect(parent, name, x, y, width, height);

            Image background = root.gameObject.AddComponent<Image>();
            ApplySprite(background, new Color(0f, 0f, 0f, 0.43f));
            background.raycastTarget = true;

            RectTransform textRect = Rect(root, "Text", 0f, 0f, 0f, 0f);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(8f, 0f);
            textRect.offsetMax = new Vector2(-8f, 0f);

            Text text = textRect.gameObject.AddComponent<Text>();
            text.font = Font;
            text.fontSize = FontSize - 2;
            text.color = TextColor;
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            InputField field = root.gameObject.AddComponent<InputField>();
            field.textComponent = text;
            field.contentType = InputField.ContentType.Standard;
            field.lineType = InputField.LineType.SingleLine;
            field.characterLimit = 0;
            field.customCaretColor = true;
            field.caretColor = TextColor;
            field.text = value ?? string.Empty;

            if (onEndEdit != null)
            {
                field.onEndEdit.AddListener(onEndEdit);
            }

            return field;
        }

        /// <summary>
        /// The value, drawn inside the handle exactly like the game's percentage
        /// labels: 13 px, 62% white, centred on the thumb.
        /// </summary>
        private static Text HandleText(RectTransform handle, float value)
        {
            if (handle == null)
            {
                return null;
            }

            RectTransform rect = Rect(handle, "value", 0f, 0f, HandleWidth, ControlHeight);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Text text = rect.gameObject.AddComponent<Text>();
            text.font = BoldFont;
            text.fontSize = HandleTextSize;
            text.color = HandleTextColor;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = FormatValue(value);

            return text;
        }

        /// <summary>
        /// The slider exactly as the game builds it: a 20 px bar, a background band
        /// occupying the middle half of that height, a fill area inset 10 px each
        /// side, a 40 px handle spanning the full height, and the value inside it.
        /// </summary>
        public static Slider Slider(Transform parent, string name, float x, float y, float width, float height, UnityAction<float> onChanged)
        {
            RectTransform root = Rect(parent, name, x, y, width, height);

            RectTransform background = Rect(root, "Background", 0f, 0f, 0f, 0f);
            background.anchorMin = new Vector2(0f, 0.25f);
            background.anchorMax = new Vector2(1f, 0.75f);
            background.pivot = new Vector2(0.5f, 0.5f);
            background.anchoredPosition = Vector2.zero;
            background.sizeDelta = Vector2.zero;

            Image backgroundImage = background.gameObject.AddComponent<Image>();
            ApplySprite(backgroundImage, TrackColor);
            backgroundImage.raycastTarget = true;

            RectTransform fillArea = Rect(root, "Fill Area", 0f, 0f, 0f, 0f);
            fillArea.anchorMin = new Vector2(0f, 0.25f);
            fillArea.anchorMax = new Vector2(1f, 0.75f);
            fillArea.pivot = new Vector2(0.5f, 0.5f);
            fillArea.anchoredPosition = new Vector2(-5f, 0f);
            fillArea.sizeDelta = new Vector2(-20f, 0f);

            RectTransform fill = Rect(fillArea, "Fill", 0f, 0f, 10f, 0f);
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(0.5f, 1f);
            fill.pivot = new Vector2(0.5f, 0.5f);
            fill.anchoredPosition = Vector2.zero;
            fill.sizeDelta = new Vector2(10f, 0f);

            Image fillImage = fill.gameObject.AddComponent<Image>();
            ApplySprite(fillImage, FillColor);
            fillImage.raycastTarget = true;

            RectTransform handleArea = Rect(root, "Handle Slide Area", 0f, 0f, 0f, 0f);
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.pivot = new Vector2(0.5f, 0.5f);
            handleArea.anchoredPosition = Vector2.zero;
            handleArea.sizeDelta = new Vector2(-HandleWidth, 0f);

            RectTransform handle = Rect(handleArea, "Handle", 0f, 0f, HandleWidth, 0f);
            handle.anchorMin = new Vector2(0.5f, 0f);
            handle.anchorMax = new Vector2(0.5f, 1f);
            handle.pivot = new Vector2(0.5f, 0.5f);
            handle.anchoredPosition = Vector2.zero;
            handle.sizeDelta = new Vector2(HandleWidth, 0f);

            Image handleImage = handle.gameObject.AddComponent<Image>();
            ApplySprite(handleImage, HandleColor);
            handleImage.raycastTarget = true;

            Slider slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.transition = Selectable.Transition.None;
            slider.wholeNumbers = false;

            return slider;
        }

        /// <summary>
        /// A boolean row in the game's layout: label on the left, the 40x40
        /// checkbox at the control column.
        /// </summary>
        public static Toggle ToggleRow(Transform parent, string label, float x, float y, float rowWidth, bool value, UnityAction<bool> onChanged)
        {
            Label(parent, label, x, y + 7f, LabelWidth - 10f, FontSize);
            return CheckBox(parent, x + LabelWidth, y, value, onChanged);
        }

        /// <summary>
        /// A bare checkbox at an absolute position, for rows whose label is drawn
        /// by the caller instead of by <see cref="ToggleRow"/>.
        ///
        /// Reproduces the vanilla CheckBox: one 40x40 Image whose sprite is
        /// checkbox-off or checkbox-on. When the game's sprites could not be
        /// adopted, falls back to a tinted box with a separate checkmark Image.
        /// </summary>
        public static Toggle CheckBox(Transform parent, float x, float y, bool value, UnityAction<bool> onChanged)
        {
            RectTransform root = Rect(parent, "CheckBox", x, y, CheckBoxSize, CheckBoxSize);

            Image image = root.gameObject.AddComponent<Image>();
            image.raycastTarget = true;

            Toggle toggle = root.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = image;
            toggle.transition = Selectable.Transition.None;

            Sprite on = _toggleOnSprite;
            Sprite off = _toggleOffSprite;

            if (on != null && off != null)
            {
                image.sprite = value ? on : off;
                image.type = _toggleImageType;
                image.color = _toggleImageColor ?? Color.white;
                image.preserveAspect = false;

                // Unity's Toggle fades its graphic out when off, which would hide
                // the off sprite. The vanilla checkbox leaves graphic null and
                // swaps the sprite instead, so do the same.
                toggle.graphic = null;

                Image capturedImage = image;
                toggle.onValueChanged.AddListener((UnityAction<bool>)delegate (bool isOn)
                {
                    capturedImage.sprite = isOn ? on : off;
                });
            }
            else
            {
                // Transparent hit area; the visible box and check are children so
                // the checkmark can be toggled independently.
                ApplySprite(image, new Color(1f, 1f, 1f, 0f));

                RectTransform box = Rect(root, "box", 8f, 8f, CheckBoxSize - 16f, CheckBoxSize - 16f);
                Image background = box.gameObject.AddComponent<Image>();
                ApplySprite(background, ToggleColor);
                background.raycastTarget = false;

                RectTransform checkmark = Rect(box, "Checkmark", 5f, 5f, CheckBoxSize - 26f, CheckBoxSize - 26f);
                Image check = checkmark.gameObject.AddComponent<Image>();
                ApplySprite(check, CheckColor);
                check.raycastTarget = false;

                toggle.graphic = check;
            }

            toggle.isOn = value;

            if (onChanged != null)
            {
                toggle.onValueChanged.AddListener(onChanged);
            }

            return toggle;
        }

        public static Button Button(Transform parent, string label, float x, float y, float width, float height, UnityAction onClick, bool active = false)
        {
            RectTransform root = Rect(parent, "button", x, y, width, height);

            Image background = root.gameObject.AddComponent<Image>();
            if (_buttonSprite != null)
            {
                background.sprite = _buttonSprite;
                background.type = _buttonImageType;
                background.color = active ? ButtonActiveColor : ButtonColor;
            }
            else
            {
                ApplySprite(background, active ? ButtonActiveColor : ButtonColor);
            }

            Button button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.ColorTint;

            // ColorTint multiplies the graphic, so the vanilla hover/pressed
            // colours become ratios over the vanilla normal colour.
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Ratio(_buttonHoverTint, ButtonColor, 1.12f);
            colors.pressedColor = Ratio(_buttonPressedTint, ButtonColor, 0.82f);
            button.colors = colors;

            int labelSize = _buttonTextSize > 0 ? _buttonTextSize : FontSize;
            // The label is plain white: the adopted vanilla text tint made the
            // small nav captions hard to read on the darker button.
            Label(root, label, 8f, 0f, width - 16f, labelSize, false, Color.white);

            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }

            return button;
        }

        /// <summary>
        /// Multiplicative factor that turns <paramref name="baseColor"/> into the
        /// adopted hover/pressed colour. Falls back to the previous fixed factor
        /// when the vanilla transition carries no colour.
        /// </summary>
        private static Color Ratio(Color? target, Color baseColor, float fallback)
        {
            if (!target.HasValue || target.Value.a <= 0.001f)
            {
                return new Color(fallback, fallback, fallback, 1f);
            }

            Color value = target.Value;
            return new Color(
                baseColor.r > 0.001f ? Mathf.Clamp01(value.r / baseColor.r) : fallback,
                baseColor.g > 0.001f ? Mathf.Clamp01(value.g / baseColor.g) : fallback,
                baseColor.b > 0.001f ? Mathf.Clamp01(value.b / baseColor.b) : fallback,
                1f);
        }

        /// <summary>
        /// A vertical scroll view with a masked viewport and a top-anchored
        /// content rect the caller sizes to its own height.
        /// </summary>
        public static ScrollRect ScrollView(Transform parent, string name, float x, float y, float width, float height, out RectTransform content)
        {
            RectTransform root = Rect(parent, name, x, y, width, height);

            RectTransform viewport = Rect(root, "viewport", 0f, 0f, width, height);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.pivot = new Vector2(0f, 1f);
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<RectMask2D>();

            // A raycast target is what lets the drag start; transparent enough to
            // be invisible.
            Image catcher = viewport.gameObject.AddComponent<Image>();
            catcher.sprite = White;
            catcher.color = new Color(0f, 0f, 0f, 0.001f);
            catcher.raycastTarget = true;

            content = Rect(viewport, "content", 0f, 0f, width, height);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, height);

            ScrollRect scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.inertia = false;

            return scroll;
        }

        public static Image SolidImage(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            RectTransform rect = Rect(parent, name, x, y, width, height);

            Image image = rect.gameObject.AddComponent<Image>();
            ApplySprite(image, color);
            image.raycastTarget = false;

            return image;
        }

        private static Transform[] BuildRoots(RectTransform page)
        {
            List<Transform> roots = new List<Transform>();
            roots.Add(page);

            string[] paths =
            {
                "Top Windows/Option Window/details",
                "Option Window/details",
                "Top Windows/Option Window",
                "Option Window"
            };

            for (int i = 0; i < paths.Length; i++)
            {
                GameObject found = FindObject(paths[i]);
                if (found != null && found.transform != page)
                {
                    roots.Add(found.transform);
                }
            }

            return roots.ToArray();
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

        private static T FindIn<T>(Transform[] roots) where T : Component
        {
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null)
                {
                    continue;
                }

                T found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>
        /// Takes the tint from any Image; the sprite is only recorded when the game
        /// actually uses one. A vanilla slider uses none, so requiring a sprite here
        /// discarded every colour it had.
        /// </summary>
        private static void Adopt(Image source, ref Color? tint)
        {
            if (source == null)
            {
                return;
            }

            tint = source.color;
        }

        private static void ApplySprite(Image image, Color color)
        {
            image.sprite = White;
            image.type = Image.Type.Simple;
            image.color = color;
        }

        private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            GameObject go = new GameObject(name);
            RectTransform rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static string FormatValue(float value)
        {
            return value.ToString("0.0##", System.Globalization.CultureInfo.CurrentCulture);
        }

        private static Font LoadBuiltinFont()
        {
            string[] candidates = { "LegacyRuntime.ttf", "Arial.ttf" };
            for (int i = 0; i < candidates.Length; i++)
            {
                try
                {
                    Font font = Resources.GetBuiltinResource<Font>(candidates[i]);
                    if (font != null)
                    {
                        return font;
                    }
                }
                catch (Exception)
                {
                    // The asset name differs between Unity versions; try the next.
                }
            }

            return null;
        }
    }
}
