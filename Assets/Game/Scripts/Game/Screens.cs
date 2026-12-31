using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;

namespace SevenDawns
{
    /// <summary>One method per screen. Each fills an empty root with placeholder interface.</summary>
    static class Screens
    {
        const float CaptionWordsPerSecond = 9f, ChatLineSeconds = 0.8f;

        public static string MemberName(GameState state, string id) =>
            id == GameState.Player ? state.playerName : char.ToUpperInvariant(id[0]) + id.Substring(1);

        public static string HealthWord(int health) =>
            health >= 3 ? "Healthy" : health == 2 ? "Weak" : health == 1 ? "Critical" : "Dead";

        /// <summary>What stands between the player and the next chapter, and the ways past it.</summary>
        public class ChapterWait
        {
            public Func<long> secondsLeft;     // null when there is no wait
            public bool adReady;
            public int tokenCost, tokens;
            public Action onAd, onTokens, onReady;
        }

        public static void Title(RectTransform root, bool canContinue, int tokens, Action<string> onNew, Action onContinue,
            Action onMenu, Action onShop)
        {
            Ui.Label("Logo", root, "SEVEN DAWNS", 130, 0.05f, 0.66f, 0.95f, 0.80f, Ui.Accent).fontStyle = FontStyles.Bold;
            Ui.Label("Tagline", root, "Seven days. One shelter. Show them a light.", 40, 0.08f, 0.60f, 0.92f, 0.66f, Ui.Muted);
            Ui.Label("NameLabel", root, "Your name", 36, 0.15f, 0.505f, 0.85f, 0.545f, Ui.Muted);
            var field = Ui.Input("NameField", root, "Elias", GameState.NameMaxLength, 0.15f, 0.43f, 0.85f, 0.50f);
            Ui.Button("NewGameButton", root, "NEW GAME", Ui.Accent, () => onNew(field.text), 0.2f, 0.30f, 0.8f, 0.38f);
            if (canContinue)
                Ui.Button("ContinueButton", root, "CONTINUE", Ui.Good, onContinue, 0.2f, 0.20f, 0.8f, 0.28f);
            Ui.Button("SettingsButton", root, "SETTINGS", Ui.SlateLight, onMenu, 0.2f, 0.115f, 0.49f, 0.175f, 34f);
            Ui.Button("ShopButton", root, "SHOP", Ui.SlateLight, onShop, 0.51f, 0.115f, 0.8f, 0.175f, 34f);
            var coin = Art.Icon(root, 0.05f, 0.905f, 0.10f, 0.935f, "ICON_TOKEN");
            Ui.Label("Tokens", root, Loc.T("TOKENS  {0}", tokens), 34, coin != null ? 0.11f : 0.05f, 0.90f, 0.6f, 0.94f, Ui.Accent,
                TextAlignmentOptions.Left);
            Ui.Label("BuildNote", root, "Placeholder art and sound", 28, 0.05f, 0.05f, 0.95f, 0.09f, Ui.Muted);
        }

        public static void Card(RectTransform root, Chapter chapter, Node node, GameState state, Action onContinue)
        {
            TapCatcher(root, onContinue);
            Ui.Label("ChapterNumber", root, "CHAPTER " + chapter.number, 60, 0.1f, 0.60f, 0.9f, 0.66f, Ui.Muted);
            Ui.Label("ChapterTitle", root, (chapter.title ?? "").ToUpperInvariant(), 120, 0.06f, 0.46f, 0.94f, 0.60f, Ui.Accent)
                .fontStyle = FontStyles.Bold;
            Ui.Label("ChapterDay", root, StoryText.Rich(node.text, state), 54, 0.1f, 0.38f, 0.9f, 0.45f);
            Hint(root);
        }

        public static void Beat(RectTransform root, Node node, GameState state, Action onContinue)
        {
            Characters(root, node.characters);
            if (node.view == "peephole") Peephole(root);
            var panel = Ui.Panel("Caption", root, Ui.Slate, 0.05f, 0.12f, 0.95f, 0.36f).rectTransform;
            var caption = Ui.Label("CaptionText", panel, StoryText.Rich(node.text, state), 60, 0.05f, 0.08f, 0.95f, 0.92f);
            caption.fontStyle = FontStyles.Bold;
            Fx.Pop(panel, 0.94f);

            // The first tap shows the rest of the caption; the next one moves on.
            var showAll = Fx.Reveal(caption, CaptionWordsPerSecond);
            TapCatcher(root, () =>
            {
                if (!showAll()) onContinue();
            });
            Hint(root);
        }

