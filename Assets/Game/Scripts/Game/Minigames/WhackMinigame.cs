using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Whack: something comes through one of the gaps for a moment; hit it before it gets in.
    /// Settings: cols, rows, hits (needed), misses (allowed through), up_ms (how long each stays),
    /// gap_ms (pause between them). Score: 1 = held them off, 0 = not.
    /// </summary>
    public class WhackMinigame : IMinigame
    {
        MinigameShell shell;
        Image[] cells;
        TextMeshProUGUI[] labels;
        TextMeshProUGUI status;
        System.Random random;
        int hitsNeeded, missesAllowed;
        float upSeconds, gapSeconds, timer;

        public int Hits { get; private set; }
        public int Misses { get; private set; }

        /// <summary>The gap something is coming through now, or -1.</summary>
        public int Up { get; private set; } = -1;

        public void Init(MinigameShell shell)
        {
            this.shell = shell;
            random = new System.Random(shell.Seed);
            var cols = Mathf.Clamp(shell.Setting("cols", 3), 2, 4);
            var rows = Mathf.Clamp(shell.Setting("rows", 3), 2, 4);
            hitsNeeded = Mathf.Max(1, shell.Setting("hits", 8));
            missesAllowed = Mathf.Max(0, shell.Setting("misses", 3));
            upSeconds = Mathf.Max(200, shell.Setting("up_ms", 900)) / 1000f;
            gapSeconds = Mathf.Max(50, shell.Setting("gap_ms", 350)) / 1000f;
            timer = 0.6f;

            status = Ui.Label("Status", shell.Area, "", 42, 0f, 0.92f, 1f, 1f, Ui.Accent);
            status.fontStyle = FontStyles.Bold;
            cells = new Image[cols * rows];
            labels = new TextMeshProUGUI[cells.Length];
            for (var i = 0; i < cells.Length; i++)
            {
                int index = i, x = i % cols, y = i / cols;
                var button = Ui.Button("Gap_" + i, shell.Area, "", Ui.Shade, () => Smack(index),
                    (x + 0.05f) / cols, 0.90f * (y + 0.05f) / rows, (x + 0.95f) / cols, 0.90f * (y + 0.95f) / rows, 60f);
                cells[i] = button.GetComponent<Image>();
                labels[i] = button.GetComponentInChildren<TextMeshProUGUI>();
            }
            Redraw();
        }

        public void Tick(float seconds)
        {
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
                Up = random.Next(cells.Length);
                cells[Up].color = Ui.Danger;
                labels[Up].text = "HAND";
                labels[Up].color = Color.white;
                timer = upSeconds;
            }
        }

        public MinigameResult TimeUp() => new MinigameResult(false, 0);

        public void Smack(int index)
        {
            if (shell.IsOver || index != Up) return;
            Hits++;
            Feedback.Hit();
            Hide();
            Redraw();
            if (Hits >= hitsNeeded) shell.Finish(new MinigameResult(true, 1));
        }

        void Hide()
        {
            cells[Up].color = Ui.Shade;
            labels[Up].text = "";
            Up = -1;
            timer = gapSeconds;
        }

        void Redraw() =>
            status.text = "HITS " + Hits + " / " + hitsNeeded + "     GOT IN " + Misses + " / " + (missesAllowed + 1);
    }
}
