using System;
using UnityEngine;
using UnityEngine.UI;

namespace SevenDawns
{
    /// <summary>
    /// The studio's opening: the robot fades in, its name slides out from behind it, and it winks.
    /// Every place and time is measured from the studio's own video, which is 848 by 480 and lasts four seconds.
    /// A tap skips it.
    /// </summary>
    class Splash
    {
        public static readonly Color Paper = new Color32(229, 218, 203, 255);

        const float FadeIn = 0.7f, SlideStart = 0.8f, SlideTime = 1.12f, WinkStart = 2.5f, WinkEnd = 2.83f, End = 4f, FadeOut = 0.35f;
        const float LogoLeft = 72f, LogoRight = 768f;   // the robot's left edge to the end of the name, in the video
        const float NameEdge = 384f, NameLeft = 422.4f, SlideDistance = 385f;

        readonly RectTransform root, stage, studioName;
        readonly CanvasGroup group;
        readonly Image robot, wink;
        readonly Action onEnd;
        float time;

        /// <summary>True until the title may be shown.</summary>
        public bool Covering { get; private set; } = true;

        public Splash(Transform canvas, Action onEnd)
        {
            this.onEnd = onEnd;
            var paper = Ui.Panel("Splash", canvas, Paper, 0f, 0f, 1f, 1f, blocksTaps: true);
            root = paper.rectTransform;
            group = root.gameObject.AddComponent<CanvasGroup>();
            var skip = root.gameObject.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.onClick.AddListener(() => time = Mathf.Max(time, End));

            stage = Ui.Rect("Stage", root, 0.5f, 0.5f, 0.5f, 0.5f);
            stage.sizeDelta = new Vector2(848f, 480f);

            // The name is cut off at the robot's side, so it seems to come out from behind it.
            var window = Put(Ui.Rect("NameWindow", stage, 0f, 1f, 0f, 1f), NameEdge, 120f, 848f - NameEdge, 240f);
            window.gameObject.AddComponent<RectMask2D>();
            studioName = Picture("Name", window, "SPLASH_NAME", NameLeft - NameEdge, 42.4f, 348.8f, 156.1f).rectTransform;
            robot = Picture("Robot", stage, "SPLASH_ROBOT", 69.3f, 119.3f, 295.7f, 239.8f);
            wink = Picture("RobotWink", stage, "SPLASH_ROBOT_WINK", 69.3f, 119.3f, 295.7f, 239.8f);
            Draw();
        }

        static Image Picture(string name, Transform parent, string id, float x, float y, float width, float height)
        {
            var image = Ui.Panel(name, parent, Color.white, 0f, 1f, 0f, 1f);
            image.sprite = Art.Sprite(id);
            image.enabled = image.sprite != null;
            Put(image.rectTransform, x, y, width, height);
            return image;
        }

        /// <summary>Places a piece by its top left corner, the way positions were read from the video.</summary>
        static RectTransform Put(RectTransform rect, float x, float y, float width, float height)
        {
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        /// <summary>Returns false once the splash is gone.</summary>
        public bool Tick(float seconds)
        {
            // The first frames after a launch are slow. Without the limit they would swallow the fade.
            time += Mathf.Min(seconds, 0.05f);
            if (time >= End && Covering)
            {
                Covering = false;
                onEnd();
                group.blocksRaycasts = false;
            }
            if (time < End + FadeOut)
            {
                Draw();
                return true;
            }
            UnityEngine.Object.Destroy(root.gameObject);
            return false;
        }

        void Draw()
        {
            var width = root.rect.width;
            if (width > 0f) stage.localScale = Vector3.one * (width * 0.84f / (LogoRight - LogoLeft));

            robot.color = new Color(1f, 1f, 1f, Mathf.Clamp01(time / FadeIn));
            var winking = time >= WinkStart && time < WinkEnd;
            robot.gameObject.SetActive(!winking);
            wink.gameObject.SetActive(winking);

            var left = 1f - Mathf.Clamp01((time - SlideStart) / SlideTime);
            studioName.anchoredPosition = new Vector2(NameLeft - NameEdge - SlideDistance * left * left * left, studioName.anchoredPosition.y);
            group.alpha = 1f - Mathf.Clamp01((time - End) / FadeOut);
        }
    }
}