        /// <summary>
        /// A conversation: the bubbles arrive one at a time. A tap brings in the rest at once.
        /// If the node has options they appear last, as the replies the player can send.
        /// </summary>
        public static void Chat(RectTransform root, Node node, GameState state, Func<Option, bool> isAvailable,
            Action onContinue, Action<string> onChoose)
        {
            var hasReplies = node.options.Count > 0;
            var bubbles = new List<GameObject>();
            var shown = 0;
            GameObject replies = null;

            void ShowNext()
            {
                bubbles[shown].SetActive(true);
                Fx.Pop(bubbles[shown].transform, 0.9f);
                Sound.Play(Sound.Tap);
                shown++;
                if (shown == bubbles.Count && replies != null) replies.SetActive(true);
            }

            TapCatcher(root, () =>
            {
                if (shown < bubbles.Count) while (shown < bubbles.Count) ShowNext();
                else if (!hasReplies) onContinue();
            });

            var panel = Ui.Panel("ChatPanel", root, Ui.Slate, 0.05f, 0.14f, 0.95f, 0.82f).rectTransform;
            Ui.Label("ChatHeader", panel, (node.speaker ?? "").ToUpperInvariant(), 44, 0.05f, 0.90f, 0.95f, 0.98f, Ui.Accent)
                .fontStyle = FontStyles.Bold;

            // The rows share the space above the replies, so a long conversation still fits.
            const float gap = 0.02f;
            var floor = hasReplies ? 0.30f : 0.02f;
            var rowHeight = Mathf.Min(0.15f, (0.88f - floor) / Mathf.Max(1, node.lines.Count) - gap);
            var top = 0.88f;
            foreach (var line in node.lines)
            {
                var text = StoryText.Rich(line.text, state);
                if (line.failed) text += "\n<size=65%><color=" + StoryText.DangerColor + ">Not delivered</color></size>";
                var bottom = top - rowHeight;
                GameObject bubble;
                if (string.IsNullOrEmpty(line.speaker))
                {
                    bottom = top - rowHeight * 0.5f;
                    bubble = Ui.Label("ChatNote", panel, text, 34, 0.1f, bottom, 0.9f, top, Ui.Muted).gameObject;
                }
                else if (line.speaker == "You")
                {
                    var box = Ui.Panel("ChatBubbleYou", panel, line.failed ? Ui.Disabled : Ui.Columns[0], 0.24f, bottom, 0.96f, top);
                    Ui.Label("Text", box.transform, text, 40, 0.05f, 0.08f, 0.95f, 0.92f, null, TextAlignmentOptions.Right);
                    bubble = box.gameObject;
                }
                else
                {
                    var box = Ui.Panel("ChatBubble", panel, Ui.SlateLight, 0.04f, bottom, 0.76f, top);
                    Ui.Label("Text", box.transform, "<b>" + line.speaker + "</b>\n" + text, 40, 0.05f, 0.08f, 0.95f, 0.92f,
                        null, TextAlignmentOptions.Left);
                    bubble = box.gameObject;
                }
                bubble.SetActive(false);
                bubbles.Add(bubble);
                top = bottom - gap;
            }

            if (hasReplies)
            {
                replies = Ui.Rect("Replies", panel, 0.04f, 0.02f, 0.96f, 0.28f).gameObject;
                var height = 1f / node.options.Count;
                for (var i = 0; i < node.options.Count; i++)
                {
                    var option = node.options[i];
                    var optionId = option.id;
                    var open = isAvailable(option);
                    var tags = StoryText.Tags(option.tags, option.effects);
                    var label = (open || string.IsNullOrEmpty(option.lockedReason) ? option.title : option.lockedReason)
                        + (tags.Count == 0 ? "" : "   <size=70%>(" + string.Join(", ", tags) + ")</size>");
                    Ui.Button("Reply_" + option.id, replies.transform, label, open ? Ui.Columns[0] : Ui.Disabled,
                        () => onChoose(optionId), 0f, 1f - (i + 1) * height + 0.03f, 1f, 1f - i * height - 0.03f, 38f)
                        .interactable = open;
                }
                replies.SetActive(bubbles.Count == 0);
            }
            else
            {
                Hint(root);
            }

            var wait = 0.25f;
            Fx.Run(dt =>
            {
                if (panel == null || shown >= bubbles.Count) return false;
                if ((wait -= dt) <= 0f)
                {
                    ShowNext();
                    wait = ChatLineSeconds;
                }
                return true;
            });
        }
        /// <summary>Returns the timer bar's fill, or null when the choice is not timed.</summary>
        public static RectTransform Choice(RectTransform root, Node node, StoryRunner runner, Action<string> onChoose)
        {
            var state = runner.State;
            var plan = node.view == "plan";
            var prompt = Ui.Panel("Prompt", root, Ui.Slate, 0.05f, 0.77f, 0.95f, 0.888f).rectTransform;
            Ui.Label("PromptText", prompt, StoryText.Rich(node.text, state), 56, 0.05f, 0.08f, 0.95f, 0.92f)
                .fontStyle = FontStyles.Bold;

            RectTransform fill = null;
            if (node.timer > 0)
            {
                var bar = Ui.Panel("TimerBar", root, Ui.Shade, 0.05f, 0.745f, 0.95f, 0.76f).rectTransform;
                fill = Ui.Panel("TimerFill", bar, Ui.Danger, 0f, 0f, 1f, 1f).rectTransform;
                Ui.Label("TimerHint", root, "Choose fast", 32, 0.05f, 0.72f, 0.95f, 0.745f, Ui.Danger);
            }

            const float margin = 0.04f, gap = 0.025f;
            var count = node.options.Count;
            var width = (1f - 2f * margin - gap * (count - 1)) / count;

            // A floor plan: the options are rooms, drawn inside the outline of the building.
            if (plan)
            {
                var walls = Ui.Panel("FloorPlan", root, Ui.Muted, 0.03f, 0.105f, 0.97f, 0.725f).rectTransform;
                Ui.Panel("Floor", walls, Ui.Navy, 0.012f, 0.012f, 0.988f, 0.988f);
                Ui.Label("PlanTitle", root, "FLOOR PLAN", 30, 0.05f, 0.69f, 0.95f, 0.72f, Ui.Muted);
            }

            for (var i = 0; i < count; i++)
            {
                var option = node.options[i];
                var available = runner.IsAvailable(option);
                var x0 = margin + i * (width + gap);
                var colour = !available ? Ui.Disabled : plan ? Ui.SlateLight : Ui.Columns[i % Ui.Columns.Length];
                var column = Ui.Panel("Option_" + option.id, root, colour, x0, plan ? 0.125f : 0.12f, x0 + width, plan ? 0.685f : 0.71f)
                    .rectTransform;

                Ui.Label("Title", column, (option.title ?? "").ToUpperInvariant(), 58, 0.06f, 0.80f, 0.94f, 0.96f)
                    .fontStyle = FontStyles.Bold;
                var subtitle = available || string.IsNullOrEmpty(option.lockedReason) ? option.subtitle : option.lockedReason;
                Ui.Label("Subtitle", column, StoryText.Rich(subtitle, state), 38, 0.08f, 0.62f, 0.92f, 0.80f);
                Ui.Panel("IconPlaceholder", column, Ui.Shade, 0.2f, 0.36f, 0.8f, 0.60f);
                var tags = Ui.Panel("Tags", column, Ui.Shade, 0.08f, 0.20f, 0.92f, 0.33f).rectTransform;
                Ui.Label("TagsText", tags, string.Join("\n", StoryText.Tags(option.tags, option.effects)), 36,
                    0.04f, 0.06f, 0.96f, 0.94f);

                var optionId = option.id;
                Ui.Button("ChooseButton", column, !available ? "LOCKED" : plan ? "HERE" : "CHOOSE", Ui.Accent, () => onChoose(optionId),
                    0.1f, 0.04f, 0.9f, 0.16f).interactable = available;
            }
            return fill;
        }

