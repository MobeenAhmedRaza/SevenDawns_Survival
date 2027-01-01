using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Light code: watch a run of short and long flashes, then send it back with the two buttons.
    /// A wrong press shows the code again, and only so many are allowed.
    /// Settings: length (flashes in the code), misses (allowed). Score: 1 = sent, 0 = not.
    /// </summary>
    public class LightCodeMinigame : IMinigame
    {
        const float ShortSeconds = 0.22f, LongSeconds = 0.75f, GapSeconds = 0.3f, LeadSeconds = 0.7f;

        static readonly Color Dark = new Color(1f, 1f, 1f, 0.12f);

        MinigameShell shell;
        Image beacon, flash;      // the helicopter that sends the code, and the light of the player's own lamp
        float flashLeft;
        TextMeshProUGUI status, entered;
        readonly List<bool> code = new List<bool>();   // true = long
        int showing, pressed, missesAllowed;
        float timer;
        bool lit;

        public int Misses { get; private set; }

        /// <summary>The code to send: true for a long flash, false for a short one.</summary>
        public IReadOnlyList<bool> Code => code;

        /// <summary>True once the code has been shown and the buttons are live.</summary>
        public bool Listening { get; private set; }

        public void Init(MinigameShell shell)
        {
            this.shell = shell;
            var random = new System.Random(shell.Seed);
            var length = Mathf.Clamp(shell.Setting("length", 4), 2, 8);
            missesAllowed = Mathf.Max(0, shell.Setting("misses", 2));
            for (var i = 0; i < length; i++) code.Add(random.Next(2) == 1);
            // A code of all one kind is no test, so the last flash is made to differ if need be.
            if (!code.Contains(true) || !code.Contains(false)) code[length - 1] = !code[0];

            status = Ui.Label("Status", shell.Area, "", 42, 0f, 0.92f, 1f, 1f, Ui.Accent);
            status.fontStyle = FontStyles.Bold;
            beacon = Art.Picture("Helicopter", shell.Area, "SIGNAL_HELICOPTER_LIGHT", 0.1f, 0.60f, 0.9f, 0.94f);
            var lamp = Art.Picture("Lamp", shell.Area, "SIGNAL_ROOF_LAMP", 0.2f, 0.33f, 0.8f, 0.66f);
            flash = Art.Picture("Flash", lamp.transform, "SIGNAL_FLASH", 0f, 0f, 1f, 1f);
            beacon.color = Dark;
            flash.color = Color.clear;
            Ui.Box("EnteredBox", shell.Area, Ui.Slate, 0.2f, 0.245f, 0.8f, 0.325f);
            entered = Ui.Label("Entered", shell.Area, "", 70, 0.05f, 0.245f, 0.95f, 0.325f);
            entered.fontStyle = FontStyles.Bold;
            Ui.Button("ShortButton", shell.Area, "SHORT", Ui.Columns[0], () => Press(false), 0.02f, 0.02f, 0.49f, 0.235f, 60f);
            Ui.Button("LongButton", shell.Area, "LONG", Ui.Columns[1], () => Press(true), 0.51f, 0.02f, 0.98f, 0.235f, 60f);
            Show();
        }

        void Show()
        {
            Listening = false;
            showing = pressed = 0;
            lit = false;
            timer = LeadSeconds;
            Redraw();
        }

        public void Tick(float seconds)
        {
            flashLeft = Mathf.Max(0f, flashLeft - seconds);
            flash.color = flashLeft > 0f ? Color.white : Color.clear;
            if (Listening || (timer -= seconds) > 0f) return;

            if (lit)
            {
                lit = false;
                showing++;
                timer = GapSeconds;
            }
            else if (showing < code.Count)
            {
                lit = true;
                timer = code[showing] ? LongSeconds : ShortSeconds;
                Sound.Play(Sound.Tap);
            }
            else
            {
                Listening = true;
                Redraw();
            }
            beacon.color = lit ? Color.white : Dark;
        }

        public MinigameResult TimeUp() => new MinigameResult(false, 0);

        public void Press(bool isLong)
        {
            if (shell.IsOver || !Listening) return;
            flashLeft = isLong ? LongSeconds : ShortSeconds;

            if (code[pressed] != isLong)
            {
                Misses++;
                Feedback.Miss();
                shell.Flash("Wrong. Watch again.", Ui.Danger);
                if (Misses > missesAllowed) shell.Finish(new MinigameResult(false, 0));
                else Show();
                return;
            }

            pressed++;
            Feedback.Hit();
            Redraw();
            if (pressed == code.Count) shell.Finish(new MinigameResult(true, 1));
        }

        void Redraw()
        {
            status.text = Listening ? "YOUR TURN     TRIES LEFT " + Mathf.Max(0, missesAllowed - Misses) : "WATCH THE LIGHT";
            var marks = "";
            for (var i = 0; i < code.Count; i++)
                marks += i < pressed ? (code[i] ? "<color=#FFD23F>—</color> " : "<color=#FFD23F>•</color> ") : "<color=#A9B4CF>?</color> ";
            entered.text = marks;
        }
    }
}
