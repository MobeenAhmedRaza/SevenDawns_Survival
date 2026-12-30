using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Graphic = UnityEngine.UI.Graphic;

namespace SevenDawns
{
    /// <summary>
    /// Small animations, stepped once a frame by the game controller. Each one stops by itself when
    /// it is finished or when the object it moves has been destroyed.
    /// </summary>
    static class Fx
    {
        // A step gets the frame time and returns false when the animation is over.
        static readonly List<Func<float, bool>> running = new List<Func<float, bool>>();

        public static void Run(Func<float, bool> step) => running.Add(step);

        public static void Clear() => running.Clear();

        public static void Tick(float seconds)
        {
            for (var i = running.Count - 1; i >= 0; i--)
                if (!running[i](seconds)) running.RemoveAt(i);
        }

        /// <summary>Shows a caption one word at a time. Returns a function that shows the rest at once.</summary>
        public static Func<bool> Reveal(TMP_Text label, float wordsPerSecond)
        {
            label.ForceMeshUpdate();
            var total = label.textInfo.wordCount;
            var shown = 0f;
            var done = total == 0;
            label.maxVisibleWords = 0;

            Run(dt =>
            {
                if (label == null || done) return false;
                shown += wordsPerSecond * dt;
                label.maxVisibleWords = Mathf.Min(total, (int)shown + 1);
                done = shown >= total;
                if (done) label.maxVisibleWords = 99999;
                return !done;
            });

            // Returns true if there was anything left to show.
            return () =>
            {
                if (done || label == null) return false;
                done = true;
                label.maxVisibleWords = 99999;
                return true;
            };
        }

        /// <summary>Fades a graphic's alpha, and removes the object at the end if asked.</summary>
        public static void Fade(Graphic graphic, float from, float to, float seconds, bool destroyAtEnd = false)
        {
            var t = 0f;
            SetAlpha(graphic, from);
            Run(dt =>
            {
                if (graphic == null) return false;
                t += dt / seconds;
                SetAlpha(graphic, Mathf.Lerp(from, to, Mathf.Clamp01(t)));
                if (t < 1f) return true;
                if (destroyAtEnd) UnityEngine.Object.Destroy(graphic.gameObject);
                return false;
            });
        }

        /// <summary>Jolts a rect around its resting place, settling as it goes.</summary>
        public static void Shake(RectTransform rect, float pixels, float seconds)
        {
            var left = seconds;
            Run(dt =>
            {
                if (rect == null) return false;
                left -= dt;
                if (left <= 0f)
                {
                    rect.anchoredPosition = Vector2.zero;
                    return false;
                }
                rect.anchoredPosition = UnityEngine.Random.insideUnitCircle * pixels * (left / seconds);
                return true;
            });
        }

        /// <summary>Grows from a little small to full size: a quick pop as something appears.</summary>
        public static void Pop(Transform target, float from = 0.85f, float seconds = 0.18f)
        {
            var t = 0f;
            target.localScale = Vector3.one * from;
            Run(dt =>
            {
                if (target == null) return false;
                t += dt / seconds;
                // Overshoots slightly, then settles.
                var eased = 1f + 0.12f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                target.localScale = Vector3.one * Mathf.Lerp(from, 1f, Mathf.Clamp01(t)) * eased;
                if (t < 1f) return true;
                target.localScale = Vector3.one;
                return false;
            });
        }

        /// <summary>A slow up-and-down sway for a standing character. Runs until the object is gone.</summary>
        public static void Bob(RectTransform rect, float pixels, float period, float phase)
        {
            var home = rect.anchoredPosition;
            var t = phase;
            Run(dt =>
            {
                if (rect == null) return false;
                t += dt;
                rect.anchoredPosition = home + Vector2.up * Mathf.Sin(t / period * Mathf.PI * 2f) * pixels;
                return true;
            });
        }

        /// <summary>Squashes a rect flat for an instant every few seconds: a blink.</summary>
        public static void Blink(RectTransform eyes, float phase)
        {
            var t = phase;
            Run(dt =>
            {
                if (eyes == null) return false;
                t += dt;
                var cycle = t % 3.7f;
                eyes.localScale = new Vector3(1f, cycle < 0.12f ? 0.1f : 1f, 1f);
                return true;
            });
        }

        /// <summary>Stutters a graphic's alpha between two values, like a failing lamp, then leaves it at the last.</summary>
        public static void Flicker(Graphic graphic, float low, float high, float seconds)
        {
            var left = seconds;
            var hold = 0f;
            Run(dt =>
            {
                if (graphic == null) return false;
                left -= dt;
                hold -= dt;
                if (left <= 0f)
                {
                    SetAlpha(graphic, low);
                    return false;
                }
                if (hold <= 0f)
                {
                    SetAlpha(graphic, UnityEngine.Random.value < 0.5f ? low : high);
                    hold = UnityEngine.Random.Range(0.03f, 0.14f);
                }
                return true;
            });
        }

        static void SetAlpha(Graphic graphic, float alpha)
        {
            var colour = graphic.color;
            colour.a = alpha;
            graphic.color = colour;
        }
    }
}
