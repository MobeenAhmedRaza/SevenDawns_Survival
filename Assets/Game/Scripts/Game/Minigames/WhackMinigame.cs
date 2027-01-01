using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Whack: something comes through one of the gaps for a moment; hit it before it gets in.
    /// The grille has nine gaps. Settings: hits (needed), misses (allowed through), up_ms (how long each stays),
    /// gap_ms (pause between them). Score: 1 = held them off, 0 = not.
    /// </summary>
    public class WhackMinigame : IMinigame
    {
        const int Side = 3;                                  // gaps along each side of VENT_GRILLE_PANEL_3X3
        const float RiseSeconds = 0.12f, FlashSeconds = 0.25f;

        MinigameShell shell;
        RectTransform[] hands;
        Image[] flashes;
        readonly float[] flashLeft = new float[Side * Side];
        TextMeshProUGUI status;
        System.Random random;
        int hitsNeeded, missesAllowed;
        float upSeconds, gapSeconds, timer, rise;

        public int Hits { get; private set; }
        public int Misses { get; private set; }

        /// <summary>The gap something is coming through now, or -1.</summary>
        public int Up { get; private set; } = -1;

        public void Init(MinigameShell shell)
        {
            this.shell = shell;
            random = new System.Random(shell.Seed);
            hitsNeeded = Mathf.Max(1, shell.Setting("hits", 8));
            missesAllowed = Mathf.Max(0, shell.Setting("misses", 3));
            upSeconds = Mathf.Max(200, shell.Setting("up_ms", 900)) / 1000f;
            gapSeconds = Mathf.Max(50, shell.Setting("gap_ms", 350)) / 1000f;
            timer = 0.6f;

            status = Ui.Label("Status", shell.Area, "", 42, 0f, 0.92f, 1f, 1f, Ui.Accent);
            status.fontStyle = FontStyles.Bold;
            var area = shell.Area.rect.size;
            var vent = Art.Sized("Vent", shell.Area, "VENT_GRILLE_PANEL_3X3", 0.5f, 0.45f, Vector2.one * Mathf.Min(area.x, area.y * 0.9f)).transform;
            hands = new RectTransform[Side * Side];
            flashes = new Image[hands.Length];
            for (var i = 0; i < hands.Length; i++)
            {
                int index = i, x = i % Side, y = i / Side;
                // The whole plate can be tapped; the hand shows only inside the opening in it.
                var plate = Ui.Panel("Gap_" + i, vent, Color.clear, (x + 0.02f) / Side, (y + 0.02f) / Side, (x + 0.98f) / Side, (y + 0.98f) / Side,
                    blocksTaps: true);
                plate.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() => Smack(index));
                var opening = Ui.Rect("Opening", plate.transform, 0.13f, 0.13f, 0.87f, 0.87f);
                opening.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
                hands[i] = Art.Picture("Hand", opening, "VENT_GRABBING_HAND", 0f, 0f, 1f, 1f).rectTransform;
                hands[i].gameObject.SetActive(false);
                flashes[i] = Art.Picture("Flash", plate.transform, "VENT_HIT_FLASH", 0f, 0f, 1f, 1f);
                flashes[i].color = Color.clear;
            }
            Redraw();
        }

        public void Tick(float seconds)
        {
            for (var i = 0; i < flashes.Length; i++)
            {
                flashLeft[i] = Mathf.Max(0f, flashLeft[i] - seconds);
                flashes[i].color = new Color(1f, 1f, 1f, flashLeft[i] / FlashSeconds);
            }
            if (Up >= 0)
            {
                // The hand pushes up into the opening from below.
                rise = Mathf.Min(1f, rise + seconds / RiseSeconds);
                hands[Up].anchorMin = new Vector2(0f, rise - 1f);
                hands[Up].anchorMax = new Vector2(1f, rise);
            }
            if ((timer -= seconds) > 0f) return;

            if (Up >= 0)
            {
                // It stayed up for its whole time: it got through.
                Misses++;
                Feedback.Miss();
                Hide();
                Redraw();
                if (Misses > missesAllowed) shell.Finish(new MinigameResult(false, 0));
            }
            else
            {
                Up = random.Next(hands.Length);
                rise = 0f;
                hands[Up].anchorMin = new Vector2(0f, -1f);
                hands[Up].anchorMax = new Vector2(1f, 0f);
                hands[Up].gameObject.SetActive(true);
                timer = upSeconds;
            }
        }

        public MinigameResult TimeUp() => new MinigameResult(false, 0);

        public void Smack(int index)
        {
            if (shell.IsOver || index != Up) return;
            Hits++;
            Feedback.Hit();
            flashLeft[index] = FlashSeconds;
            Hide();
            Redraw();
            if (Hits >= hitsNeeded) shell.Finish(new MinigameResult(true, 1));
        }

        void Hide()
        {
            hands[Up].gameObject.SetActive(false);
            Up = -1;
            timer = gapSeconds;
        }

        void Redraw() =>
            status.text = "HITS " + Hits + " / " + hitsNeeded + "     GOT IN " + Misses + " / " + (missesAllowed + 1);
    }
}
