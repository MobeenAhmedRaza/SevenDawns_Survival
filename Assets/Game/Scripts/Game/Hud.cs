using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// The always-visible strip: clock and countdown, outside status, resource chips, party and toasts.
    /// A changed number pulses, counts to its new value and shows the difference for a moment.
    /// </summary>
    class Hud
    {
        const float PulseTime = 0.5f, DeltaTime = 1.8f, ToastTime = 2.6f;

        class Chip
        {
            public string stat, label;
            public bool upIsGood;
            public Image panel, icon;      // icon is null until ICON_<STAT> art exists
            public TextMeshProUGUI name, value;
            public float shown, pulse, delta;
            public int target;
            public Color flash;
        }

        static readonly (string stat, string label, bool upIsGood)[] Layout =
        {
            ("water", "WATER", true), ("food", "FOOD", true), ("batteries", "BATT", true),
            ("medicine", "MEDS", true), ("hope", "HOPE", true), ("noise", "NOISE", false),
        };

        readonly GameObject root;
        readonly List<Chip> chips = new List<Chip>();
        readonly TextMeshProUGUI clock, countdown, status, party, toastText;
        readonly Image statusPanel, toastPanel;

        List<string> lastParty;
        GameState state;
        float shownHours, toast, time;
        bool hasShown;

        public Hud(Transform parent)
        {
            var rect = Ui.Rect("Hud", parent, 0f, 0f, 1f, 1f);
            root = rect.gameObject;

            var bar = Ui.Panel("HudBar", rect, Ui.Slate, 0f, 0.92f, 1f, 1f).rectTransform;
            var clockPanel = Ui.Panel("Clock", bar, Ui.Shade, 0.02f, 0.54f, 0.62f, 0.95f).rectTransform;
            var clockIcon = Art.Icon(clockPanel, 0.015f, 0.12f, 0.085f, 0.88f, "ICON_CLOCK");
            clock = Ui.Label("ClockText", clockPanel, "", 34, clockIcon != null ? 0.10f : 0.03f, 0.05f, 0.52f, 0.95f, null,
                TextAlignmentOptions.Left);
            clock.fontStyle = FontStyles.Bold;
            countdown = Ui.Label("Countdown", clockPanel, "", 30, 0.52f, 0.05f, 0.97f, 0.95f, Ui.Accent, TextAlignmentOptions.Right);

            statusPanel = Ui.Panel("Status", bar, Ui.Good, 0.64f, 0.54f, 0.98f, 0.95f);
            status = Ui.Label("StatusText", statusPanel.transform, "", 30, 0.04f, 0.05f, 0.96f, 0.95f);
            status.fontStyle = FontStyles.Bold;

            const float width = 0.15f, gap = 0.012f;
            for (var i = 0; i < Layout.Length; i++)
            {
                var x = 0.02f + i * (width + gap);
                var chip = new Chip { stat = Layout[i].stat, label = Layout[i].label, upIsGood = Layout[i].upIsGood };
                chip.panel = Ui.Panel("Chip_" + chip.stat, bar, Ui.Shade, x, 0.06f, x + width, 0.48f);
                chip.icon = Art.Icon(chip.panel.transform, 0.05f, 0.1f, 0.45f, 0.9f, "ICON_" + chip.stat.ToUpperInvariant());
                chip.name = Ui.Label("Name", chip.panel.transform, chip.label, 24, 0.06f, 0.1f, 0.60f, 0.9f, Ui.Muted,
                    TextAlignmentOptions.Left);
                chip.value = Ui.Label("Value", chip.panel.transform, "0", 38, 0.50f, 0.05f, 0.94f, 0.95f, null,
                    TextAlignmentOptions.Right);
                chip.value.fontStyle = FontStyles.Bold;
                chips.Add(chip);
            }

            party = Ui.Label("Party", rect, "", 28, 0.03f, 0.893f, 0.45f, 0.918f, null, TextAlignmentOptions.Left);

            toastPanel = Ui.Panel("Toast", rect, new Color(0f, 0f, 0f, 0.8f), 0.15f, 0.855f, 0.85f, 0.89f);
            toastText = Ui.Label("ToastText", toastPanel.transform, "", 30, 0.03f, 0.05f, 0.97f, 0.95f);
            toastPanel.gameObject.SetActive(false);
        }

        public Transform Root => root.transform;

        public bool Visible => root.activeSelf;

        public void SetVisible(bool visible)
        {
            root.SetActive(visible);
            if (!visible) hasShown = false;   // the next run starts from its own numbers, with no animation
        }

        /// <summary>Shows a state. After the first call, differences from the last one are animated.</summary>
        public void Show(GameState newState)
        {
            var animate = hasShown;
            state = newState;

            bool gained = false, lost = false;
            foreach (var chip in chips)
            {
                var value = state.Get(chip.stat);
                if (animate && value != chip.target)
                {
                    var change = value - chip.target;
                    if (change > 0 == chip.upIsGood) gained = true;
                    else lost = true;
                    chip.pulse = PulseTime;
                    chip.delta = DeltaTime;
                    chip.flash = change > 0 == chip.upIsGood ? Ui.Good : Ui.Danger;
                    chip.name.text = (change > 0 ? "+" : "") + change;
                    chip.name.color = Color.white;
                    if (chip.icon != null) chip.icon.enabled = false;   // the change takes the icon's place for a moment
                }
                else if (!animate)
                {
                    chip.shown = value;
                    chip.pulse = chip.delta = 0f;
                    ShowName(chip);
                }
                chip.target = value;
            }

            if (lost) Sound.Play(Sound.Loss);
            else if (gained) Sound.Play(Sound.Gain);

            if (!animate) shownHours = state.HoursToRescue;

            var stirring = state.noise >= Balance.Get("noise_stirring");
            var swarming = state.noise >= Balance.Get("noise_swarming");
            status.text = "OUTSIDE: " + (swarming ? "SWARMING" : stirring ? "STIRRING" : "QUIET");
            statusPanel.color = swarming ? Ui.Danger : stirring ? Ui.Columns[1] : Ui.Good;

            ShowParty(animate);
            hasShown = true;
            Tick(0f);
        }

        void ShowParty(bool announce)
        {
            var names = new List<string>();
            var ids = new List<string>();
            foreach (var member in state.party)
            {
                ids.Add(member.id);
                var name = Screens.MemberName(state, member.id);
                var colour = member.id == GameState.Dog || member.health >= 3 ? "#FFFFFF"
                    : member.health == 2 ? StoryText.HighlightColor : StoryText.DangerColor;
                // The scratch is marked with a word as well as a colour.
                if (member.id == GameState.Player && state.HasFlag("scratched"))
                {
                    name += " (scratched)";
                    colour = StoryText.DangerColor;
                }
                names.Add("<color=" + colour + ">" + name + "</color>");
            }
            party.text = string.Join("   ", names);

            if (announce && lastParty != null)
            {
                var news = new List<string>();
                foreach (var id in ids)
                    if (!lastParty.Contains(id)) news.Add(Screens.MemberName(state, id) + " joined you");
                foreach (var id in lastParty)
                    if (!ids.Contains(id)) news.Add(Screens.MemberName(state, id) + " is gone");
                if (news.Count > 0) Toast(string.Join("   ", news));
            }
            lastParty = ids;
        }

        public void Toast(string message)
        {
            toastText.text = message;
            toast = ToastTime;
            Sound.Play(Sound.Toast);
            toastPanel.gameObject.SetActive(true);
        }

        public void Tick(float dt)
        {
            if (state == null || !root.activeSelf) return;
            time += dt;

            foreach (var chip in chips)
            {
                var gapToTarget = Mathf.Abs(chip.target - chip.shown);
                chip.shown = Mathf.MoveTowards(chip.shown, chip.target, Mathf.Max(8f, gapToTarget * 5f) * dt);
                chip.value.text = Mathf.RoundToInt(chip.shown).ToString();
                chip.value.color = WarningColour(chip);

                chip.pulse = Mathf.Max(0f, chip.pulse - dt);
                var beat = Mathf.Sin(chip.pulse / PulseTime * Mathf.PI);
                chip.panel.rectTransform.localScale = Vector3.one * (1f + 0.18f * beat);
                chip.panel.color = Color.Lerp(Ui.Shade, chip.flash, chip.pulse > 0f || chip.delta > 0f ? 0.35f + 0.65f * beat : 0f);

                if (chip.delta > 0f && (chip.delta -= dt) <= 0f) ShowName(chip);
            }

            // The clock rolls to its new time instead of jumping, and the colon ticks.
            var hoursGap = Mathf.Abs(state.HoursToRescue - shownHours);
            shownHours = Mathf.MoveTowards(shownHours, state.HoursToRescue, Mathf.Max(6f, hoursGap * 3f) * dt);
            var hours = Mathf.RoundToInt(shownHours);
            var colon = time % 1f < 0.5f ? ":" : "<color=#FFFFFF40>:</color>";
            clock.text = "DAY " + Mathf.Min(state.day, Balance.Get("total_days")) + "  " + state.hour.ToString("00") + colon + "00";
            countdown.text = "RESCUE IN " + hours / 24 + "d " + hours % 24 + "h";

            if (toast > 0f)
            {
                toast -= dt;
                var alpha = Mathf.Clamp01(toast / 0.5f);
                toastPanel.color = new Color(0f, 0f, 0f, 0.8f * alpha);
                toastText.alpha = alpha;
                if (toast <= 0f) toastPanel.gameObject.SetActive(false);
            }
        }

        // A chip at rest shows its icon, or its short name while there is no icon art.
        static void ShowName(Chip chip)
        {
            chip.name.text = chip.icon != null ? "" : chip.label;
            chip.name.color = Ui.Muted;
            if (chip.icon != null) chip.icon.enabled = true;
        }

        // Low supplies and hope, and high noise, are shown in a warning colour that pulses.
        Color WarningColour(Chip chip)
        {
            var danger = false;
            switch (chip.stat)
            {
                case "water":
                case "food":
                    danger = chip.target <= Balance.Get("low_supply");
                    break;
                case "hope":
                    danger = chip.target <= Balance.Get("low_hope");
                    break;
                case "noise":
                    if (chip.target >= Balance.Get("noise_swarming")) danger = true;
                    else if (chip.target >= Balance.Get("noise_stirring")) return Ui.Accent;
                    break;
            }
            if (!danger) return Color.white;
            return Color.Lerp(Ui.Danger, Color.white, 0.25f + 0.25f * Mathf.Sin(time * 6f));
        }
    }
}
