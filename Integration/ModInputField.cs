using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// A text field wired the way the game's own input fields are wired.
    ///
    /// DSP's InputField does not measure a click with Unity's text layout: it
    /// reads the caret index back from the Text's mesh generator, and it only
    /// rebuilds that generator on demand when the text component is disabled.
    /// The game's prefab relies on exactly that: its input Text is disabled while
    /// the field is unfocused and the value is shown through a second label.
    ///
    /// A field whose Text stays enabled never takes that branch, so the generator
    /// is empty when the click arrives — GetCharacterIndexFromPosition returns 0
    /// (caret before the first character, first keystroke inserted there) and
    /// GenerateCaret bails out, which is why no caret is drawn until the text is
    /// rebuilt by typing.
    ///
    /// Mirroring the value in an overlay label and toggling the input Text on
    /// focus reproduces the prefab contract, so clicks, double-click word
    /// selection and the caret behave like the game's own fields.
    /// </summary>
    internal sealed class ModInputField : InputField
    {
        private Text _overlay;

        /// <summary>
        /// The label that shows the value while the field is unfocused. It must be
        /// laid out exactly like <see cref="InputField.textComponent"/> so the text
        /// does not shift when focus changes.
        /// </summary>
        public void AttachOverlay(Text overlay)
        {
            _overlay = overlay;
            Sync();
        }

        private void Update()
        {
            Sync();
        }

        // TEMPORARY DIAGNOSTIC — remove once the caret placement is settled.
        private int _diagnosticFrames;

        public override void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);

            Text input = textComponent;

            if (input == null || DSP_Mod_Settings_Plugin.Log == null)
            {
                return;
            }

            Vector2 local = Vector2.zero;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(input.rectTransform, eventData.pointerPressRaycast.screenPosition, eventData.pressEventCamera, out local);

            DSP_Mod_Settings_Plugin.Log.LogInfo("[ModSettings] click local=" + local
                + " caret=" + caretPosition
                + " len=" + text.Length
                + " useGen=" + input.useMeshGenerator
                + " minimal=" + input.minimalMeshGenerateMode
                + " lines=" + input.meshGenerator.lineInfoCount
                + " chars=" + input.meshGenerator.charInfoCount
                + " inputEnabled=" + input.enabled
                + " rect=" + input.rectTransform.rect);

            _diagnosticFrames = 3;
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();

            if (_diagnosticFrames <= 0)
            {
                return;
            }

            _diagnosticFrames--;

            if (_diagnosticFrames > 0)
            {
                return;
            }

            Text input = textComponent;

            if (input == null || DSP_Mod_Settings_Plugin.Log == null)
            {
                return;
            }

            Transform caret = transform.Find("Caret");

            DSP_Mod_Settings_Plugin.Log.LogInfo("[ModSettings] focused=" + isFocused
                + " caret=" + caretPosition
                + " lines=" + input.meshGenerator.lineInfoCount
                + " chars=" + input.meshGenerator.charInfoCount
                + " inputEnabled=" + input.enabled
                + " caretGo=" + (caret != null)
                + " shown='" + input.text + "'");
        }

        private void Sync()
        {
            if (_overlay == null)
            {
                return;
            }

            bool focused = isFocused;
            Text input = textComponent;

            if (!focused)
            {
                _overlay.text = text;
            }

            if (_overlay.enabled == focused)
            {
                _overlay.enabled = !focused;
            }

            if (input != null && input.enabled != focused)
            {
                input.enabled = focused;
            }
        }
    }
}