        /// <summary>Stands in for a real minigame: the tester picks how it went.</summary>
        public static void Minigame(RectTransform root, Node node, StoryRunner runner, Action<string> onChoose)
        {
            var panel = Ui.Panel("MinigamePanel", root, Ui.Slate, 0.05f, 0.14f, 0.95f, 0.86f).rectTransform;
            Ui.Label("Header", panel, "MINIGAME", 70, 0.05f, 0.86f, 0.95f, 0.96f, Ui.Accent).fontStyle = FontStyles.Bold;
            Ui.Label("Id", panel, node.minigame, 34, 0.05f, 0.80f, 0.95f, 0.86f, Ui.Muted);
            Ui.Label("Description", panel, StoryText.Rich(node.text, runner.State), 48, 0.08f, 0.62f, 0.92f, 0.79f);
            Ui.Label("Note", panel, "Placeholder. Pick how it went:", 34, 0.05f, 0.54f, 0.95f, 0.60f, Ui.Muted);

            var top = 0.52f;
            foreach (var option in node.options)
            {
                var optionId = option.id;
                var tags = StoryText.Tags(option.tags, option.effects);
                var label = tags.Count == 0 ? option.title : option.title + "  (" + string.Join(", ", tags) + ")";
                Ui.Button("Outcome_" + option.id, panel, label, Ui.SlateLight, () => onChoose(optionId),
                    0.08f, top - 0.11f, 0.92f, top, 40f).interactable = runner.IsAvailable(option);
                top -= 0.14f;
            }
        }

