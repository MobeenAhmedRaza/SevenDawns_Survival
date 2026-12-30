using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Rapid tap: every tap pushes the meter up while it drains by itself. Fill it before the timer ends.
    /// Settings: gain (percent a tap), drain (percent a second). Score: 1 = filled, 0 = not.
    /// </summary>
    public class RapidTapMinigame : IMinigame
    {
        MinigameShell shell;
        RectTransform fill;
        Image fillImage;
        TextMeshProUGUI percent;
        float gain, drain;

        /// <summary>0 to 100.</summary>
        public float Level { get; private set; }

        public void Init(MinigameShell shell)
        {
            this.shell = shell;
            gain = Mathf.Max(1, shell.Setting("gain", 7));
            drain = Mathf.Max(0, shell.Setting("drain", 18));

            // The whole play area is the button.
            PointerPad.Cover(shell.Area).Down = _ => Tap();

            var gauge = Ui.Panel("Gauge", shell.Area, Ui.Shade, 0.35f, 0.16f, 0.65f, 0.94f).rectTransform;
            fillImage = Ui.Panel("Fill", gauge, Ui.Accent, 0.06f, 0.02f, 0.94f, 0.02f);
            fill = fillImage.rectTransform;
            percent = Ui.Label("Percent", shell.Area, "0%", 90, 0.68f, 0.48f, 1f, 0.62f);
            percent.fontStyle = FontStyles.Bold;
            Ui.Label("TapHint", shell.Area, "TAP FAST", 60, 0.1f, 0.02f, 0.9f, 0.12f, Ui.Muted).fontStyle = FontStyles.Bold;
        }

        public void Tick(float seconds)
        {
            Level = Mathf.Max(0f, Level - drain * seconds);
            fill.anchorMax = new Vector2(0.94f, 0.02f + 0.96f * Level / 100f);
            fillImage.color = Color.Lerp(Ui.Danger, Ui.Good, Level / 100f);
            percent.text = Mathf.RoundToInt(Level) + "%";
        }

        public MinigameResult TimeUp() => new MinigameResult(false, 0);

        public void Tap()
        {
            if (shell.IsOver) return;
            Level = Mathf.Min(100f, Level + gain);
            Haptics.Hit();
            Sound.Play(Sound.Tap);
            if (Level >= 100f) shell.Finish(new MinigameResult(true, 1));
        }
    }
}
