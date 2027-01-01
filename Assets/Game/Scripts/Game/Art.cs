using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Draws pictures by id. An id is a file name in Assets/Art (BG_SHELTER, CHR_ELIAS). A picture that
    /// does not exist is drawn as a flat colour with its id on it, so what is missing is easy to see.
    /// </summary>
    static class Art
    {
        const float BlinkEvery = 3.7f, BlinkSeconds = 0.13f, ArmSwing = 1.3f;

        static ArtLibrary library;

        /// <summary>The sprite for an id, or null if there is no such picture.</summary>
        public static Sprite Sprite(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (library == null) library = ArtLibrary.Load();
            return library == null ? null : library.Find(id);
        }

        /// <summary>The sprite of the first of these ids that exists, or null if none does.</summary>
        public static Sprite First(params string[] ids)
        {
            foreach (var id in ids)
            {
                var sprite = Sprite(id);
                if (sprite != null) return sprite;
            }
            return null;
        }

        /// <summary>A picture fitted inside part of its parent, keeping its shape.</summary>
        public static Image Picture(string name, Transform parent, string id, float x0, float y0, float x1, float y1)
        {
            var image = Ui.Panel(name, parent, Color.white, x0, y0, x1, y1);
            Show(image, id);
            return image;
        }

        /// <summary>A picture of a set size in pixels, with its centre at a point of its parent (0 to 1).</summary>
        public static Image Sized(string name, Transform parent, string id, float x, float y, Vector2 size)
        {
            var image = Picture(name, parent, id, x, y, x, y);
            image.rectTransform.sizeDelta = size;
            return image;
        }

        /// <summary>Puts a picture on an image, or the labelled stand-in, and reports whether it was there.</summary>
        public static bool Show(Image image, string id)
        {
            var sprite = Sprite(id);
            image.sprite = sprite;
            image.preserveAspect = true;
            image.color = sprite != null ? Color.white : Ui.Placeholder(id, 0.5f, 0.45f);
            if (sprite == null) Ui.Label("MissingArt", image.transform, id, 26, 0.02f, 0.02f, 0.98f, 0.98f);
            return sprite != null;
        }

        /// <summary>A picture that fills part of its parent completely; what does not fit is cut off.</summary>
        public static void Crop(Transform parent, string id, float x0, float y0, float x1, float y1)
        {
            var window = Ui.Rect("Window", parent, x0, y0, x1, y1);
            window.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            Cover(Picture("Picture", window, id, 0f, 0f, 1f, 1f));
        }

        /// <summary>Makes an image cover its whole parent without changing its shape.</summary>
        public static void Cover(Image image)
        {
            if (!image.TryGetComponent<UnityEngine.UI.AspectRatioFitter>(out var fitter))
                fitter = image.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            var size = image.sprite != null ? image.sprite.rect.size : new Vector2(9f, 16f);
            fitter.aspectRatio = size.x / size.y;
            fitter.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent;
        }

        /// <summary>The round portrait of a party member or a speaker ("nadia", "Maya"), or null if they have none.</summary>
        public static Image Portrait(Transform parent, string who, float x0, float y0, float x1, float y1)
        {
            var id = (who ?? "").ToUpperInvariant() + "_PORTRAIT";
            return Sprite(id) == null ? null : Picture("Portrait", parent, id, x0, y0, x1, y1);
        }

        // How tall each one is beside an adult, and how the drawing sits on its canvas.
        static float HeightOf(CharacterLook who)
        {
            if (who.look == "fever") return 0.34f;   // lying down
            switch (who.art)
            {
                case "CHR_JUNO": return 0.78f;
                case "CHR_MAYA": return 0.70f;
                case "CHR_BISCUIT": return 0.44f;
                case "CHR_DEAD": return 0.90f;
                case "CHR_VICTOR": return 0.97f;
                case "CHR_NADIA": return 0.96f;
                default: return 1f;
            }
        }

        /// <summary>
        /// Someone standing in a scene, with their feet at a point of the parent. They sway and blink.
        /// A hurt party member is drawn hurt, unless the scene asks for a pose such as running.
        /// </summary>
        public static void Character(Transform parent, string entry, GameState state, float x, float y, float adultHeight, float phase)
        {
            var who = new CharacterLook(entry);
            var memberId = who.Name == "ELIAS" ? GameState.Player : who.Name.ToLowerInvariant();
            var member = state.party.Find(m => m.id == memberId);
            var hurt = member == null || member.health >= 3 ? null : who.Name + (member.health == 2 ? "_WEAK" : "_CRITICAL");

            var whole = who.IsPose ? who.PictureId : Sprite(hurt) != null ? hurt : Sprite(who.Name + "_BODY") != null ? null : who.art;
            var size = whole != null && Sprite(whole) != null ? Sprite(whole).rect.size : new Vector2(600f, 1200f);
            var height = adultHeight * HeightOf(who);

            var root = Ui.Rect("Character_" + who.art, parent, x, y, x, y);
            root.pivot = new Vector2(0.5f, 0f);
            root.sizeDelta = new Vector2(height * size.x / size.y, height);
            if (whole != null) Picture("Figure", root, whole, 0f, 0f, 1f, 1f);
            else Puppet(root, who, memberId == GameState.Player && state.HasFlag("scratched"), phase);
            Fx.Bob(root, 5f, 3.2f, phase);
        }

        // The cut-out parts share one canvas, so laid on top of each other they make the whole figure.
        static void Puppet(RectTransform root, CharacterLook who, bool scratched, float phase)
        {
            Image Part(string name) => Picture(name, root, who.Name + "_" + name, 0f, 0f, 1f, 1f);

            Part("LEFT_LEG");
            Part("RIGHT_LEG");
            var left = Part("LEFT_ARM").rectTransform;
            var right = Part("RIGHT_ARM").rectTransform;
            if (scratched) Picture("Scratch", right, who.Name + "_SCRATCH", 0f, 0f, 1f, 1f);
            Part("BODY");
            var head = Part(who.look.Length > 0 ? who.look.ToUpperInvariant() : "HEAD");
            left.pivot = new Vector2(0.67f, 0.70f);    // the shoulders
            right.pivot = new Vector2(0.33f, 0.70f);

            var open = head.sprite;
            var shut = who.look.Length > 0 ? open : Sprite(who.Name + "_BLINK") ?? open;
            var t = phase * 1.7f;
            Fx.Run(dt =>
            {
                if (head == null) return false;
                t += dt;
                head.sprite = t % BlinkEvery < BlinkSeconds ? shut : open;
                var swing = Mathf.Sin(t * 1.6f) * ArmSwing;
                left.localRotation = Quaternion.Euler(0f, 0f, swing);
                right.localRotation = Quaternion.Euler(0f, 0f, -swing);
                return true;
            });
        }
    }
}
