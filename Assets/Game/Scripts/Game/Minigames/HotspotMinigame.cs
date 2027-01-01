using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Hotspot inspection: a wall of hiding places, a few of which hold something. Those give
    /// themselves away with a brief glint. Each search uses up one of a limited number of tries.
    /// Settings: cols, rows, targets, searches. Score: percent of the targets found.
    /// </summary>
    public class HotspotMinigame : IMinigame
    {
        static readonly string[] Places =
        {
            "Shelf", "Pipe", "Vent", "Crate", "Locker", "Boiler", "Tank", "Hatch",
            "Bench", "Drain", "Cupboard", "Fuse box", "Bunk", "Duct", "Barrel", "Sack",
        };

        const float GlintSeconds = 0.35f;

        MinigameShell shell;
        Image[] panels, pictures, glints;
        TextMeshProUGUI[] labels;
        bool[] target, searched;
        float[] glint, nextGlint;
        TextMeshProUGUI status;
        System.Random random;

        public int Found { get; private set; }
        public int Targets { get; private set; }
        public int SearchesLeft { get; private set; }
        public int Count => panels.Length;

        public bool IsTarget(int index) => target[index];

        public void Init(MinigameShell shell)
        {
            this.shell = shell;
            random = new System.Random(shell.Seed);
            var cols = Mathf.Clamp(shell.Setting("cols", 3), 2, 4);
            var rows = Mathf.Clamp(shell.Setting("rows", 4), 2, 4);
            var count = cols * rows;
            Targets = Mathf.Clamp(shell.Setting("targets", 3), 1, count);
            SearchesLeft = Mathf.Max(Targets, shell.Setting("searches", Targets + 2));

            panels = new Image[count];
            pictures = new Image[count];
            glints = new Image[count];
            labels = new TextMeshProUGUI[count];
            target = new bool[count];
            searched = new bool[count];
            glint = new float[count];
            nextGlint = new float[count];

            for (var left = Targets; left > 0;)
            {
                var pick = random.Next(count);
                if (target[pick]) continue;
                target[pick] = true;
                nextGlint[pick] = 0.6f + (float)random.NextDouble() * 2f;
                left--;
            }

            status = Ui.Label("Status", shell.Area, "", 42, 0f, 0.92f, 1f, 1f, Ui.Accent);
            status.fontStyle = FontStyles.Bold;
            for (var i = 0; i < count; i++)
            {
                int index = i, x = i % cols, y = i / cols;
                var place = Places[i % Places.Length];
                var button = Ui.Button("Spot_" + i, shell.Area, place, Ui.Slate, () => Tap(index),
                    (x + 0.03f) / cols, 0.90f * (y + 0.03f) / rows, (x + 0.97f) / cols, 0.90f * (y + 0.97f) / rows, 32f);
                panels[i] = button.GetComponent<Image>();
                labels[i] = button.GetComponentInChildren<TextMeshProUGUI>();
                Ui.Place(labels[i].rectTransform, 0.04f, 0.07f, 0.96f, 0.25f);
                pictures[i] = Art.Picture("Picture", button.transform, "SEARCH_" + place.ToUpperInvariant().Replace(' ', '_'), 0.1f, 0.25f, 0.9f, 0.95f);
                glints[i] = Art.Picture("Glint", button.transform, "SEARCH_GLINT", 0.55f, 0.5f, 1f, 1f);
                glints[i].color = Color.clear;
            }
            Redraw();
        }

        public void Tick(float seconds)
        {
            for (var i = 0; i < panels.Length; i++)
            {
                if (!target[i] || searched[i]) continue;
                if (glint[i] > 0f)
                {
                    glint[i] -= seconds;
                    glints[i].color = new Color(1f, 1f, 1f, Mathf.Sin(Mathf.Clamp01(glint[i] / GlintSeconds) * Mathf.PI));
                }
                else if ((nextGlint[i] -= seconds) <= 0f)
                {
                    glint[i] = GlintSeconds;
                    nextGlint[i] = 1.6f + (float)random.NextDouble() * 2.2f;
                }
            }
        }

        public MinigameResult TimeUp() => Result();

        MinigameResult Result() => new MinigameResult(Found * 2 >= Targets, Found * 100 / Targets);

        public void Tap(int index)
        {
            if (shell.IsOver || searched[index]) return;
            searched[index] = true;
            SearchesLeft--;
            glints[index].color = Color.clear;

            if (target[index])
            {
                Found++;
                Feedback.Hit();
                panels[index].color = Ui.Good;
                labels[index].text = "FOUND";
                Fx.Pop(Art.Picture("Tick", panels[index].transform, "SEARCH_FOUND_TICK", 0.5f, 0.45f, 1f, 1f).transform);
            }
            else
            {
                Feedback.Miss();
                panels[index].color = Ui.Disabled;
                labels[index].text = "Empty";
                pictures[index].color = new Color(1f, 1f, 1f, 0.3f);
            }
            Redraw();
            if (Found == Targets || SearchesLeft == 0) shell.Finish(Result());
        }

        void Redraw() => status.text = "FOUND " + Found + " / " + Targets + "     SEARCHES LEFT " + SearchesLeft;
    }
}
