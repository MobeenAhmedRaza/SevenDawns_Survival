using System;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Builds the interface in code from the pieces of the UI kit in Assets/Art/UI Pack. Every position is a fraction of the parent
    /// (0 to 1, y going up), so the layout follows any portrait screen size.
    /// </summary>
    static class Ui
    {
        public static readonly Color Navy = new Color32(0x10, 0x16, 0x28, 0xFF);
        public static readonly Color Slate = new Color32(0x1E, 0x28, 0x46, 0xF0);
        public static readonly Color SlateLight = new Color32(0x35, 0x42, 0x6B, 0xFF);
        public static readonly Color Accent = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
        public static readonly Color Danger = new Color32(0xE2, 0x4A, 0x3F, 0xFF);
        public static readonly Color Good = new Color32(0x24, 0x8A, 0x57, 0xFF);
        public static readonly Color Muted = new Color32(0xA9, 0xB4, 0xCF, 0xFF);
        public static readonly Color Disabled = new Color32(0x4A, 0x52, 0x66, 0xFF);
        public static readonly Color Shade = new Color(0f, 0f, 0f, 0.35f);

        /// <summary>The text size setting: every label is made this much bigger or smaller.</summary>
        public static float TextScale = 1f;

        static readonly float[] TextScales = { 0.86f, 1f, 1.15f };

        public static void UseTextSize(int setting) => TextScale = TextScales[Mathf.Clamp(setting, 0, TextScales.Length - 1)];

        public static readonly Color[] Columns =
        {
            new Color32(0x2B, 0x5F, 0xC7, 0xFF),
            new Color32(0xB3, 0x55, 0x1A, 0xFF),
            new Color32(0x7A, 0x4C, 0xC2, 0xFF),
        };

        public static RectTransform Rect(string name, Transform parent, float x0, float y0, float x1, float y1)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            Place(rect, x0, y0, x1, y1);
            return rect;
        }

        public static void Place(RectTransform rect, float x0, float y0, float x1, float y1)
        {
            rect.anchorMin = new Vector2(x0, y0);
            rect.anchorMax = new Vector2(x1, y1);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static Image Panel(string name, Transform parent, Color color,
            float x0, float y0, float x1, float y1, bool blocksTaps = false)
        {
            var image = Rect(name, parent, x0, y0, x1, y1).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = blocksTaps;
            return image;
        }

        /// <summary>A panel with the kit's rounded, outlined corners. A bigger number makes the corners smaller.</summary>
        public static Image Box(string name, Transform parent, Color color,
            float x0, float y0, float x1, float y1, bool blocksTaps = false, float corners = 1f)
        {
            var image = Panel(name, parent, color, x0, y0, x1, y1, blocksTaps);
            return Slice(image, "UI Blue/button_square_flat", corners);
        }

        /// <summary>Gives an image a picture whose corners keep their shape at any size.</summary>
        public static Image Slice(Image image, string id, float corners = 1f)
        {
            image.sprite = Art.Sprite(id);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = corners;
            return image;
        }

        /// <summary>One of the kit's white icons, in any colour.</summary>
        public static Image Icon(Transform parent, string icon, Color color, float x0, float y0, float x1, float y1)
        {
            var image = Art.Picture("Icon", parent, "Game Icons/" + icon, x0, y0, x1, y1);
            image.color = color;
            return image;
        }

        static TMP_FontAsset headingFont;

        /// <summary>A label in the kit's display font, for titles and buttons.</summary>
        public static TextMeshProUGUI Heading(string name, Transform parent, string text, float size,
            float x0, float y0, float x1, float y1, Color? color = null,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var label = Label(name, parent, text, size, x0, y0, x1, y1, color, align);
            if (headingFont == null) headingFont = Resources.Load<TMP_FontAsset>("Fonts/Heading");
            if (headingFont != null) label.font = headingFont;
            return label;
        }

        public static TextMeshProUGUI Label(string name, Transform parent, string text, float size,
            float x0, float y0, float x1, float y1, Color? color = null,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var label = Rect(name, parent, x0, y0, x1, y1).gameObject.AddComponent<TextMeshProUGUI>();
            label.text = Loc.T(text);
            label.color = color ?? Color.white;
            label.alignment = align;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            // Long or translated text shrinks to fit instead of spilling out of its box.
            label.enableAutoSizing = true;
            label.fontSizeMax = size * TextScale;
            label.fontSizeMin = Mathf.Min(size, 20f);
            return label;
        }

        public static Button Button(string name, Transform parent, string text, Color color, Action onClick,
            float x0, float y0, float x1, float y1, float size = 44f, string icon = null)
        {
            var image = Slice(Panel(name, parent, color, x0, y0, x1, y1, blocksTaps: true),
                "UI Blue/button_rectangle_depth_gradient", size < 32f ? 2f : 1.2f);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() =>
            {
                Sound.Play(Sound.Tap);
                onClick();
            });

            var colors = button.colors;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            button.colors = colors;

            var dark = color.r * 0.299f + color.g * 0.587f + color.b * 0.114f > 0.6f;
            var ink = dark ? Navy : Color.white;
            if (icon != null) Icon(image.transform, icon, ink, 0.05f, 0.24f, 0.19f, 0.84f);
            Heading("Label", image.transform, text, size, icon != null ? 0.21f : 0.05f, 0.16f, 0.95f, 0.94f, ink);
            return button;
        }

        public static TMP_InputField Input(string name, Transform parent, string placeholder, int maxLength,
            float x0, float y0, float x1, float y1)
        {
            var go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
            go.name = name;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            Place(rect, x0, y0, x1, y1);

            var field = go.GetComponent<TMP_InputField>();
            field.characterLimit = maxLength;
            Slice(go.GetComponent<Image>(), "UI Blue/button_square_flat").color = SlateLight;
            field.textComponent.color = field.caretColor = Color.white;
            field.customCaretColor = true;
            field.pointSize = 52f;
            field.textComponent.alignment = TextAlignmentOptions.Center;
            if (field.placeholder is TMP_Text hint)
            {
                hint.text = placeholder;
                hint.color = Muted;
                hint.alignment = TextAlignmentOptions.Center;
            }
            return field;
        }

        /// <summary>Removes everything under a parent, ready for the next screen.</summary>
        public static void Clear(Transform parent)
        {
            for (var i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        /// <summary>A colour that stays the same for a given placeholder art id.</summary>
        public static Color Placeholder(string id, float saturation, float value)
        {
            uint hash = 2166136261;
            foreach (var c in id ?? "") hash = (hash ^ c) * 16777619;
            return Color.HSVToRGB(hash % 360 / 360f, saturation, value);
        }
    }
}
