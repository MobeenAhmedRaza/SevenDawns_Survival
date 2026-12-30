using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Timing ring: tap anywhere while the needle is inside the bright arc.
    /// Settings: hits, misses (slips allowed), speed and speed_step (degrees a second), arc (degrees).
    /// </summary>
    public class TimingRingMinigame : IMinigame
    {
        const int DotCount = 72;

        MinigameShell shell;
        Image[] dots;
        RectTransform needle;
        TextMeshProUGUI counter, slips;
        float radius;

        public TimingRing Ring { get; private set; }

        public void Init(MinigameShell shell)
        {
            this.shell = shell;
            Ring = new TimingRing(shell.Setting("hits", 3), shell.Setting("misses", 2), shell.Setting("speed", 170),
                shell.Setting("speed_step", 35), shell.Setting("arc", 44), shell.Seed);

            // The whole play area is the button, so the touch target is as large as it can be.
            PointerPad.Cover(shell.Area).Down = _ => Tap();

            var size = shell.Area.rect.size;
            radius = Mathf.Min(size.x, size.y) * 0.42f;
            var centre = Ui.Rect("Ring", shell.Area, 0.5f, 0.5f, 0.5f, 0.5f);

            dots = new Image[DotCount];
            for (var i = 0; i < DotCount; i++)
            {
                dots[i] = Ui.Panel("Dot", centre, Ui.SlateLight, 0.5f, 0.5f, 0.5f, 0.5f);
                dots[i].rectTransform.anchoredPosition = Polar(i * 360f / DotCount);
                dots[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -i * 360f / DotCount);
            }

            needle = Ui.Panel("Needle", centre, Color.white, 0.5f, 0.5f, 0.5f, 0.5f).rectTransform;
            needle.sizeDelta = new Vector2(26f, 90f);

            counter = Ui.Label("Counter", shell.Area, "", 150, 0.25f, 0.45f, 0.75f, 0.60f);
            counter.fontStyle = FontStyles.Bold;
            slips = Ui.Label("Slips", shell.Area, "", 38, 0.25f, 0.39f, 0.75f, 0.45f, Ui.Muted);
            Ui.Label("TapHint", shell.Area, "TAP", 44, 0.3f, 0.02f, 0.7f, 0.08f, Ui.Muted);
            Redraw();
        }

        public void Tick(float seconds)
        {
            Ring.Advance(seconds);
            needle.anchoredPosition = Polar(Ring.Angle);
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

        // 0 degrees is the top of the ring, and angles grow clockwise.
        Vector2 Polar(float degrees)
        {
            var radians = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * radius;
        }

        void Redraw()
        {
            for (var i = 0; i < DotCount; i++)
            {
                var inTarget = Mathf.Abs(Mathf.DeltaAngle(i * 360f / DotCount, Ring.Target)) <= Ring.Arc / 2f;
                dots[i].color = inTarget ? Ui.Accent : Ui.SlateLight;
                dots[i].rectTransform.sizeDelta = inTarget ? new Vector2(34f, 60f) : new Vector2(14f, 14f);
            }
            counter.text = Ring.Hits + " / " + Ring.HitsNeeded;
            slips.text = "Slips left: " + Mathf.Max(0, Ring.MissesAllowed - Ring.Misses);
        }
    }
}
