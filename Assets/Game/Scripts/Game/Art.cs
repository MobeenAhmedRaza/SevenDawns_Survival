using System.Collections.Generic;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Finds art by id. A sprite saved as Resources/Art/&lt;id&gt; (for example Art/BG_SHELTER or
    /// Art/CHR_ELIAS) is used as soon as it exists; until then the game draws a labelled stand-in.
    /// </summary>
    static class Art
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>The sprite for an id, or null if no art has been added for it yet.</summary>
        public static Sprite Sprite(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!cache.TryGetValue(id, out var sprite))
                cache[id] = sprite = Resources.Load<Sprite>("Art/" + id);
            return sprite;
        }

        /// <summary>The sprite of the first of these ids that has art, or null if none has.</summary>
        public static Sprite First(params string[] ids)
        {
            foreach (var id in ids)
            {
                var sprite = Sprite(id);
                if (sprite != null) return sprite;
            }
            return null;
        }

        /// <summary>
        /// A small picture laid over part of a panel (a resource icon, a shop item). Returns null and
        /// draws nothing when none of the ids has art yet, so the caller keeps its text stand-in.
        /// </summary>
        public static Image Icon(Transform parent, float x0, float y0, float x1, float y1, params string[] ids)
        {
            var sprite = First(ids);
            if (sprite == null) return null;
            var image = Ui.Panel("Icon", parent, Color.white, x0, y0, x1, y1);
            image.sprite = sprite;
            image.preserveAspect = true;
            return image;
        }

        /// <summary>Shows the sprite if there is one and reports whether it did.</summary>
        public static bool Show(Image image, string id, bool keepShape = true)
        {
            var sprite = Sprite(id);
            image.sprite = sprite;
            if (sprite == null) return false;
            image.color = Color.white;
            image.preserveAspect = keepShape;
            return true;
        }

        /// <summary>
        /// A standing character: its sprite, or a stand-in figure with a head, a body and eyes.
        /// Either way it sways gently and, as a stand-in, blinks.
        /// </summary>
        public static RectTransform Character(Transform parent, string id, float x0, float y0, float x1, float y1, float phase)
        {
            var root = Ui.Rect("Character_" + id, parent, x0, y0, x1, y1);
            var figure = Ui.Panel("Figure", root, Color.clear, 0f, 0f, 1f, 1f);

            if (!Show(figure, id))
            {
                var colour = Ui.Placeholder(id, 0.6f, 0.6f);
                Ui.Panel("Body", root, colour, 0.12f, 0f, 0.88f, 0.66f);
                var head = Ui.Panel("Head", root, Color.Lerp(colour, Color.white, 0.25f), 0.24f, 0.62f, 0.76f, 0.98f).rectTransform;
                var eyes = Ui.Rect("Eyes", head, 0.18f, 0.42f, 0.82f, 0.62f);
                Ui.Panel("EyeLeft", eyes, Ui.Navy, 0.08f, 0f, 0.32f, 1f);
                Ui.Panel("EyeRight", eyes, Ui.Navy, 0.68f, 0f, 0.92f, 1f);
                Ui.Label("Id", root, id, 28, 0.14f, 0.24f, 0.86f, 0.44f);
                Fx.Blink(eyes, phase * 1.7f);
            }

            Fx.Bob(root, 6f, 3.2f, phase);
            return root;
        }
    }
}
