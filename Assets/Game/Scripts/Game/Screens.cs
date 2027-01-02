using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;

namespace SevenDawns
{
    /// <summary>One method per screen. Each fills an empty root.</summary>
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
            public Func<bool> adReady;
            public int tokenCost, tokens;
            public Action onAd, onTokens, onReady;
        }

        public static void Title(RectTransform root, bool canContinue, int tokens, Action<string> onNew, Action onContinue,
            Action onMenu, Action onShop, Action onShare)
        {
            Ui.Panel("TitleShade", root, new Color(0.04f, 0.06f, 0.11f, 0.4f), 0f, 0f, 1f, 1f);
            Art.Picture("Logo", root, "LOGO", 0.03f, 0.60f, 0.97f, 0.90f);
            Ui.Label("Tagline", root, "Seven days. One shelter. Show them a light.", 40, 0.08f, 0.565f, 0.92f, 0.605f);
            Ui.Label("NameLabel", root, "Your name", 36, 0.15f, 0.505f, 0.85f, 0.545f, Ui.Muted);
            var field = Ui.Input("NameField", root, "Elias", GameState.NameMaxLength, 0.15f, 0.43f, 0.85f, 0.50f);
            Ui.Button("NewGameButton", root, "NEW GAME", Ui.Accent, () => onNew(field.text), 0.2f, 0.30f, 0.8f, 0.38f, icon: "right");
            if (canContinue)
                Ui.Button("ContinueButton", root, "CONTINUE", Ui.Good, onContinue, 0.2f, 0.20f, 0.8f, 0.28f, icon: "return");
            Ui.Button("SettingsButton", root, "SETTINGS", Ui.SlateLight, onMenu, 0.2f, 0.115f, 0.49f, 0.175f, 34f, "gear");
            Ui.Button("ShopButton", root, "SHOP", Ui.SlateLight, onShop, 0.51f, 0.115f, 0.8f, 0.175f, 34f, "shoppingCart");
            var purse = Ui.Box("Purse", root, Ui.Slate, 0.04f, 0.925f, 0.46f, 0.97f, corners: 1.5f).rectTransform;
            Art.Picture("Coin", purse, "ICON_TOKEN", 0.03f, 0.1f, 0.2f, 0.9f);
            Ui.Heading("Tokens", purse, Loc.T("TOKENS  {0}", tokens), 34, 0.22f, 0.05f, 0.97f, 0.95f, Ui.Accent, TextAlignmentOptions.Left);
            Ui.Button("ShareButton", root, "SHARE", Ui.SlateLight, onShare, 0.66f, 0.922f, 0.96f, 0.973f, 32f, "share2");
            Ui.Label("BuildNote", root, "Placeholder sound", 28, 0.05f, 0.05f, 0.95f, 0.09f, Ui.Muted);
        }

        public static void Card(RectTransform root, Chapter chapter, Node node, GameState state, Action onContinue)
        {
            TapCatcher(root, onContinue);
            Ui.Panel("CardShade", root, new Color(0.04f, 0.06f, 0.11f, 0.72f), 0f, 0f, 1f, 1f);
            Ui.Label("ChapterNumber", root, "CHAPTER " + chapter.number, 60, 0.1f, 0.60f, 0.9f, 0.66f, Ui.Muted);
            Ui.Heading("ChapterTitle", root, (chapter.title ?? "").ToUpperInvariant(), 120, 0.06f, 0.46f, 0.94f, 0.60f, Ui.Accent);
            Ui.Label("ChapterDay", root, StoryText.Rich(node.text, state), 54, 0.1f, 0.38f, 0.9f, 0.45f);
            Hint(root);
        }

        public static void Beat(RectTransform root, Node node, GameState state, Action onContinue)
        {
            var peephole = node.view == "peephole";
            Characters(root, node.characters, state, peephole);
            if (peephole) Peephole(root);
            var panel = Ui.Box("Caption", root, Ui.Slate, 0.04f, 0.10f, 0.96f, 0.30f).rectTransform;
            var caption = Ui.Label("CaptionText", panel, StoryText.Rich(node.text, state), 56, 0.05f, 0.08f, 0.95f, 0.92f);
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

            var panel = Ui.Box("ChatPanel", root, Ui.Slate, 0.05f, 0.14f, 0.95f, 0.82f).rectTransform;
            Ui.Heading("ChatHeader", panel, (node.speaker ?? "").ToUpperInvariant(), 44, 0.05f, 0.90f, 0.95f, 0.98f, Ui.Accent);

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
                    var box = Ui.Box("ChatBubbleYou", panel, line.failed ? Ui.Disabled : Ui.Columns[0], 0.20f, bottom, 0.84f, top);
                    Ui.Label("Text", box.transform, text, 40, 0.05f, 0.08f, 0.95f, 0.92f, null, TextAlignmentOptions.Right);
                    Art.Portrait(box.transform, "Elias", 1.02f, 0f, 1.20f, 1f);
                    bubble = box.gameObject;
                }
                else
                {
                    var box = Ui.Box("ChatBubble", panel, Ui.SlateLight, 0.16f, bottom, 0.80f, top);
                    // The radio is only a voice, so a speaker with no portrait gets a signal instead.
                    if (Art.Portrait(box.transform, line.speaker, -0.20f, 0f, -0.02f, 1f) == null)
                        Ui.Icon(box.transform, "signal3", Ui.Accent, -0.17f, 0.2f, -0.05f, 0.8f);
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
                    var label = (open || string.IsNullOrEmpty(option.lockedReason) ? option.title : option.lockedReason);
                    var button = Ui.Button("Reply_" + option.id, replies.transform, label, open ? Ui.Columns[0] : Ui.Disabled,
                        () => onChoose(optionId), 0f, 1f - (i + 1) * height + 0.03f, 1f, 1f - i * height - 0.03f, 38f);
                    button.interactable = open;
                    if (tags.Count == 0) continue;
                    // What it costs goes under the words.
                    ((RectTransform)button.transform.Find("Label")).anchorMin = new Vector2(0.05f, 0.46f);
                    Ui.Label("Tags", button.transform, string.Join("     ", tags), 30, 0.05f, 0.17f, 0.95f, 0.48f, Ui.Accent);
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
            var prompt = Ui.Box("Prompt", root, Ui.Slate, 0.04f, 0.77f, 0.96f, 0.88f).rectTransform;
            Ui.Label("PromptText", prompt, StoryText.Rich(node.text, state), 56, 0.05f, 0.08f, 0.95f, 0.92f)
                .fontStyle = FontStyles.Bold;

            RectTransform fill = null;
            if (node.timer > 0)
            {
                var bar = Ui.Panel("TimerBar", root, new Color(0f, 0f, 0f, 0.7f), 0.05f, 0.728f, 0.95f, 0.76f).rectTransform;
                fill = Ui.Panel("TimerFill", bar, Ui.Danger, 0f, 0f, 1f, 1f).rectTransform;
                Ui.Label("TimerHint", bar, "Choose fast", 32, 0f, 0.05f, 1f, 0.95f).fontStyle = FontStyles.Bold;
            }

            const float margin = 0.04f, gap = 0.025f;
            var count = node.options.Count;
            var width = (1f - 2f * margin - gap * (count - 1)) / count;

            if (plan)
            {
                FloorPlan(root, node, runner, onChoose);
                return fill;
            }

            for (var i = 0; i < count; i++)
            {
                var option = node.options[i];
                var available = runner.IsAvailable(option);
                var x0 = margin + i * (width + gap);
                var colour = !available ? Ui.Disabled : Ui.Columns[i % Ui.Columns.Length];
                var column = Ui.Box("Option_" + option.id, root, colour, x0, 0.10f, x0 + width, 0.71f).rectTransform;

                Ui.Heading("Title", column, (option.title ?? "").ToUpperInvariant(), 54, 0.06f, 0.865f, 0.94f, 0.97f);
                var subtitle = available || string.IsNullOrEmpty(option.lockedReason) ? option.subtitle : option.lockedReason;
                Ui.Label("Subtitle", column, StoryText.Rich(subtitle, state), 38, 0.07f, 0.745f, 0.93f, 0.865f);

                // A place fills its frame; a person or a thing stands inside it.
                var frame = Ui.Panel("Frame", column, Ui.Navy, 0.06f, 0.335f, 0.94f, 0.735f).rectTransform;
                if (!string.IsNullOrEmpty(option.icon))
                {
                    if (option.icon.StartsWith("BG_")) Art.Crop(frame, option.icon, 0.02f, 0.015f, 0.98f, 0.985f);
                    else Art.Picture("Picture", frame, option.icon, 0.06f, 0.05f, 0.94f, 0.95f);
                }
                if (!available) Ui.Panel("Shade", frame, new Color(0f, 0f, 0f, 0.55f), 0f, 0f, 1f, 1f);
                var tags = Ui.Box("Tags", column, Ui.Shade, 0.06f, 0.185f, 0.94f, 0.32f, corners: 1.5f).rectTransform;
                Ui.Label("TagsText", tags, string.Join("\n", StoryText.Tags(option.tags, option.effects)), 36,
                    0.04f, 0.06f, 0.96f, 0.94f);

                var optionId = option.id;
                Ui.Button("ChooseButton", column, available ? "CHOOSE" : "LOCKED", Ui.Accent, () => onChoose(optionId),
                    0.06f, 0.03f, 0.94f, 0.165f, 40f, available ? null : "locked").interactable = available;
            }
            return fill;
        }

        // Where each room's marker lies on PLAN_SHELTER_FLOOR_PLAN, as fractions of the picture from the bottom left.
        static readonly (string zone, Rect rect)[] PlanZones =
        {
            ("PLAN_OPEN_SHELVES_ZONE", new Rect(0.215f, 0.49f, 0.29f, 0.28f)),
            ("PLAN_HIDDEN_LOCKER_ZONE", new Rect(0.70f, 0.49f, 0.16f, 0.28f)),
        };

        /// <summary>The shelter from above, with a marker on each room and a card under it. Either can be tapped.</summary>
        static void FloorPlan(RectTransform root, Node node, StoryRunner runner, Action<string> onChoose)
        {
            var width = root.rect.height * 0.41f;
            var plan = Art.Sized("FloorPlan", root, "PLAN_SHELTER_FLOOR_PLAN", 0.5f, 0.54f, new Vector2(width, width)).rectTransform;
            for (var i = 0; i < node.options.Count && i < PlanZones.Length; i++)
            {
                var option = node.options[i];
                var optionId = option.id;
                var available = runner.IsAvailable(option);

                var at = PlanZones[i].rect;
                var tap = Ui.Panel("Zone_" + option.id, plan, Color.clear, at.xMin, at.yMin, at.xMax, at.yMax, blocksTaps: true);
                tap.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (available) onChoose(optionId); });
                // The marker is drawn in the middle of its canvas, which is 1.6 times as tall as the marker.
                var size = at.height * width * 512f / 287f;
                Fx.Pulse(Art.Sized("Marker", tap.transform, PlanZones[i].zone, 0.5f, 0.5f, new Vector2(size, size)).transform);

                var x0 = i == 0 ? 0.04f : 0.51f;
                var card = Ui.Box("Option_" + option.id, root, available ? Ui.SlateLight : Ui.Disabled, x0, 0.10f, x0 + 0.45f, 0.325f).rectTransform;
                Ui.Heading("Title", card, (option.title ?? "").ToUpperInvariant(), 46, 0.05f, 0.78f, 0.95f, 0.96f);
                Ui.Label("Subtitle", card, StoryText.Rich(option.subtitle, runner.State), 36, 0.05f, 0.54f, 0.95f, 0.78f);
                Ui.Label("TagsText", card, string.Join("   ", StoryText.Tags(option.tags, option.effects)), 36, 0.05f, 0.38f, 0.95f, 0.54f, Ui.Accent);
                Ui.Button("ChooseButton", card, available ? "HERE" : "LOCKED", Ui.Accent, () => onChoose(optionId),
                    0.06f, 0.06f, 0.94f, 0.36f, 42f).interactable = available;
            }
        }

        /// <summary>Stands in for a real minigame: the tester picks how it went.</summary>
        public static void Minigame(RectTransform root, Node node, StoryRunner runner, Action<string> onChoose)
        {
            var panel = Ui.Box("MinigamePanel", root, Ui.Slate, 0.05f, 0.14f, 0.95f, 0.86f).rectTransform;
            Ui.Heading("Header", panel, "MINIGAME", 70, 0.05f, 0.86f, 0.95f, 0.96f, Ui.Accent);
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
            var panel = Ui.Box("RationsPanel", root, Ui.Slate, 0.04f, 0.10f, 0.96f, 0.88f).rectTransform;
            Ui.Heading("Header", panel, (node.text ?? "Rations").ToUpperInvariant(), 64, 0.05f, 0.90f, 0.95f, 0.98f, Ui.Accent);
            Stock(panel, "ICON_WATER", state.water, 0.24f, 0.835f);
            Stock(panel, "ICON_FOOD", state.food, 0.52f, 0.835f);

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
                    0.14f, 0f, 0.38f, 1f, null, TextAlignmentOptions.Left);
                Art.Portrait(row, member.id == GameState.Player ? "Elias" : member.id, 0f, 0.02f, 0.13f, 0.98f);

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
            var panel = Ui.Box("EventPanel", root, Ui.Slate, 0.04f, 0.12f, 0.96f, 0.44f).rectTransform;
            Ui.Label("EventText", panel, StoryText.Rich(randomEvent.text, state), 56, 0.05f, 0.30f, 0.95f, 0.94f)
                .fontStyle = FontStyles.Bold;
            var tags = Ui.Box("EventTags", panel, Ui.Shade, 0.15f, 0.07f, 0.85f, 0.26f).rectTransform;
            Ui.Label("EventTagsText", tags, string.Join("     ", StoryText.Tags(null, randomEvent.effects)), 40,
                0.04f, 0.06f, 0.96f, 0.94f, Ui.Accent);
            Hint(root);
        }

        public static void GameOver(RectTransform root, FailState failure, int chapterNumber, Action onRetry, Action onTitle)
        {
            var panel = Ui.Box("GameOverPanel", root, Ui.Slate, 0.05f, 0.14f, 0.95f, 0.86f).rectTransform;
            Fx.Pop(panel, 0.9f);
            Ui.Heading("Header", panel, (failure?.title ?? "Game over").ToUpperInvariant(), 84, 0.05f, 0.80f, 0.95f, 0.95f, Ui.Danger);
            Ui.Label("Text", panel, failure?.text ?? "", 50, 0.08f, 0.33f, 0.92f, 0.47f);
            Art.Picture("Picture", panel, failure?.id == FailStates.Overrun ? "CHR_DEAD" : "ELIAS_CRITICAL", 0.1f, 0.48f, 0.9f, 0.80f);
            Ui.Button("RetryButton", panel, "RETRY CHAPTER " + chapterNumber, Ui.Accent, onRetry, 0.15f, 0.20f, 0.85f, 0.32f);
            Ui.Button("TitleButton", panel, "BACK TO TITLE", Ui.SlateLight, onTitle, 0.2f, 0.06f, 0.8f, 0.16f, icon: "home");
        }

        public static void ChapterEnd(RectTransform root, Chapter chapter, Node node, GameState state,
            Chapter next, ChapterWait wait, int earned, Action onNext, Action onTitle)
        {
            var panel = Ui.Box("ChapterEndPanel", root, Ui.Slate, 0.05f, 0.12f, 0.95f, 0.88f).rectTransform;
            Fx.Pop(panel, 0.94f);
            Ui.Heading("Header", panel, Loc.T("CHAPTER {0} COMPLETE", chapter.number), 72, 0.05f, 0.86f, 0.95f, 0.96f, Ui.Accent);
            Ui.Label("Title", panel, chapter.title, 46, 0.05f, 0.79f, 0.95f, 0.85f, Ui.Muted);
            Ui.Label("CliffHanger", panel, StoryText.Rich(node.text, state), 52, 0.08f, 0.64f, 0.92f, 0.78f)
                .fontStyle = FontStyles.Bold;

            // What the player did this chapter, in the chapter's own words.
            var did = new List<string>();
            foreach (var line in chapter.recap)
                if (Conditions.All(state, line.conditions)) did.Add(StoryText.Rich(line.text, state));
            Ui.Label("Decisions", panel, string.Join("\n", did), 36, 0.08f, 0.31f, 0.92f, 0.415f, Ui.Muted);

            var stats = new[] { ("ICON_WATER", state.water), ("ICON_FOOD", state.food), ("ICON_BATTERIES", state.batteries),
                ("ICON_MEDICINE", state.medicine), ("ICON_HOPE", state.hope), ("ICON_NOISE", state.noise) };
            for (var i = 0; i < stats.Length; i++) Stock(panel, stats[i].Item1, stats[i].Item2, 0.04f + i * 0.155f, 0.575f, 0.145f);

            // Who is still with the player, and how they are.
            var left0 = 0.5f - state.party.Count * 0.085f;
            for (var i = 0; i < state.party.Count; i++)
            {
                var member = state.party[i];
                var spot = Ui.Rect("With_" + member.id, panel, left0 + i * 0.17f, 0.455f, left0 + (i + 1) * 0.17f, 0.565f);
                Art.Portrait(spot, member.id == GameState.Player ? "Elias" : member.id, 0.1f, 0.28f, 0.9f, 1f);
                Ui.Label("Health", spot, member.id == GameState.Dog ? MemberName(state, member.id) : Loc.T(HealthWord(member.health)), 28,
                    0f, 0f, 1f, 0.26f, member.id == GameState.Dog || member.health >= 3 ? Ui.Muted : Ui.Danger);
            }
            if (earned > 0) Ui.Label("Earned", panel, Loc.T("+{0} tokens", earned), 38, 0.08f, 0.42f, 0.92f, 0.455f, Ui.Accent);

            if (next == null)
            {
                Ui.Label("NotBuilt", panel, Loc.T("Chapter {0} is not built yet.", chapter.number + 1), 36,
                    0.05f, 0.18f, 0.95f, 0.25f, Ui.Muted);
            }
            else if (wait?.secondsLeft == null)
            {
                Ui.Button("NextChapterButton", panel, "NEXT CHAPTER", Ui.Accent, onNext, 0.2f, 0.17f, 0.8f, 0.27f, icon: "right");
            }
            else
            {
                // The next chapter opens by itself when the time is up, or at once for an ad or tokens.
                var label = Ui.Label("WaitLabel", panel, "", 42, 0.05f, 0.245f, 0.95f, 0.295f, Ui.Accent);
                label.fontStyle = FontStyles.Bold;
                var shown = -1L;

                // Ads load in the background, so one can become ready, or run out, while the player looks at this.
                Button adButton = null;
                var adShown = false;
                void DrawAdButton()
                {
                    if (adButton != null) UnityEngine.Object.Destroy(adButton.gameObject);
                    adShown = wait.adReady();
                    adButton = Ui.Button("WaitAdButton", panel, adShown ? Loc.T("WATCH AN AD") : NoAdReason(), adShown ? Ui.Good : Ui.Disabled,
                        wait.onAd, 0.06f, 0.155f, 0.49f, 0.235f, 38f, "movie");
                    adButton.interactable = adShown;
                }

                Fx.Run(dt =>
                {
                    if (label == null) return false;
                    if (wait.adReady() != adShown) DrawAdButton();
                    var left = wait.secondsLeft();
                    if (left <= 0)
                    {
                        wait.onReady();
                        return false;
                    }
                    if (left != shown) label.text = Loc.T("CHAPTER {0} OPENS IN {1}", next.number, ChapterGate.Countdown(shown = left));
                    return true;
                });

                DrawAdButton();
                var canPay = wait.tokens >= wait.tokenCost;
                Ui.Button("WaitTokensButton", panel,
                    Loc.T("USE {0} TOKENS", wait.tokenCost) + "\n<size=60%>" + Loc.T("you have {0}", wait.tokens) + "</size>",
                    canPay ? Ui.Accent : Ui.Disabled, wait.onTokens, 0.51f, 0.155f, 0.94f, 0.235f, 38f).interactable = canPay;
            }
            Ui.Button("TitleButton", panel, "BACK TO TITLE", Ui.SlateLight, onTitle, 0.2f, 0.04f, 0.8f, 0.13f, icon: "home");
        }

        /// <summary>The privacy question, asked once before the first game.</summary>
        public static void Consent(RectTransform root, Action<bool> onAnswer)
        {
            Ui.Panel("ConsentDim", root, new Color(0f, 0f, 0f, 0.85f), 0f, 0f, 1f, 1f, blocksTaps: true);
            var panel = Ui.Box("ConsentPanel", root, Ui.Navy, 0.07f, 0.24f, 0.93f, 0.76f).rectTransform;
            Ui.Heading("Header", panel, "YOUR PRIVACY", 64, 0.05f, 0.84f, 0.95f, 0.95f, Ui.Accent);
            Ui.Label("Text", panel,
                "Last Haven can record how the game is played: which choices are made and where players get stuck. " +
                "Nothing that names you is kept. It helps us fix what is too hard, and lets ads suit you better.",
                40, 0.08f, 0.48f, 0.92f, 0.82f);
            Ui.Label("Note", panel, "The game plays the same either way. You can change this in Settings at any time.",
                32, 0.08f, 0.34f, 0.92f, 0.46f, Ui.Muted);
            Ui.Button("ConsentAcceptButton", panel, "ALLOW", Ui.Accent, () => onAnswer(true), 0.08f, 0.08f, 0.48f, 0.26f);
            Ui.Button("ConsentDeclineButton", panel, "NO THANKS", Ui.SlateLight, () => onAnswer(false), 0.52f, 0.08f, 0.92f, 0.26f);
        }

        /// <summary>
        /// Asked on first launch. It does not say which ages are treated differently, so that nobody is led
        /// to give a wrong year. Only the age group is passed on.
        /// </summary>
        public static void Age(RectTransform root, Action<int> onAnswer)
        {
            Ui.Panel("AgeDim", root, new Color(0f, 0f, 0f, 0.85f), 0f, 0f, 1f, 1f, blocksTaps: true);
            // High on the screen, so the phone's keyboard does not cover it.
            var panel = Ui.Box("AgePanel", root, Ui.Navy, 0.07f, 0.40f, 0.93f, 0.90f).rectTransform;
            Ui.Heading("Header", panel, "YOUR AGE", 64, 0.05f, 0.84f, 0.95f, 0.95f, Ui.Accent);
            Ui.Label("Text", panel, "This story has danger, injury and loss in it. Which year were you born?",
                40, 0.08f, 0.62f, 0.92f, 0.82f);
            var field = Ui.Input("YearField", panel, "Year", 4, 0.25f, 0.45f, 0.75f, 0.59f);
            field.contentType = TMP_InputField.ContentType.IntegerNumber;
            var note = Ui.Label("Note", panel, "It sets which ads can be shown. Only your age group is kept, not the year.",
                32, 0.08f, 0.29f, 0.92f, 0.42f, Ui.Muted);
            Ui.Button("AgeContinueButton", panel, "CONTINUE", Ui.Accent, () =>
            {
                var band = int.TryParse(field.text, out var year) ? AgeBand.For(year, DateTime.Now.Year) : AgeBand.Unknown;
                if (band != AgeBand.Unknown)
                {
                    onAnswer(band);
                    return;
                }
                note.text = Loc.T("Please enter the year with all four digits.");
                note.color = Ui.Accent;
            }, 0.2f, 0.07f, 0.8f, 0.24f);
        }

        /// <summary>Why there is no ad to watch, for a button that cannot be used.</summary>
        public static string NoAdReason() => Services.Online() ? "NO AD RIGHT NOW" : "NO CONNECTION";

        /// <summary>The last screen of a run: which ending, its last lines, who made it, and how many endings are found.</summary>
        public static void Ending(RectTransform root, Ending ending, Node node, GameState state, int found, int total, int earned,
            Action onReplay, Action onGallery, Action onTitle)
        {
            var panel = Ui.Box("EndingPanel", root, Ui.Slate, 0.05f, 0.10f, 0.95f, 0.885f).rectTransform;
            Fx.Pop(panel, 0.94f);
            Ui.Label("Tone", panel, (ending?.tone ?? "ending").ToUpperInvariant(), 36, 0.05f, 0.945f, 0.95f, 0.98f, Ui.Muted);
            Ui.Heading("Header", panel, (ending?.title ?? "The End").ToUpperInvariant(), 84, 0.05f, 0.865f, 0.95f, 0.945f, Ui.Accent);

            Art.Picture("EndingArt", panel, ending?.art, 0.03f, 0.52f, 0.97f, 0.86f);

            var text = string.IsNullOrEmpty(node.text) ? ending?.text : node.text;
            var lines = Ui.Label("Text", panel, StoryText.Rich(text, state), 50, 0.07f, 0.35f, 0.93f, 0.51f);
            lines.fontStyle = FontStyles.Bold;
            Fx.Reveal(lines, CaptionWordsPerSecond * 0.6f);

            var party = new List<string>();
            foreach (var member in state.party) party.Add(MemberName(state, member.id));
            Ui.Label("Recap", panel, Loc.T("On the roof: {0}", string.Join(", ", party)) + "\n" +
                Loc.T("Endings found: {0} of {1}", found, total) +
                (earned > 0 ? "     <color=" + StoryText.HighlightColor + ">" + Loc.T("New ending  +{0} tokens", earned) + "</color>" : ""),
                36, 0.07f, 0.27f, 0.93f, 0.345f, Ui.Muted);

            Ui.Button("ReplayButton", panel, "PLAY AGAIN", Ui.Accent, onReplay, 0.15f, 0.165f, 0.85f, 0.26f, icon: "return");
            Ui.Button("GalleryButton", panel, "ENDINGS", Ui.SlateLight, onGallery, 0.15f, 0.07f, 0.485f, 0.15f, 36f, "trophy");
            Ui.Button("TitleButton", panel, "TITLE", Ui.SlateLight, onTitle, 0.515f, 0.07f, 0.85f, 0.15f, 36f, "home");
        }

        /// <summary>Every ending as a card: found ones with their title and tone, the rest as question marks.</summary>
        public static void Gallery(RectTransform root, EndingTable table, Profile profile, Action onClose)
        {
            var panel = Ui.Panel("GalleryPanel", root, new Color(0.04f, 0.06f, 0.11f, 1f), 0f, 0f, 1f, 1f, blocksTaps: true).rectTransform;
            var found = table.endings.FindAll(e => profile.HasEnding(e.id)).Count;
            Ui.Heading("Header", panel, "ENDINGS", 80, 0.05f, 0.88f, 0.95f, 0.96f, Ui.Accent);
            Ui.Label("Count", panel, found + " of " + table.endings.Count + " found", 40, 0.05f, 0.83f, 0.95f, 0.88f, Ui.Muted);

            var height = 0.68f / Mathf.Max(1, table.endings.Count);
            for (var i = 0; i < table.endings.Count; i++)
            {
                var ending = table.endings[i];
                var has = profile.HasEnding(ending.id);
                var top = 0.82f - i * height;
                var card = Ui.Box("Ending_" + ending.id, panel, has ? Ui.SlateLight : Ui.Slate, 0.06f, top - height + 0.01f, 0.94f, top).rectTransform;
                // An ending not found yet keeps its picture secret.
                if (has) Art.Picture("Picture", card, ending.art, 0.02f, 0.05f, 0.36f, 0.95f);
                else Ui.Icon(card, "locked", Ui.Muted, 0.02f, 0.25f, 0.36f, 0.75f);
                Ui.Heading("Title", card, has ? ending.title : "? ? ?", 40, 0.39f, 0.46f, 0.97f, 0.90f, has ? Color.white : Ui.Muted,
                    TextAlignmentOptions.Left);
                Ui.Label("Tone", card, has ? ending.tone : "not found yet", 32, 0.39f, 0.12f, 0.97f, 0.46f, Ui.Muted, TextAlignmentOptions.Left);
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

        /// <summary>An icon with a number beside it.</summary>
        static void Stock(RectTransform panel, string icon, int amount, float x, float y, float width = 0.24f)
        {
            var chip = Ui.Box("Stock_" + icon, panel, Ui.Shade, x, y, x + width, y + 0.055f, corners: 1.5f).rectTransform;
            Art.Picture("Icon", chip, icon, 0.06f, 0.08f, 0.52f, 0.92f);
            Ui.Heading("Amount", chip, amount.ToString(), 42, 0.52f, 0.05f, 0.94f, 0.95f);
        }

        // Feet go a little behind the caption, so people stand on the floor of the scene and not on the box.
        static void Characters(RectTransform root, List<string> entries, GameState state, bool peephole)
        {
            var feet = peephole ? 0.36f : 0.265f;
            var height = root.rect.height * (peephole ? 0.44f : 0.50f);
            var width = peephole ? 0.5f : 0.84f;
            // The dead are a crowd, so they stand at the back: drawn first.
            foreach (var crowd in new[] { true, false })
                for (var i = 0; i < entries.Count; i++)
                    if (entries[i].StartsWith("CHR_DEAD") == crowd)
                        Art.Character(root, entries[i], state, 0.5f + ((i + 0.5f) / entries.Count - 0.5f) * width, feet, height, i * 1.3f);
        }
    }
}