        public static void Rations(RectTransform root, Node node, GameState state,
            IReadOnlyDictionary<string, Portion> plan, Action<string, Portion> onSet, Action onServe)
        {
            var panel = Ui.Panel("RationsPanel", root, Ui.Slate, 0.04f, 0.10f, 0.96f, 0.88f).rectTransform;
            Ui.Label("Header", panel, (node.text ?? "Rations").ToUpperInvariant(), 64, 0.05f, 0.90f, 0.95f, 0.98f, Ui.Accent)
                .fontStyle = FontStyles.Bold;
            Ui.Label("Supplies", panel, "Water " + state.water + "     Food " + state.food, 42, 0.05f, 0.84f, 0.95f, 0.90f);

            var top = 0.80f;
            var warnings = new List<string>();
            var fullNight = 0;
            foreach (var member in state.party)
            {
                plan.TryGetValue(member.id, out var chosen);
                var isDog = member.id == GameState.Dog;
                var name = MemberName(state, member.id);
                fullNight += SevenDawns.Rations.Cost(member.id, Portion.Full);

                // What tonight's portion does to them, shown before the player commits.
                var status = HealthWord(member.health);
                var statusColour = "#FFFFFF";
                if (isDog)
                {
                    status = chosen == Portion.None ? "Goes hungry" : "Fed";
                    if (chosen == Portion.None) statusColour = StoryText.DangerColor;
                }
                else
                {
                    SevenDawns.Rations.Forecast(member, chosen, out var after, out _);
                    if (after != member.health) status += " > " + HealthWord(after);
                    if (after < member.health)
                    {
                        statusColour = StoryText.DangerColor;
                        warnings.Add(after == 0 ? name + " will not survive the night." : name + " will be " + HealthWord(after) + " by morning.");
                    }
                }

                var row = Ui.Rect("Row_" + member.id, panel, 0.04f, top - 0.095f, 0.96f, top);
                Ui.Label("Name", row, "<b>" + name + "</b>\n<size=70%><color=" + statusColour + ">" + status + "</color></size>", 42,
                    0f, 0f, 0.36f, 1f, null, TextAlignmentOptions.Left);

                // The dog's portion is all or nothing.
                var portions = isDog ? new[] { Portion.None, Portion.Full } : new[] { Portion.None, Portion.Half, Portion.Full };
                var width = 0.62f / portions.Length;
                for (var i = 0; i < portions.Length; i++)
                {
                    var portion = portions[i];
                    var memberId = member.id;
                    var selected = isDog ? (chosen != Portion.None) == (portion != Portion.None) : chosen == portion;
                    var text = isDog && portion == Portion.Full ? "Feed" : portion.ToString();

                    // A portion the supplies cannot cover, given what the others are getting, is greyed out.
                    var trial = new Dictionary<string, Portion>();
                    foreach (var pair in plan) trial[pair.Key] = pair.Value;
                    trial[memberId] = portion;
                    var affordable = SevenDawns.Rations.CanServe(state, trial);

                    Ui.Button(portion + "Button", row, text, selected ? Ui.Accent : affordable ? Ui.SlateLight : Ui.Disabled,
                        () => onSet(memberId, portion),
                        0.38f + i * width + 0.01f, 0.08f, 0.38f + (i + 1) * width - 0.01f, 0.92f, 38f)
                        .interactable = affordable || selected;
                }
                top -= 0.105f;
            }

            var cost = SevenDawns.Rations.TotalCost(plan);
            var canServe = SevenDawns.Rations.CanServe(state, plan);
            var left = Mathf.Min(state.water, state.food) - cost;
            var forecast = !canServe
                ? "Not enough supplies for this plan."
                : "Tonight uses " + cost + " water and " + cost + " food.\n" +
                  "What is left covers " + (fullNight > 0 ? left / fullNight : 0) + " more full nights for everyone.";
            Ui.Label("Forecast", panel, forecast, 34, 0.05f, 0.215f, 0.95f, 0.285f, canServe ? Ui.Muted : Ui.Danger);
            Ui.Label("Warnings", panel, string.Join("\n", warnings), 34, 0.05f, 0.15f, 0.95f, 0.21f, Ui.Danger);
            Ui.Button("ServeButton", panel, "SERVE", Ui.Good, onServe, 0.2f, 0.04f, 0.8f, 0.14f).interactable = canServe;
        }

