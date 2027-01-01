using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Timing ring: tap anywhere while the needle is inside the bright arc.
    /// The node's view "lock" puts the dial on a padlock; otherwise it is on a breaker panel.
    /// Settings: hits, misses (slips allowed), speed and speed_step (degrees a second), arc (degrees).
    /// </summary>
    public class TimingRingMinigame : IMinigame
    {
        const float MarkDegrees = 30f;   // how much of the ring one BREAKER_TARGET_MARK covers

        MinigameShell shell;
        RectTransform needle;
        RectTransform[] marks;
        TextMeshProUGUI counter, slips;

        public TimingRing Ring { get; private set; }

        public void Init(MinigameShell shell)
        {
            this.shell = shell;
            Ring = new TimingRing(shell.Setting("hits", 3), shell.Setting("misses", 2), shell.Setting("speed", 170),
                shell.Setting("speed_step", 35), shell.Setting("arc", 44), shell.Seed);

            // The whole play area is the button, so the touch target is as large as it can be.
            PointerPad.Cover(shell.Area).Down = _ => Tap();

            counter = Ui.Heading("Counter", shell.Area, "", 90, 0.05f, 0.91f, 0.48f, 1f, Ui.Accent, TextAlignmentOptions.Left);
            slips = Ui.Label("Slips", shell.Area, "", 40, 0.48f, 0.91f, 0.95f, 1f, null, TextAlignmentOptions.Right);

            var area = shell.Area.rect.size;
            var size = Mathf.Min(area.x, area.y * 0.82f);
            var isLock = shell.View == "lock";
            var panel = Art.Sized("Panel", shell.Area, isLock ? "LOCK_PANEL" : "BREAKER_PANEL", 0.5f, 0.49f, Vector2.one * size).transform;

            // Dial, marks and needle share one canvas with the hub in its middle, so turning them is enough.
            var dial = Art.Sized("Dial", panel, "BREAKER_DIAL", 0.5f, isLock ? 0.385f : 0.465f, Vector2.one * size * 0.54f).transform;
            marks = new RectTransform[3];
            for (var i = 0; i < marks.Length; i++)
            {
                // The target can be wider than the mark: one in the middle, and the two ends with their
                // inner edges cut off so no outline shows where the three overlap.
                var mark = Art.Picture("Target", dial, "BREAKER_TARGET_MARK", 0f, 0f, 1f, 1f);
                marks[i] = mark.rectTransform;
                if (i == 0) continue;
                mark.type = Image.Type.Filled;
                mark.fillMethod = Image.FillMethod.Horizontal;
                mark.fillOrigin = i == 1 ? 0 : 1;
                mark.fillAmount = 0.565f;
            }
            needle = Art.Picture("Needle", dial, "BREAKER_NEEDLE", 0f, 0f, 1f, 1f).rectTransform;
            Ui.Label("TapHint", shell.Area, "TAP", 44, 0.3f, 0f, 0.7f, 0.06f, Ui.Muted);
            Redraw();
        }

        public void Tick(float seconds)
        {
            Ring.Advance(seconds);
            needle.localRotation = Quaternion.Euler(0f, 0f, -Ring.Angle);
        }

        public MinigameResult TimeUp() => new MinigameResult(false, 0);

        public void Tap()
        {
            if (shell.IsOver) return;
            if (Ring.Tap())
            {
                Feedback.Hit();
                shell.Flash("Click.", Ui.Good);
            }
            else
            {
                Feedback.Miss();
                shell.Flash("Slipped!", Ui.Danger);
            }
            Redraw();

            if (Ring.Won) shell.Finish(new MinigameResult(true, 1));
            else if (Ring.Lost) shell.Finish(new MinigameResult(false, 0));
        }

        void Redraw()
        {
            // 0 degrees is the top of the ring, and angles grow clockwise.
            var spread = Mathf.Max(0f, (Ring.Arc - MarkDegrees) / 2f);
            for (var i = 0; i < marks.Length; i++)
                marks[i].localRotation = Quaternion.Euler(0f, 0f, -Ring.Target + (i == 0 ? 0f : i == 1 ? spread : -spread));
            counter.text = Ring.Hits + " / " + Ring.HitsNeeded;
            slips.text = "Slips left: " + Mathf.Max(0, Ring.MissesAllowed - Ring.Misses);
        }
    }
}
