using System;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Everything the minigames share: title banner, instruction line, timer bar, feedback line,
    /// the result overlay, and the skip buttons of development builds.
    /// </summary>
    public class MinigameHelp
    {
        public float timeScale = 1f;      // more than 1 gives more time
        public bool offerSkip;            // show the skip offered after several failed tries
        public Action retryWithAd;        // null when a retry is not on offer
    }

    public class MinigameShell
    {
        const float WarningSeconds = 5f, FlashSeconds = 0.9f;

        readonly RectTransform root;
        readonly Node node;
        readonly Action<MinigameResult> onDone;
        readonly float time;
        readonly RectTransform timerFill;
        readonly Image timerImage;
        readonly TextMeshProUGUI flash;
        float timeLeft, flashLeft;

        public RectTransform Area { get; }
        public IMinigame Game { get; }
        public int Seed { get; }
        public bool IsOver { get; private set; }
        public MinigameResult Result { get; private set; }

        readonly MinigameHelp help;

        /// <summary>True when the last outcome on the list was reached: the one a failed try gets.</summary>
        public static bool IsFailure(Node node, Option outcome) =>
            node.options.Count > 1 && outcome == node.options[node.options.Count - 1];

        public MinigameShell(RectTransform root, Node node, StoryRunner runner, IMinigame game, Action<MinigameResult> onDone,
            MinigameHelp help = null)
        {
            this.root = root;
            this.node = node;
            this.onDone = onDone;
            this.help = help ?? new MinigameHelp();
            Game = game;
            Seed = Environment.TickCount;

            // The scene behind is darkened, so the pieces in play stand out from it.
            Ui.Panel("MinigameDim", root, new Color(0.03f, 0.04f, 0.08f, 0.5f), 0f, 0f, 1f, 1f);
            var banner = Ui.Box("MinigameBanner", root, Ui.Accent, 0.04f, 0.83f, 0.96f, 0.88f).rectTransform;
            Ui.Heading("Title", banner, (node.title ?? node.minigame ?? "").ToUpperInvariant(), 48, 0.03f, 0.05f, 0.97f, 0.95f, Ui.Navy);
            Ui.Label("Instruction", root, StoryText.Rich(node.text, runner.State), 38, 0.05f, 0.79f, 0.95f, 0.83f);

            time = timeLeft = Setting("time", 0) * this.help.timeScale;
            if (time > 0f)
            {
                var bar = Ui.Panel("TimerBar", root, Ui.Shade, 0.05f, 0.772f, 0.95f, 0.786f).rectTransform;
                timerImage = Ui.Panel("TimerFill", bar, Ui.Accent, 0f, 0f, 1f, 1f);
                timerFill = timerImage.rectTransform;
            }

            Area = Ui.Rect("PlayArea", root, 0.04f, 0.13f, 0.96f, 0.765f);
            flash = Ui.Label("Feedback", root, "", 40, 0.05f, 0.09f, 0.95f, 0.125f);
            flash.fontStyle = FontStyles.Bold;

            // Development builds only: end the minigame at once with a chosen outcome.
            if (Debug.isDebugBuild)
            {
                var width = 0.9f / node.options.Count;
                for (var i = 0; i < node.options.Count; i++)
                {
                    var option = node.options[i];
                    Ui.Button("Skip_" + option.id, root, "SKIP: " + option.title, Ui.SlateLight,
                        () => Finish(new MinigameResult(option.minScore > 0, option.minScore)),
                        0.05f + i * width + 0.005f, 0.045f, 0.05f + (i + 1) * width - 0.005f, 0.083f, 26f);
                }
            }

            // Offered to a player who has failed this one several times: move on with the plainest success.
            if (this.help.offerSkip)
            {
                var easiest = node.options[0];
                foreach (var option in node.options)
                    if (option.minScore > 0) easiest = option;
                Ui.Button("AssistSkipButton", root, "SKIP THIS ONE", Ui.Good,
                    () => Finish(new MinigameResult(true, easiest.minScore)), 0.3f, 0.003f, 0.7f, 0.04f, 28f);
            }

            game.Init(this);
        }

        /// <summary>A whole-number difficulty setting from the story node, or the fallback.</summary>
        public int Setting(string key, int fallback) => Minigames.Setting(node, key, fallback);

        /// <summary>The story node's "view": which of its looks a minigame should use.</summary>
        public string View => node.view;

        public void Tick(float seconds)
        {
            if (flashLeft > 0f)
            {
                flashLeft -= seconds;
                flash.alpha = Mathf.Clamp01(flashLeft / 0.3f);
            }
            if (IsOver) return;

            Game.Tick(seconds);
            if (IsOver || time <= 0f) return;

            timeLeft -= seconds;
            timerFill.anchorMax = new Vector2(Mathf.Clamp01(timeLeft / time), 1f);
            timerImage.color = timeLeft <= WarningSeconds ? Ui.Danger : Ui.Accent;
            if (timeLeft <= 0f) Finish(Game.TimeUp());
        }

        /// <summary>A short line of feedback under the play area, such as "No match".</summary>
        public void Flash(string text, Color colour)
        {
            flash.text = text;
            flash.color = colour;
            flashLeft = FlashSeconds;
        }

        /// <summary>Ends play and shows what it earned. The story moves on when the player continues.</summary>
        public void Finish(MinigameResult result)
        {
            if (IsOver) return;
            IsOver = true;
            Result = result;
            Sound.Play(result.success ? Sound.Success : Sound.Fail);

            var outcome = Minigames.Outcome(node, result.score);
            var effects = new System.Collections.Generic.List<string>(outcome.effects);
            effects.AddRange(result.rewards);

            Ui.Panel("ResultDim", root, new Color(0f, 0f, 0f, 0.6f), 0f, 0f, 1f, 0.925f, blocksTaps: true);
            var panel = Ui.Box("ResultPanel", root, Ui.Navy, 0.1f, 0.32f, 0.9f, 0.68f).rectTransform;
            Fx.Pop(panel);
            Ui.Label("ResultHeader", panel, result.success ? "SUCCESS" : "FAILED", 84, 0.05f, 0.70f, 0.95f, 0.94f,
                result.success ? Ui.Good : Ui.Danger).fontStyle = FontStyles.Bold;
            Ui.Label("ResultTitle", panel, outcome.title, 46, 0.05f, 0.56f, 0.95f, 0.70f);
            Ui.Label("ResultTags", panel, string.Join("     ", StoryText.Tags(outcome.tags, effects)), 42,
                0.05f, 0.38f, 0.95f, 0.54f, Ui.Accent);
            if (IsFailure(node, outcome) && help.retryWithAd != null)
            {
                Ui.Button("ResultRetryButton", panel, "TRY AGAIN\n<size=60%>WATCH AN AD</size>", Ui.Good, help.retryWithAd,
                    0.06f, 0.08f, 0.49f, 0.30f, 40f, "movie");
                Ui.Button("ResultContinueButton", panel, "CONTINUE", Ui.Accent, Continue, 0.51f, 0.08f, 0.94f, 0.30f, 40f);
            }
            else
            {
                Ui.Button("ResultContinueButton", panel, "CONTINUE", Ui.Accent, Continue, 0.2f, 0.08f, 0.8f, 0.30f);
            }
        }

        public void Continue() => onDone(Result);
    }
}