        /// <summary>A random event: what happened, and what it cost or gave.</summary>
        public static void Event(RectTransform root, RandomEvent randomEvent, GameState state, Action onContinue)
        {
            TapCatcher(root, onContinue);
            var panel = Ui.Panel("EventPanel", root, Ui.Slate, 0.05f, 0.12f, 0.95f, 0.44f).rectTransform;
            Ui.Label("EventText", panel, StoryText.Rich(randomEvent.text, state), 56, 0.05f, 0.30f, 0.95f, 0.94f)
                .fontStyle = FontStyles.Bold;
            var tags = Ui.Panel("EventTags", panel, Ui.Shade, 0.15f, 0.07f, 0.85f, 0.26f).rectTransform;
            Ui.Label("EventTagsText", tags, string.Join("     ", StoryText.Tags(null, randomEvent.effects)), 40,
                0.04f, 0.06f, 0.96f, 0.94f, Ui.Accent);
            Hint(root);
        }

        public static void GameOver(RectTransform root, FailState failure, int chapterNumber, Action onRetry, Action onTitle)
        {
            var panel = Ui.Panel("GameOverPanel", root, Ui.Slate, 0.05f, 0.14f, 0.95f, 0.86f).rectTransform;
            Fx.Pop(panel, 0.9f);
            Ui.Label("Header", panel, (failure?.title ?? "Game over").ToUpperInvariant(), 84, 0.05f, 0.80f, 0.95f, 0.95f, Ui.Danger)
                .fontStyle = FontStyles.Bold;
            Ui.Label("Text", panel, failure?.text ?? "", 50, 0.08f, 0.42f, 0.92f, 0.76f);
            Ui.Button("RetryButton", panel, "RETRY CHAPTER " + chapterNumber, Ui.Accent, onRetry, 0.15f, 0.20f, 0.85f, 0.32f);
            Ui.Button("TitleButton", panel, "BACK TO TITLE", Ui.SlateLight, onTitle, 0.2f, 0.06f, 0.8f, 0.16f);
        }

