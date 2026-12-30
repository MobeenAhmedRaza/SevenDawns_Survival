using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Hold to fill: hold to pour, let go inside the marked band. Letting go early wastes the pour;
    /// going over the top spills, and only so many spills are allowed.
    /// Settings: jugs (to fill), spills (allowed), speed (percent a second), band (width of the band,
    /// percent). Score: percent of the jugs filled.
    /// </summary>
    public class HoldFillMinigame : IMinigame
    {
        MinigameShell shell;
        RectTransform fill, band;
        Image fillImage;
        TextMeshProUGUI status;
        System.Random random;
        int jugsNeeded, spillsAllowed;
        float speed, bandWidth;
        bool holding;

        public int Jugs { get; private set; }
        public int Spills { get; private set; }

        /// <summary>0 to 100.</summary>
        public float Level { get; private set; }

        /// <summary>The bottom and top of the band to stop inside.</summary>
        public float BandLow { get; private set; }

        public float BandHigh => BandLow + bandWidth;

        public void Init(MinigameShell shell)
        {
            this.shell = shell;
            random = new System.Random(shell.Seed);
            jugsNeeded = Mathf.Max(1, shell.Setting("jugs", 4));
            spillsAllowed = Mathf.Max(0, shell.Setting("spills", 2));
            speed = Mathf.Max(10, shell.Setting("speed", 70));
            bandWidth = Mathf.Clamp(shell.Setting("band", 16), 4, 60);

            var pad = PointerPad.Cover(shell.Area);
            pad.Down = _ => Press();
            pad.Up = _ => Release();

            status = Ui.Label("Status", shell.Area, "", 42, 0f, 0.92f, 1f, 1f, Ui.Accent);
            status.fontStyle = FontStyles.Bold;
            var jug = Ui.Panel("Jug", shell.Area, Ui.Shade, 0.3f, 0.14f, 0.7f, 0.90f).rectTransform;
            band = Ui.Panel("Band", jug, new Color(0.14f, 0.54f, 0.34f, 0.55f), 0f, 0f, 1f, 0f).rectTransform;
            fillImage = Ui.Panel("Fill", jug, Ui.Columns[0], 0.08f, 0f, 0.92f, 0f);
            fill = fillImage.rectTransform;
            Ui.Label("HoldHint", shell.Area, "HOLD, THEN LET GO IN THE GREEN", 40, 0.05f, 0.02f, 0.95f, 0.11f, Ui.Muted);
            NextJug();
        }

        public void Tick(float seconds)
        {
            if (holding)
            {
                Level += speed * seconds;
                if (Level >= 100f) Spill();
            }
            fill.anchorMax = new Vector2(0.92f, Mathf.Clamp01(Level / 100f));
        }

        public MinigameResult TimeUp() => Result();

        MinigameResult Result() => new MinigameResult(Jugs * 2 >= jugsNeeded, Jugs * 100 / jugsNeeded);

        public void Press()
        {
            if (!shell.IsOver) holding = true;
        }

        public void Release()
        {
            if (shell.IsOver || !holding) return;
            holding = false;

            if (Level >= BandLow && Level <= BandHigh)
            {
                Jugs++;
                Feedback.Hit();
                shell.Flash("Full.", Ui.Good);
                if (Jugs >= jugsNeeded)
                {
                    Redraw();
                    shell.Finish(Result());
                    return;
                }
            }
            else
            {
                shell.Flash(Level < BandLow ? "Not enough." : "Too much.", Color.white);
            }
            NextJug();
        }

        void Spill()
        {
            holding = false;
            Spills++;
            Feedback.Miss();
            shell.Flash("Spilled!", Ui.Danger);
            if (Spills > spillsAllowed)
            {
                Redraw();
                shell.Finish(Result());
                return;
            }
            NextJug();
        }

        // Each jug has its band in a different place, so the hold cannot be learned by rhythm.
        void NextJug()
        {
            Level = 0f;
            BandLow = 45f + (float)random.NextDouble() * (50f - bandWidth);
            band.anchorMin = new Vector2(0f, BandLow / 100f);
            band.anchorMax = new Vector2(1f, BandHigh / 100f);
            Redraw();
        }

        void Redraw() =>
            status.text = "JUGS " + Jugs + " / " + jugsNeeded + "     SPILLS LEFT " + Mathf.Max(0, spillsAllowed - Spills);
    }
}
