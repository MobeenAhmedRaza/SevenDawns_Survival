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
        static readonly string[] Cords = { "GENERATOR_CORD_RESTING", "GENERATOR_CORD_MIDWAY", "GENERATOR_CORD_EXTENDED" };
        const float PullSeconds = 0.14f;

        Image fill, cord;
        RectTransform engine;
        float pull;      // counts down after a tap while the cord is out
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

            var area = shell.Area.rect.size;
            var size = Mathf.Min(area.x * 0.92f, area.y * 0.74f);
            engine = Art.Sized("Engine", shell.Area, "GENERATOR_PETROL_GENERATOR_PANEL", 0.5f, 0.44f, Vector2.one * size).rectTransform;
            // The cord comes out of the starter wheel; its foot is in the middle of the bottom of its canvas.
            cord = Art.Sized("Cord", engine, Cords[0], 0.71f, 0.34f, Vector2.one * size * 0.6f);
            cord.rectTransform.pivot = new Vector2(0.5f, 0.04f);

            // The empty meter and its bars share one canvas; the bars run from 116 to 456 of its 512 pixels.
            var meter = Art.Sized("Meter", shell.Area, "GENERATOR_METER_EMPTY", 0.5f, 0.91f, Vector2.one * area.x * 0.84f).transform;
            fill = Art.Picture("Fill", meter, "GENERATOR_METER_FILL", 0f, 0f, 1f, 1f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            Ui.Heading("TapHint", shell.Area, "TAP FAST", 60, 0.05f, 0f, 0.62f, 0.08f, null, TextAlignmentOptions.Left);
            percent = Ui.Heading("Percent", shell.Area, "0%", 60, 0.62f, 0f, 0.95f, 0.08f, Ui.Accent, TextAlignmentOptions.Right);
        }

        public void Tick(float seconds)
        {
            Level = Mathf.Max(0f, Level - drain * seconds);
            fill.fillAmount = (116f + 340f * Level / 100f) / 512f;
            pull = Mathf.Max(0f, pull - seconds);
            cord.sprite = Art.Sprite(Cords[pull <= 0f ? 0 : pull < PullSeconds / 2f ? 1 : 2]);
            engine.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(pull * 90f) * 1.2f * pull / PullSeconds);   // it shudders with each pull
            percent.text = Mathf.RoundToInt(Level) + "%";
        }

        public MinigameResult TimeUp() => new MinigameResult(false, 0);

        public void Tap()
        {
            if (shell.IsOver) return;
            Level = Mathf.Min(100f, Level + gain);
            pull = PullSeconds;
            Haptics.Hit();
            Sound.Play(Sound.Tap);
            if (Level >= 100f) shell.Finish(new MinigameResult(true, 1));
        }
    }
}
