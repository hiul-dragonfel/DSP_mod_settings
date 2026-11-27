using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DSP_Mod_Settings.Integration
{
    /// <summary>
    /// An InputField whose click handling works like the game's own fields.
    ///
    /// DSP's InputField does not use Unity's built-in text layout to turn a click
    /// into a caret index: it reads the position back from the Text's own mesh
    /// generator (Youthcat.TextGenerator). That generator is only repopulated on
    /// demand when the text component was disabled first — the game's prefab
    /// disables its input text while the field is unfocused and mirrors the value
    /// into a separate label.
    ///
    /// Our fields keep their Text enabled at all times, so the generator can be
    /// empty when the click arrives. Every click then reports index 0: the caret
    /// sits before the first character, and the first typed character lands
    /// there. The same empty generator makes GenerateCaret bail out, which is why
    /// no caret is drawn until the first keystroke rebuilds the text.
    ///
    /// Repopulating before the base handler runs is the same call the game's own
    /// branch makes; it leaves the caret index and the caret geometry correct.
    /// </summary>
    internal sealed class ModInputField : InputField
    {
        public override void OnPointerDown(PointerEventData eventData)
        {
            RefreshTextMetrics();
            base.OnPointerDown(eventData);
        }

        public override void OnSelect(BaseEventData eventData)
        {
            RefreshTextMetrics();
            base.OnSelect(eventData);
        }

        /// <summary>
        /// Rebuilds the Text's mesh generator so the InputField can measure it.
        /// Skipped when the text already uses Unity's legacy layout (the generator
        /// is then unused) or when the rect has no size yet (before first layout).
        /// </summary>
        private void RefreshTextMetrics()
        {
            Text label = textComponent;

            if (label == null || !label.enabled || !label.useMeshGenerator || label.minimalMeshGenerateMode)
            {
                return;
            }

            Vector2 size = label.rectTransform.rect.size;

            if (size.x <= 0f || size.y <= 0f)
            {
                return;
            }

            UnityEngine.UI.Youthcat.TextGenerationSettings settings = label.GetMeshGenerationSettings(size);
            label.meshGenerator.Populate(label.text, ref settings, 1f / label.pixelsPerUnit, null, null);
        }
    }
}