        public static void ChapterEnd(RectTransform root, Chapter chapter, Node node, GameState state,
            Chapter next, ChapterWait wait, int earned, Action onNext, Action onTitle)
        {
            var panel = Ui.Panel("ChapterEndPanel", root, Ui.Slate, 0.05f, 0.12f, 0.95f, 0.88f).rectTransform;
            Fx.Pop(panel, 0.94f);
            Ui.Label("Header", panel, Loc.T("CHAPTER {0} COMPLETE", chapter.number), 72, 0.05f, 0.86f, 0.95f, 0.96f, Ui.Accent)
                .fontStyle = FontStyles.Bold;
            Ui.Label("Title", panel, chapter.title, 46, 0.05f, 0.79f, 0.95f, 0.85f, Ui.Muted);
            Ui.Label("CliffHanger", panel, StoryText.Rich(node.text, state), 52, 0.08f, 0.64f, 0.92f, 0.78f)
                .fontStyle = FontStyles.Bold;

            var party = new List<string>();
            foreach (var member in state.party)
                party.Add(MemberName(state, member.id) + (member.id == GameState.Dog ? "" : " (" + Loc.T(HealthWord(member.health)) + ")"));

            // What the player did this chapter, in the chapter's own words.
            var did = new List<string>();
            foreach (var line in chapter.recap)
                if (Conditions.All(state, line.conditions)) did.Add(StoryText.Rich(line.text, state));
            Ui.Label("Decisions", panel, string.Join("\n", did), 36, 0.08f, 0.315f, 0.92f, 0.43f, Ui.Muted);

            Ui.Label("Recap", panel,
                Loc.T("Water {0}     Food {1}", state.water, state.food) + "\n" +
                Loc.T("Batteries {0}     Medicine {1}", state.batteries, state.medicine) + "\n" +
                Loc.T("Hope {0}/{2}     Noise {1}/{2}", state.hope, state.noise, Balance.Get("meter_max")) + "\n" +
                Loc.T("With you: {0}", string.Join(", ", party)) +
                (earned > 0 ? "\n<color=" + StoryText.HighlightColor + ">" + Loc.T("+{0} tokens", earned) + "</color>" : ""),
                40, 0.08f, 0.44f, 0.92f, 0.63f);

            if (next == null)
            {
                Ui.Label("NotBuilt", panel, Loc.T("Chapter {0} is not built yet.", chapter.number + 1), 36,
                    0.05f, 0.18f, 0.95f, 0.25f, Ui.Muted);
            }
            else if (wait?.secondsLeft == null)
            {
                Ui.Button("NextChapterButton", panel, "NEXT CHAPTER", Ui.Accent, onNext, 0.2f, 0.17f, 0.8f, 0.27f);
            }
            else
            {
                // The next chapter opens by itself when the time is up, or at once for an ad or tokens.
                var label = Ui.Label("WaitLabel", panel, "", 42, 0.05f, 0.245f, 0.95f, 0.295f, Ui.Accent);
                label.fontStyle = FontStyles.Bold;
                var shown = -1L;
                Fx.Run(dt =>
                {
                    if (label == null) return false;
                    var left = wait.secondsLeft();
                    if (left <= 0)
                    {
                        wait.onReady();
                        return false;
                    }
                    if (left != shown) label.text = Loc.T("CHAPTER {0} OPENS IN {1}", next.number, ChapterGate.Countdown(shown = left));
                    return true;
                });

                Ui.Button("WaitAdButton", panel, wait.adReady ? "WATCH AN AD" : "NO CONNECTION", wait.adReady ? Ui.Good : Ui.Disabled,
                    wait.onAd, 0.06f, 0.155f, 0.49f, 0.235f, 38f).interactable = wait.adReady;
                var canPay = wait.tokens >= wait.tokenCost;
                Ui.Button("WaitTokensButton", panel,
                    Loc.T("USE {0} TOKENS", wait.tokenCost) + "\n<size=60%>" + Loc.T("you have {0}", wait.tokens) + "</size>",
                    canPay ? Ui.Accent : Ui.Disabled, wait.onTokens, 0.51f, 0.155f, 0.94f, 0.235f, 38f).interactable = canPay;
            }
            Ui.Button("TitleButton", panel, "BACK TO TITLE", Ui.SlateLight, onTitle, 0.2f, 0.04f, 0.8f, 0.13f);
        }

