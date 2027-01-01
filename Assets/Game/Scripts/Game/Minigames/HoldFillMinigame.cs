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
        // The straight part of JUGS_CLEAR_JUG, as fractions of its canvas: 0% is the bottom, 100% is under the neck.
        const float JugLeft = 0.135f, JugRight = 0.68f, JugBottom = 0.08f, JugTop = 0.66f;
        const float Floor = JugBottom + 0.045f;   // where water starts to show: the jug's round base hides the rest
        const float SplashSeconds = 0.6f;

        MinigameShell shell;
        RectTransform fill, band, stream;
        Image splash;
        float splashLeft;
        TextMeshProUGUI status;
        System.Random random;
        int jugsNeeded, spillsAllowed;
        float speed, bandWidth;
        bool holding;

        static readonly Color Water = new Color(0.25f, 0.62f, 0.95f, 0.8f);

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

            // The tap is hung so that its spout is over the neck of the jug.
            var size = shell.Area.rect.height * 0.57f;
            var jug = Ui.Rect("Jug", shell.Area, 0.5f, 0.09f, 0.5f, 0.09f);
            jug.pivot = new Vector2(0.5f, 0.05f);
            jug.sizeDelta = Vector2.one * size;
            const float neck = 0.42f, tap = 0.44f;
            stream = Ui.Panel("Stream", jug, Water, neck - 0.025f, JugBottom, neck + 0.025f, 1f).rectTransform;
            fill = Ui.Panel("Fill", jug, Water, JugLeft, Floor, JugRight, Floor).rectTransform;
            Art.Picture("Glass", jug, "JUGS_CLEAR_JUG", 0f, 0f, 1f, 1f);
            band = Art.Picture("Band", jug, "JUGS_FILL_BAND", 0f, 0f, 1f, 1f).rectTransform;
            band.GetComponent<Image>().preserveAspect = false;
            Art.Picture("Tap", jug, "JUGS_ROOF_TANK_TAP", neck - 0.81f * tap, 0.96f, neck + 0.19f * tap, 0.96f + tap);
            splash = Art.Picture("Splash", jug, "JUGS_SPILL_SPLASH", neck - 0.4f, 0.62f, neck + 0.4f, 1.3f);
            splash.color = Color.clear;
            Ui.Label("HoldHint", shell.Area, "HOLD, THEN LET GO IN THE GREEN", 40, 0.05f, 0f, 0.95f, 0.07f);
            NextJug();
        }

        public void Tick(float seconds)
        {
            if (holding)
            {
                Level += speed * seconds;
                if (Level >= 100f) Spill();
            }
            fill.anchorMax = new Vector2(JugRight, Mathf.Max(Floor, Height(Level)));
            stream.anchorMin = new Vector2(stream.anchorMin.x, Height(Level));
            stream.gameObject.SetActive(holding);
            splashLeft = Mathf.Max(0f, splashLeft - seconds);
            splash.color = new Color(1f, 1f, 1f, splashLeft / SplashSeconds);
        }

        // How far up the jug's canvas a level is drawn.
        static float Height(float level) => Mathf.Lerp(JugBottom, JugTop, level / 100f);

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
            splashLeft = SplashSeconds;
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
            // The band is drawn 57 pixels high on a 512 canvas, centred 55% of the way up it.
            var height = (Height(BandHigh) - Height(BandLow)) * 512f / 57f;
            var bottom = (Height(BandHigh) + Height(BandLow)) / 2f - 0.55f * height;
            band.anchorMin = new Vector2(0f, bottom);
            band.anchorMax = new Vector2(1f, bottom + height);
            Redraw();
        }

        void Redraw() =>
            status.text = "JUGS " + Jugs + " / " + jugsNeeded + "     SPILLS LEFT " + Mathf.Max(0, spillsAllowed - Spills);
    }
}
