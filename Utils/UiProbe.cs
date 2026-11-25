using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using static DSP_Mod_Settings.DSP_Mod_Settings_Plugin;

namespace DSP_Mod_Settings.Utils
{
    /// <summary>
    /// One-shot dump of a live UI subtree into the mod's own log.
    ///
    /// The game's widgets are MonoBehaviours, so their serialized form carries no
    /// readable type tree: the only authoritative description of how a vanilla
    /// row is built — spacing, anchors, sprite names, tints, font sizes, where
    /// the value text sits relative to the handle — is the object graph at
    /// runtime. This walks it once and writes one line per node.
    /// </summary>
    internal static class UiProbe
    {
        private static readonly List<string> Lines = new List<string>();

        public static void Dump(Transform root, string label, int maxDepth = 10)
        {
            if (root == null)
            {
                return;
            }

            Lines.Clear();
            Lines.Add(string.Empty);
            Lines.Add("==== UI PROBE: " + label + " ====");
            Walk(root, 0, maxDepth);

            for (int i = 0; i < Lines.Count; i++)
            {
                Log.LogInfo(Lines[i]);
            }
        }

        private static void Walk(Transform node, int depth, int maxDepth)
        {
            StringBuilder line = new StringBuilder(256);
            line.Append(new string(' ', depth * 2)).Append('[').Append(node.name).Append(']');

            RectTransform rect = node as RectTransform;
            if (rect != null)
            {
                line.Append(" R pos=(").Append(F(rect.anchoredPosition.x)).Append(',').Append(F(rect.anchoredPosition.y)).Append(')')
                    .Append(" size=(").Append(F(rect.sizeDelta.x)).Append(',').Append(F(rect.sizeDelta.y)).Append(')')
                    .Append(" anchor=(").Append(F(rect.anchorMin.x)).Append(',').Append(F(rect.anchorMin.y)).Append(")-(")
                    .Append(F(rect.anchorMax.x)).Append(',').Append(F(rect.anchorMax.y)).Append(')')
                    .Append(" pivot=(").Append(F(rect.pivot.x)).Append(',').Append(F(rect.pivot.y)).Append(')');
            }

            Image image = node.GetComponent<Image>();
            if (image != null)
            {
                line.Append(" Image sprite=").Append(image.sprite != null ? image.sprite.name : "null")
                    .Append(" type=").Append(image.type)
                    .Append(" color=").Append(C(image.color))
                    .Append(" raycast=").Append(image.raycastTarget);
            }

            Text text = node.GetComponent<Text>();
            if (text != null)
            {
                line.Append(" Text=\"").Append(text.text != null && text.text.Length > 40 ? text.text.Substring(0, 40) : text.text)
                    .Append("\" size=").Append(text.fontSize)
                    .Append(" color=").Append(C(text.color))
                    .Append(" style=").Append(text.fontStyle)
                    .Append(" align=").Append(text.alignment)
                    .Append(" font=").Append(text.font != null ? text.font.name : "null");
            }

            Slider slider = node.GetComponent<Slider>();
            if (slider != null)
            {
                line.Append(" Slider min=").Append(F(slider.minValue))
                    .Append(" max=").Append(F(slider.maxValue))
                    .Append(" value=").Append(F(slider.value))
                    .Append(" dir=").Append(slider.direction)
                    .Append(" fill=").Append(slider.fillRect != null ? slider.fillRect.name : "null")
                    .Append(" handle=").Append(slider.handleRect != null ? slider.handleRect.name : "null")
                    .Append(" target=").Append(slider.targetGraphic != null ? slider.targetGraphic.name : "null");
            }

            Toggle toggle = node.GetComponent<Toggle>();
            if (toggle != null)
            {
                line.Append(" Toggle on=").Append(toggle.isOn)
                    .Append(" target=").Append(toggle.targetGraphic != null ? toggle.targetGraphic.name : "null")
                    .Append(" graphic=").Append(toggle.graphic != null ? toggle.graphic.name : "null");
            }

            Button button = node.GetComponent<Button>();
            if (button != null)
            {
                line.Append(" Button target=").Append(button.targetGraphic != null ? button.targetGraphic.name : "null")
                    .Append(" transition=").Append(button.transition);
            }

            if (node.GetComponent<RectMask2D>() != null)
            {
                line.Append(" RectMask2D");
            }

            if (node.GetComponent<Mask>() != null)
            {
                line.Append(" Mask");
            }

            if (node.GetComponent<CanvasGroup>() != null)
            {
                line.Append(" CanvasGroup(alpha=").Append(F(node.GetComponent<CanvasGroup>().alpha)).Append(')');
            }

            if (node.GetComponent<ScrollRect>() != null)
            {
                line.Append(" ScrollRect");
            }

            Lines.Add(line.ToString());

            if (depth >= maxDepth)
            {
                return;
            }

            for (int i = 0; i < node.childCount; i++)
            {
                Walk(node.GetChild(i), depth + 1, maxDepth);
            }
        }

        private static string F(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string C(Color color)
        {
            return "(" + F(color.r) + "," + F(color.g) + "," + F(color.b) + "," + F(color.a) + ")";
        }
    }
}