        /// <summary>The privacy question, asked once before the first game.</summary>
        public static void Consent(RectTransform root, Action<bool> onAnswer)
        {
            Ui.Panel("ConsentDim", root, new Color(0f, 0f, 0f, 0.85f), 0f, 0f, 1f, 1f, blocksTaps: true);
            var panel = Ui.Panel("ConsentPanel", root, Ui.Navy, 0.07f, 0.24f, 0.93f, 0.76f).rectTransform;
            Ui.Label("Header", panel, "YOUR PRIVACY", 64, 0.05f, 0.84f, 0.95f, 0.95f, Ui.Accent).fontStyle = FontStyles.Bold;
            Ui.Label("Text", panel,
                "Seven Dawns can record how the game is played: which choices are made and where players get stuck. " +
                "Nothing that names you is kept. It helps us fix what is too hard, and lets ads suit you better.",
                40, 0.08f, 0.48f, 0.92f, 0.82f);
            Ui.Label("Note", panel, "The game plays the same either way. You can change this in Settings at any time.",
                32, 0.08f, 0.34f, 0.92f, 0.46f, Ui.Muted);
            Ui.Button("ConsentAcceptButton", panel, "ALLOW", Ui.Accent, () => onAnswer(true), 0.08f, 0.08f, 0.48f, 0.26f);
            Ui.Button("ConsentDeclineButton", panel, "NO THANKS", Ui.SlateLight, () => onAnswer(false), 0.52f, 0.08f, 0.92f, 0.26f);
        }
        /// <summary>The last screen of a run: which ending, its last lines, who made it, and how many endings are found.</summary>
        public static void Ending(RectTransform root, Ending ending, Node node, GameState state, int found, int total, int earned,
            Action onReplay, Action onGallery, Action onTitle)
        {
            var panel = Ui.Panel("EndingPanel", root, Ui.Slate, 0.05f, 0.10f, 0.95f, 0.885f).rectTransform;
            Fx.Pop(panel, 0.94f);
            Ui.Label("Tone", panel, (ending?.tone ?? "ending").ToUpperInvariant(), 36, 0.05f, 0.925f, 0.95f, 0.975f, Ui.Muted);
            Ui.Label("Header", panel, (ending?.title ?? "The End").ToUpperInvariant(), 84, 0.05f, 0.82f, 0.95f, 0.925f, Ui.Accent)
                .fontStyle = FontStyles.Bold;

            var art = Ui.Panel("EndingArt", panel, Color.clear, 0.2f, 0.60f, 0.8f, 0.81f);
            if (!Art.Show(art, ending?.art))
            {
                art.color = Ui.Placeholder(ending?.art ?? "END", 0.5f, 0.45f);
                Ui.Label("Id", art.transform, ending?.art ?? "", 30, 0.05f, 0.05f, 0.95f, 0.95f);
            }

            var text = string.IsNullOrEmpty(node.text) ? ending?.text : node.text;
            var lines = Ui.Label("Text", panel, StoryText.Rich(text, state), 50, 0.07f, 0.38f, 0.93f, 0.59f);
            lines.fontStyle = FontStyles.Bold;
            Fx.Reveal(lines, CaptionWordsPerSecond * 0.6f);

            var party = new List<string>();
            foreach (var member in state.party) party.Add(MemberName(state, member.id));
            Ui.Label("Recap", panel, Loc.T("On the roof: {0}", string.Join(", ", party)) + "\n" +
                Loc.T("Endings found: {0} of {1}", found, total) +
                (earned > 0 ? "     <color=" + StoryText.HighlightColor + ">" + Loc.T("New ending  +{0} tokens", earned) + "</color>" : ""),
                36, 0.07f, 0.285f, 0.93f, 0.37f, Ui.Muted);

            Ui.Button("ReplayButton", panel, "PLAY AGAIN", Ui.Accent, onReplay, 0.15f, 0.175f, 0.85f, 0.265f);
            Ui.Button("GalleryButton", panel, "ENDINGS", Ui.SlateLight, onGallery, 0.15f, 0.085f, 0.485f, 0.16f, 36f);
            Ui.Button("TitleButton", panel, "TITLE", Ui.SlateLight, onTitle, 0.515f, 0.085f, 0.85f, 0.16f, 36f);
        }

