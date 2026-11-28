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

        // ------------------------------------------------------------------
        // TEMPORARY DIAGNOSTIC — remove once the caret is understood.
        // Logs the whole click -> focus -> keystroke chain so one session is
        // enough to see where the caret index or the caret geometry goes wrong.
        // ------------------------------------------------------------------

        private bool _wasFocused;
        private int _settleFrames;

        public override void OnPointerDown(PointerEventData eventData)
        {
            Vector2 local = LocalPoint(eventData);
            Trace("down-before local=" + local + " index=" + IndexAt(local));

            base.OnPointerDown(eventData);

            Trace("down-after  local=" + local + " index=" + IndexAt(local));
        }

        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            Trace("select");
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            base.OnDeselect(eventData);
            Trace("deselect");
        }

        public override void OnUpdateSelected(BaseEventData eventData)
        {
            if (!string.IsNullOrEmpty(Input.inputString))
            {
                Trace("key '" + Input.inputString + "'");
            }

            base.OnUpdateSelected(eventData);
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();

            if (isFocused != _wasFocused)
            {
                _wasFocused = isFocused;
                Trace(isFocused ? "activated" : "deactivated");
                _settleFrames = isFocused ? 3 : 0;
                return;
            }

            if (_settleFrames <= 0)
            {
                return;
            }

            _settleFrames--;

            if (_settleFrames == 0)
            {
                Trace("settled");
            }
        }

        private Vector2 LocalPoint(PointerEventData eventData)
        {
            Text input = textComponent;

            if (input == null)
            {
                return Vector2.zero;
            }

            Vector2 local = Vector2.zero;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                input.rectTransform,
                eventData.pointerPressRaycast.screenPosition,
                eventData.pressEventCamera,
                out local);
            return local;
        }

        private string IndexAt(Vector2 local)
        {
            if (textComponent == null)
            {
                return "?";
            }

            return GetCharacterIndexFromPosition(local).ToString();
        }

        private void Trace(string tag)
        {
            if (DSP_Mod_Settings_Plugin.Log == null)
            {
                return;
            }

            Text input = textComponent;
            Transform caret = transform.Find("Caret");

            string generator = "no-text";

            if (input != null)
            {
                generator = input.useMeshGenerator
                    ? "gen lines=" + input.meshGenerator.lineInfoCount + " chars=" + input.meshGenerator.charInfoCount
                    : "legacy lines=" + input.cachedTextGenerator.lineCount;
            }

            DSP_Mod_Settings_Plugin.Log.LogInfo(
                "[ModSettings] " + tag
                + " | frame=" + Time.frameCount
                + " focused=" + isFocused
                + " selected=" + (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
                + " caret=" + caretPosition
                + " anchor=" + selectionAnchorPosition
                + " focus=" + selectionFocusPosition
                + " len=" + text.Length
                + " shown='" + (input != null ? input.text : "?") + "'"
                + " inputOn=" + (input != null && input.enabled)
                + " useGen=" + (input != null && input.useMeshGenerator)
                + " minimal=" + (input != null && input.minimalMeshGenerateMode)
                + " " + generator
                + " caretGo=" + (caret != null)
                + " caretLive=" + (caret != null && caret.gameObject.activeInHierarchy)
                + " caretPos=" + (caret != null ? caret.localPosition.ToString() : "-")
                + " overlayOn=" + (_overlay != null && _overlay.enabled)
                + " rect=" + (input != null ? input.rectTransform.rect.ToString() : "?")
                + " ppu=" + (input != null ? input.pixelsPerUnit : 0f)
                + " canvas=" + (input != null && input.canvas != null));
        }
    }
}
