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
            public string stat;
            public bool upIsGood;
            public Image panel, icon;
            public TextMeshProUGUI name, value;
            public float shown, pulse, delta;
            public int target;
            public Color flash;
        }

        static readonly (string stat, bool upIsGood)[] Layout =
        {
            ("water", true), ("food", true), ("batteries", true),
            ("medicine", true), ("hope", true), ("noise", false),
        };

        readonly GameObject root;
        readonly List<Chip> chips = new List<Chip>();
        readonly TextMeshProUGUI clock, countdown, status, toastText;
        readonly RectTransform party;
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
            var clockPanel = Ui.Box("Clock", bar, Ui.Shade, 0.02f, 0.53f, 0.62f, 0.96f, corners: 2f).rectTransform;
            Art.Picture("ClockIcon", clockPanel, "ICON_CLOCK", 0.015f, 0.06f, 0.105f, 0.94f);
            clock = Ui.Heading("ClockText", clockPanel, "", 30, 0.12f, 0.05f, 0.48f, 0.95f, null, TextAlignmentOptions.Left);
            // The display font draws 5 and S alike, so the time left is in the plain one.
            countdown = Ui.Label("Countdown", clockPanel, "", 30, 0.50f, 0.05f, 0.97f, 0.95f, Ui.Accent, TextAlignmentOptions.Right);

            statusPanel = Ui.Box("Status", bar, Ui.Good, 0.64f, 0.53f, 0.98f, 0.96f, corners: 2f);
            status = Ui.Heading("StatusText", statusPanel.transform, "", 28, 0.04f, 0.05f, 0.96f, 0.95f);

            const float width = 0.15f, gap = 0.012f;
            for (var i = 0; i < Layout.Length; i++)
            {
                var x = 0.02f + i * (width + gap);
                var chip = new Chip { stat = Layout[i].stat, upIsGood = Layout[i].upIsGood };
                chip.panel = Ui.Box("Chip_" + chip.stat, bar, Ui.Shade, x, 0.04f, x + width, 0.49f, corners: 2f);
                chip.icon = Art.Picture("Icon", chip.panel.transform, "ICON_" + chip.stat.ToUpperInvariant(), 0.05f, 0.06f, 0.5f, 0.94f);
                chip.name = Ui.Label("Name", chip.panel.transform, "", 30, 0.06f, 0.1f, 0.50f, 0.9f, Ui.Muted,
                    TextAlignmentOptions.Left);
                chip.value = Ui.Heading("Value", chip.panel.transform, "0", 38, 0.50f, 0.05f, 0.94f, 0.95f, null,
                    TextAlignmentOptions.Right);
                chips.Add(chip);
            }

            party = Ui.Rect("Party", rect, 0.02f, 0.884f, 0.45f, 0.918f);

            toastPanel = Ui.Box("Toast", rect, new Color(0f, 0f, 0f, 0.8f), 0.12f, 0.84f, 0.88f, 0.88f, corners: 1.5f);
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
                    chip.icon.enabled = false;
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
            var ids = new List<string>();
            Ui.Clear(party);
            const float width = 0.17f;
            for (var i = 0; i < state.party.Count; i++)
            {
                var member = state.party[i];
                ids.Add(member.id);
                var spot = Ui.Rect("Member_" + member.id, party, i * (width + 0.02f), 0f, i * (width + 0.02f) + width, 1f);
                Art.Portrait(spot, member.id == GameState.Player ? "Elias" : member.id, 0f, 0f, 1f, 1f);

                // Anyone hurt gets a warning sign: yellow for weak, red for critical or scratched.
                var scratched = member.id == GameState.Player && state.HasFlag("scratched");
                if (member.id == GameState.Dog || member.health >= 3 && !scratched) continue;
                Ui.Panel("BadgeBack", spot, Ui.Navy, 0.55f, -0.08f, 1.05f, 0.5f);
                Ui.Icon(spot, "warning", scratched || member.health < 2 ? Ui.Danger : Ui.Accent, 0.55f, -0.08f, 1.05f, 0.5f);
            }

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

        // A chip at rest shows its icon; the change in its number takes that place for a moment.
        static void ShowName(Chip chip)
        {
            chip.name.text = "";
            chip.icon.enabled = true;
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
