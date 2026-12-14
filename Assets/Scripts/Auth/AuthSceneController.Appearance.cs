using UnityEngine;
using UnityEngine.UI;

namespace PressurePump.Auth
{
    public sealed partial class AuthSceneController
    {
        public void ApplySceneAppearance()
        {
            if (!HasSceneUi) return;

            var background = ui.transform.Find("Background");
            var shell = ui.transform.Find("Layout");
            var branding = shell?.Find("Branding");
            var card = shell?.Find("Card");
            var typeface = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            SetColor(background?.GetComponent<Image>(), backgroundColor);
            var artwork = background?.Find("Background Image")?.GetComponent<Image>();
            if (artwork != null)
            {
                artwork.sprite = backgroundImage;
                artwork.color = backgroundImageColor;
                artwork.enabled = backgroundImage != null;
            }

            var shade = background?.Find("Background Shade")?.GetComponent<Image>();
            if (shade != null)
            {
                shade.color = backgroundShade;
                shade.enabled = backgroundImage != null;
            }

            SetColor(branding?.Find("Accent")?.GetComponent<Image>(), accent);
            SetColor(branding?.Find("Divider")?.GetComponent<Image>(), new Color(accent.r, accent.g, accent.b, .4f));
            ApplyText(branding?.Find("Title")?.GetComponent<Text>(), typeface, textColor);
            SetColor(card?.GetComponent<Image>(), cardColor);
            SetColor(card?.Find("Card Accent")?.GetComponent<Image>(), accent);

            foreach (var form in forms)
            {
                var parent = form.root.transform;
                ApplyText(parent.Find("Heading")?.GetComponent<Text>(), typeface, textColor, headingSize);
                ApplyText(form.note, typeface, muted, bodySize);
                ApplyText(form.status, typeface, muted, bodySize - 1);
                form.statusColor = muted;

                ApplyField(form.email, typeface);
                ApplyField(form.code, typeface);
                ApplyField(form.nick, typeface);
                ApplyField(form.password, typeface);
                ApplyField(form.repeat, typeface);
                ApplyButton(form.primary, typeface, primary: true);
                ApplyButton(form.secondary, typeface, primary: false);
                ApplyButton(form.back, typeface, primary: false);
            }
        }

        private void ApplyField(InputField field, Font typeface)
        {
            if (field == null) return;
            SetColor(field.targetGraphic, fieldColor);
            field.caretColor = accent;
            ApplyText(field.textComponent, typeface, textColor, bodySize);
            ApplyText(field.placeholder as Text, typeface, muted, bodySize);

            string fieldName = field.gameObject.name;
            const string suffix = " Field";
            if (fieldName.EndsWith(suffix, System.StringComparison.Ordinal))
            {
                string labelName = fieldName.Substring(0, fieldName.Length - suffix.Length) + " Label";
                ApplyText(field.transform.parent?.Find(labelName)?.GetComponent<Text>(), typeface, textColor, bodySize);
            }
        }

        private void ApplyButton(Button button, Font typeface, bool primary)
        {
            if (button == null) return;
            SetColor(button.targetGraphic, primary ? accent : fieldColor);
            ApplyText(button.transform.Find("Label")?.GetComponent<Text>(), typeface,
                primary ? PrimaryButtonTextColor() : textColor, bodySize);
        }

        private Color PrimaryButtonTextColor()
        {
            Color linear = accent.linear;
            float luminance = .2126f * linear.r + .7152f * linear.g + .0722f * linear.b;
            return luminance > .23f ? (Color)new Color32(12, 34, 28, 255) : Color.white;
        }

        private static void SetColor(Graphic graphic, Color color)
        {
            if (graphic != null) graphic.color = color;
        }

        private static void ApplyText(Text label, Font typeface, Color color, int size = 0)
        {
            if (label == null) return;
            label.font = typeface;
            label.color = color;
            if (size > 0) label.fontSize = size;
        }
    }
}