        /// <summary>Every ending as a card: found ones with their title and tone, the rest as question marks.</summary>
        public static void Gallery(RectTransform root, EndingTable table, Profile profile, Action onClose)
        {
            var panel = Ui.Panel("GalleryPanel", root, new Color(0.04f, 0.06f, 0.11f, 1f), 0f, 0f, 1f, 1f, blocksTaps: true).rectTransform;
            var found = table.endings.FindAll(e => profile.HasEnding(e.id)).Count;
            Ui.Label("Header", panel, "ENDINGS", 80, 0.05f, 0.88f, 0.95f, 0.96f, Ui.Accent).fontStyle = FontStyles.Bold;
            Ui.Label("Count", panel, found + " of " + table.endings.Count + " found", 40, 0.05f, 0.83f, 0.95f, 0.88f, Ui.Muted);

            var height = 0.68f / Mathf.Max(1, table.endings.Count);
            for (var i = 0; i < table.endings.Count; i++)
            {
                var ending = table.endings[i];
                var has = profile.HasEnding(ending.id);
                var top = 0.82f - i * height;
                var card = Ui.Panel("Ending_" + ending.id, panel, has ? Ui.SlateLight : Ui.Shade, 0.06f, top - height + 0.01f, 0.94f, top).rectTransform;
                Ui.Label("Title", card, has ? ending.title : "? ? ?", 44, 0.04f, 0.1f, 0.62f, 0.9f, has ? Color.white : Ui.Muted,
                    TextAlignmentOptions.Left).fontStyle = FontStyles.Bold;
                Ui.Label("Tone", card, has ? ending.tone : "not found yet", 32, 0.62f, 0.1f, 0.96f, 0.9f, Ui.Muted, TextAlignmentOptions.Right);
            }
            Ui.Button("GalleryCloseButton", panel, "CLOSE", Ui.Accent, onClose, 0.2f, 0.04f, 0.8f, 0.11f);
        }

        // The scene seen through a door viewer: everything outside one round lens is black.
        static void Peephole(RectTransform root)
        {
            // The lens is square on screen: 0.9 of the width is about 0.506 of the height at 9:16.
            const float x0 = 0.05f, x1 = 0.95f, y0 = 0.385f, y1 = 0.891f;
            Ui.Panel("PeepholeLens", root, Color.white, x0, y0, x1, y1).sprite = Lens();
            Ui.Panel("PeepholeLeft", root, Color.black, 0f, 0f, x0, 0.925f);
            Ui.Panel("PeepholeRight", root, Color.black, x1, 0f, 1f, 0.925f);
            Ui.Panel("PeepholeTop", root, Color.black, x0, y1, x1, 0.925f);
            Ui.Panel("PeepholeBottom", root, Color.black, x0, 0f, x1, y0);
        }

        static Sprite lens;

        // Clear in the middle, darkening toward the rim and solid black outside it.
        static Sprite Lens()
        {
            if (lens != null) return lens;
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var d = Vector2.Distance(new Vector2(x, y), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                    var alpha = d >= 0.97f ? 1f : Mathf.Pow(Mathf.Clamp01((d - 0.45f) / 0.52f), 2.2f) * 0.85f;
                    pixels[y * size + x] = new Color32(0, 0, 0, (byte)(alpha * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return lens = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        static void TapCatcher(RectTransform root, Action onTap)
        {
            var image = Ui.Panel("TapToContinue", root, Color.clear, 0f, 0f, 1f, 1f, blocksTaps: true);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = UnityEngine.UI.Selectable.Transition.None;
            button.onClick.AddListener(() => onTap());
        }

        static void Hint(RectTransform root) =>
            Ui.Label("Hint", root, "Tap to continue", 34, 0.1f, 0.06f, 0.9f, 0.10f, Ui.Muted);

        static void Characters(RectTransform root, List<string> ids)
        {
            const float width = 0.24f, gap = 0.04f;
            var x = 0.5f - (ids.Count * width + (ids.Count - 1) * gap) / 2f;
            var phase = 0f;
            foreach (var id in ids)
            {
                Art.Character(root, id, x, 0.40f, x + width, 0.70f, phase);
                x += width + gap;
                phase += 1.3f;
            }
        }
    }
}
