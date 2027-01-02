using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>The pause and settings overlay: sound, vibration, text size, help, privacy, and the way back to the title.</summary>
    class Menu
    {
        static readonly string[] TextSizes = { "SMALL", "NORMAL", "LARGE" };

        readonly RectTransform root;
        readonly Func<bool> inGame;
        readonly Action onChanged, onTitle;

        /// <summary>Extra buttons other features add, such as the endings gallery: name, label, action.</summary>
        public readonly List<(string name, string label, Action action)> Extras = new List<(string, string, Action)>();

        public bool IsOpen { get; private set; }

        public Menu(RectTransform root, Func<bool> inGame, Action onChanged, Action onTitle)
        {
            this.root = root;
            this.inGame = inGame;
            this.onChanged = onChanged;
            this.onTitle = onTitle;
        }

        public void Open()
        {
            IsOpen = true;
            Build();
        }

        public void Close()
        {
            IsOpen = false;
            Ui.Clear(root);
        }

        void Build()
        {
            Ui.Clear(root);
            var profile = ProfileStore.Current;
            var panel = Ui.Panel("MenuPanel", root, new Color(0.04f, 0.06f, 0.11f, 1f), 0f, 0f, 1f, 1f, blocksTaps: true).rectTransform;
            Ui.Heading("Header", panel, inGame() ? "PAUSED" : "SETTINGS", 80, 0.05f, 0.88f, 0.95f, 0.96f, Ui.Accent);

            var top = 0.86f;
            Toggle(panel, "Music", "musicOn", "MUSIC", profile.music, ref top, () => profile.music = !profile.music);
            Toggle(panel, "Sound", "audioOn", "SOUND", profile.sound, ref top, () => profile.sound = !profile.sound);
            Toggle(panel, "Haptics", "phone", "VIBRATION", profile.haptics, ref top, () => profile.haptics = !profile.haptics);
            Row(panel, "TextSize", "larger", "TEXT SIZE", TextSizes[Mathf.Clamp(profile.textSize, 0, 2)], Ui.SlateLight, ref top,
                () => profile.textSize = (profile.textSize + 1) % TextSizes.Length);
            // More time in every minigame, for anyone who wants it.
            Toggle(panel, "Easy", "joystick", "EASY MINIGAMES", profile.easyMinigames, ref top, () => profile.easyMinigames = !profile.easyMinigames);
            // For players who are bothered by a shaking or flashing screen.
            Toggle(panel, "Effects", "contrast", "SCREEN EFFECTS", !profile.calmScreen, ref top, () => profile.calmScreen = !profile.calmScreen);
            // The answer to the privacy question on first launch, changeable at any time. Younger players are not asked.
            if (profile.ageBand == AgeBand.Adult) Toggle(panel, "Consent", "information", "SHARE PLAY DATA", profile.consent == Consent.Accepted, ref top,
                () => profile.consent = profile.consent == Consent.Accepted ? Consent.Declined : Consent.Accepted);

            // Two to a line.
            top -= 0.01f;
            var extras = new List<(string name, string label, Action action)>(Extras);
            if (Services.Ads.HasPrivacyChoices) extras.Add(("AdPrivacyButton", "AD PRIVACY", Services.Ads.ShowPrivacyChoices));
            for (var i = 0; i < extras.Count; i++)
            {
                var action = extras[i].action;
                var left = i % 2 == 0;
                var wide = left && i == extras.Count - 1;
                Ui.Button(extras[i].name, panel, extras[i].label, Ui.SlateLight, () =>
                {
                    Close();
                    action();
                }, left ? 0.10f : 0.51f, top - 0.065f, wide ? 0.90f : left ? 0.49f : 0.90f, top, 38f);
                if (!left || wide) top -= 0.075f;
            }

            Ui.Button("ResumeButton", panel, inGame() ? "RESUME" : "CLOSE", Ui.Accent, Close, 0.15f, 0.10f, 0.85f, 0.17f);
            if (inGame())
                Ui.Button("QuitButton", panel, "BACK TO TITLE", Ui.SlateLight, () =>
                {
                    Close();
                    onTitle();
                }, 0.2f, 0.03f, 0.8f, 0.09f, 36f, "home");
        }

        void Toggle(RectTransform panel, string name, string icon, string label, bool on, ref float top, Action flip) =>
            Row(panel, name, icon, label, on ? "ON" : "OFF", on ? Ui.Good : Ui.Disabled, ref top, flip);

        void Row(RectTransform panel, string name, string icon, string label, string value, Color colour, ref float top, Action change)
        {
            Ui.Icon(panel, icon, Ui.Accent, 0.08f, top - 0.056f, 0.18f, top - 0.006f);
            Ui.Label(name + "Label", panel, label, 44, 0.20f, top - 0.062f, 0.60f, top, null, TextAlignmentOptions.Left);
            Ui.Button(name + "Button", panel, value, colour, () =>
            {
                change();
                ProfileStore.Save();
                onChanged();
                Build();
            }, 0.62f, top - 0.062f, 0.90f, top, 38f);
            top -= 0.075f;
        }
    }
}
