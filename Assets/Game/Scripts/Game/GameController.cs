using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using CanvasScaler = UnityEngine.UI.CanvasScaler;
using GraphicRaycaster = UnityEngine.UI.GraphicRaycaster;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>Owns the canvas, runs the story and shows the screen for the current node.</summary>
    public class GameController : MonoBehaviour
    {
        const string FirstChapter = "chapter1";

        RectTransform safe, content, overlay, serviceLayer, timerFill;
        ShopScreen shop;
        IAdService ads;
        Splash splash;
        string retriedNode;     // the minigame node whose one retry has been used
        int earned;             // tokens the node on screen has just paid
        MinigameShell shell;
        Image background, dim, flash;
        Hud hud;
        DebugMenu debug;
        Menu menu;
        string backgroundId;
        Dictionary<string, Portion> plan;
        float timeLeft;
        Rect safeArea;
        Transform canvas;

        public StoryRunner Runner { get; private set; }

        /// <summary>The minigame on screen, or null.</summary>
        public MinigameShell Shell => shell;

        void Awake()
        {
            Fx.Clear();
            Sound.Init(gameObject);
            var profile = ProfileStore.Current;
            Loc.Use(profile.language);
            Ui.UseTextSize(profile.textSize);
            if (!profile.welcomed)
            {
                profile.welcomed = true;
                Wallet.Earn(profile, Balance.Get("tokens_start"));
                ProfileStore.Save();
            }

            BuildCanvas();
#if UNITY_ANDROID || UNITY_IOS
            Services.Ads = ads = new AdMobAds(serviceLayer);
#else
            Services.Ads = ads = new StubAds(serviceLayer);
#endif
            // Stand-ins until the store and analytics accounts exist. Each is replaced in this one place.
            Services.Store = new StubStore(serviceLayer);
            Services.Analytics = new MemoryAnalytics();
            Services.Notifications = new MemoryNotifications();
            Services.Online = () => Application.internetReachability != NetworkReachability.NotReachable;

            Runner = new StoryRunner();
            Runner.NodeEntered += OnNodeEntered;
            Runner.ChapterStarted += () =>
            {
                Write(SaveSystem.SaveCheckpoint);
                Services.Track("chapter_start", ("chapter", Runner.Chapter.id), ("day", Runner.State.day));
            };
            hud.SetVisible(false);
            splash = new Splash(canvas, ShowTitle);
        }

        void Update()
        {
            ApplySafeArea();
            Sound.Tick(Time.unscaledDeltaTime);
            ads.Tick(Time.unscaledDeltaTime);
            if (splash != null)
            {
                if (!splash.Tick(Time.unscaledDeltaTime)) splash = null;
                else if (splash.Covering) return;   // there is no game behind it yet
            }
            shop.Tick();
            if (Paused) return;   // the game waits while an overlay is up
            Fx.Tick(Time.deltaTime);
            hud.Tick(Time.deltaTime);
            shell?.Tick(Time.deltaTime);
            if (timerFill == null) return;

            timeLeft -= Time.deltaTime;
            timerFill.anchorMax = new Vector2(Mathf.Clamp01(timeLeft / Runner.Current.timer), 1f);
            if (timeLeft <= 0f)
            {
                timerFill = null;
                Choose(Runner.Current.defaultOption);
            }
        }

        /// <summary>The phone took the game away (a call, the home button): make sure everything is on disk.</summary>
        void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            if (Runner?.Current != null && hud.Visible) Write(SaveSystem.Save);
            ProfileStore.Save();
        }

        void OnApplicationQuit() => OnApplicationPause(true);

        /// <summary>True while a menu, the shop, an ad or a purchase covers the game.</summary>
        bool Paused => debug.IsOpen || menu.IsOpen || overlay.childCount > 0 || serviceLayer.childCount > 0;

        void BuildCanvas()
        {
            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            canvas = canvasObject.transform;
            Ui.Panel("Backdrop", canvas, Ui.Navy, 0f, 0f, 1f, 1f);
            // The scene fills the whole screen, behind a notch too; the interface keeps to the safe area.
            background = Ui.Panel("Background", canvas, Ui.Navy, 0f, 0f, 1f, 1f);
            // Sits over the art and under the interface: darkens for a flicker, whitens for a flash.
            dim = Ui.Panel("Dim", canvas, new Color(0f, 0f, 0f, 0f), 0f, 0f, 1f, 1f);
            safe = Ui.Rect("SafeArea", canvas, 0f, 0f, 1f, 1f);
            content = Ui.Rect("Content", safe, 0f, 0f, 1f, 1f);
            flash = Ui.Panel("Flash", safe, new Color(1f, 1f, 1f, 0f), 0f, 0f, 1f, 1f);
            hud = new Hud(safe);
            Ui.Button("ShopHudButton", hud.Root, "SHOP", Ui.SlateLight, () => shop.Open(), 0.46f, 0.886f, 0.62f, 0.916f, 26f, "shoppingCart");
            Ui.Button("MenuButton", hud.Root, "MENU", Ui.SlateLight, () => menu.Open(), 0.63f, 0.886f, 0.79f, 0.916f, 26f, "pause");
            overlay = Ui.Rect("Overlay", safe, 0f, 0f, 1f, 1f);
            shop = new ShopScreen(overlay, () => hud.Visible ? Runner.State : null, OnShopChanged);
            menu = new Menu(Ui.Rect("MenuOverlay", safe, 0f, 0f, 1f, 1f), () => Runner.Current != null && hud.Visible, OnSettingsChanged, ShowTitle);
            menu.Extras.Add(("GalleryMenuButton", "ENDINGS", ShowGallery));
            menu.Extras.Add(("ShopMenuButton", "SHOP", () => shop.Open()));
            menu.Extras.Add(("ShareMenuButton", "SHARE", ShareGame));
            // Ads and the purchase sheet go over everything else.
            serviceLayer = Ui.Rect("ServiceLayer", safe, 0f, 0f, 1f, 1f);

            // Editor and development builds only. The overlay is created last so it covers everything.
            if (Debug.isDebugBuild)
                Ui.Button("DebugButton", safe, "DEBUG", Ui.SlateLight, () => debug.Open(), 0.80f, 0.886f, 0.98f, 0.916f, 26f);
            debug = new DebugMenu(Ui.Rect("DebugOverlay", safe, 0f, 0f, 1f, 1f), () => Runner, Refresh, ShowTitle);
        }

        void ApplySafeArea()
        {
            var area = Screen.safeArea;
            if (area == safeArea || Screen.width == 0 || Screen.height == 0) return;
            safeArea = area;
            safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        }

        void ShowTitle()
        {
            debug.Close();
            menu.Close();
            shop.Close();
            Ui.Clear(overlay);
            timerFill = null;
            shell = null;
            Ui.Clear(content);
            hud.SetVisible(false);
            SetBackground(Art.Sprite("BG_TITLE") != null ? "BG_TITLE" : "BG_ROOF");   // the roof stands in until the title has its own picture
            Sound.Music("MUS_TITLE");
            Sound.Ambience(null);
            Sound.Voice(null);
            ShowTitleContent();
            AskFirst();
        }

        /// <summary>The questions of a first launch, one after the other: age, then privacy. Ads wait for both answers.</summary>
        void AskFirst()
        {
            var profile = ProfileStore.Current;
            if (profile.ageBand == AgeBand.Unknown)
                Screens.Age(overlay, band =>
                {
                    profile.SetAge(band);
                    ProfileStore.Save();
                    Ui.Clear(overlay);
                    AskFirst();
                });
            else if (profile.consent == Consent.Unknown)
                Screens.Consent(overlay, allowed =>
                {
                    profile.consent = allowed ? Consent.Accepted : Consent.Declined;
                    ProfileStore.Save();
                    Ui.Clear(overlay);
                    Services.Track("consent", ("allowed", allowed));
                    AskFirst();
                });
            else BeginAds();
        }

        static void BeginAds() =>
            Services.Ads.Begin(ProfileStore.Current.ageBand, ProfileStore.Current.consent == Consent.Accepted);

        static void ShareGame()
        {
            if (!Share.Game()) Debug.Log("No share sheet here. Copied instead: " + GUIUtility.systemCopyBuffer);
        }

        void NewGame(string playerName)
        {
            Services.Track("run_start");
            Runner.StartNew(GameState.NewGame(playerName, Environment.TickCount), FirstChapter);
        }

        /// <summary>A setting changed: apply it and draw the screen again in the new size or language.</summary>
        void OnSettingsChanged()
        {
            Ui.UseTextSize(ProfileStore.Current.textSize);
            BeginAds();
            if (Runner.Current != null && hud.Visible) Redraw();
            else ShowTitleKeepingMenu();
        }

        void ShowTitleKeepingMenu()
        {
            Ui.Clear(content);
            ShowTitleContent();
        }

        void ShowTitleContent() =>
            Screens.Title(content, SaveSystem.Load() != null, ProfileStore.Current.tokens, NewGame, ContinueGame,
                () => menu.Open(), () => shop.Open(), ShareGame);

        /// <summary>Something was bought: save the run, and show the new numbers.</summary>
        void OnShopChanged()
        {
            if (Runner.Current == null || !hud.Visible)
            {
                ShowTitleKeepingMenu();
                return;
            }
            Write(SaveSystem.Save);
            // A minigame in play is left as it is; any other screen is drawn again with the new supplies.
            if (Runner.Current.type == NodeType.Minigame) hud.Show(Runner.State);
            else Render();
        }

        void Choose(string optionId)
        {
            Services.Track("choice", ("node", Runner.Current.id), ("option", optionId));
            Runner.Choose(optionId);
        }

        void FinishMinigame(MinigameResult result)
        {
            var node = Runner.Current;
            var outcome = Minigames.Outcome(node, result.score);
            if (MinigameShell.IsFailure(node, outcome))
            {
                // Remembered across runs, so the skip can be offered to a player who keeps failing here.
                var fails = ProfileStore.Current.minigameFails;
                fails.Add(node.id);
                if (fails.Count > 200) fails.RemoveAt(0);
                ProfileStore.Save();
            }
            Services.Track("minigame", ("node", node.id), ("outcome", outcome.id), ("score", result.score));
            Runner.Finish(result);
        }

        void RetryMinigame() =>
            Services.Ads.ShowRewarded("minigame_retry", watched =>
            {
                if (!watched) return;
                retriedNode = Runner.Current.id;
                Render();
            });

        /// <summary>The wait before the next chapter, or an empty one if it is open.</summary>
        Screens.ChapterWait WaitFor(Chapter next)
        {
            var profile = ProfileStore.Current;
            var wait = new Screens.ChapterWait();
            if (next == null || ChapterGate.Check(profile, next, Clock.Now)) return wait;

            var readyAt = ChapterGate.Begin(profile, next, Clock.Now);
            Services.Notifications.Schedule("chapter_ready", "Last Haven", Loc.T("Chapter {0} is ready.", next.number), readyAt);

            void Opened(string how)
            {
                Services.Notifications.Cancel("chapter_ready");
                Services.Track("chapter_open", ("chapter", next.id), ("how", how));
                ProfileStore.Save();
                Render();
            }

            wait.secondsLeft = () => ChapterGate.SecondsLeft(profile, next, Clock.Now);
            wait.adReady = () => Services.Ads.RewardedReady;
            wait.tokenCost = Balance.Get("gate_tokens");
            wait.tokens = profile.tokens;
            wait.onReady = () => Opened("wait");
            wait.onTokens = () =>
            {
                if (ChapterGate.OpenWithTokens(profile, next)) Opened("tokens");
            };
            wait.onAd = () => Services.Ads.ShowRewarded("open_chapter", watched =>
            {
                if (!watched) return;
                ChapterGate.Open(profile, next);
                Opened("ad");
            });
            return wait;
        }

        /// <summary>On to the next chapter, by way of an ad for players who have not removed them.</summary>
        void NextChapter()
        {
            if (serviceLayer.childCount > 0) return;   // an ad is already up
            if (Runner.Chapter.number >= 2 && Services.CanShowInterstitial) Services.Ads.ShowInterstitial("chapter_end", Runner.Continue);
            else Runner.Continue();
        }

        void ContinueGame()
        {
            if (!Runner.Resume(SaveSystem.Load())) ShowTitle();
        }

        /// <summary>After a game over: back to the start of the chapter, as it was when the chapter began.</summary>
        void RetryChapter()
        {
            var checkpoint = SaveSystem.LoadCheckpoint();
            if (checkpoint == null)
            {
                ShowTitle();
                return;
            }
            checkpoint.seed = Environment.TickCount;   // a retry rolls different events
            hud.SetVisible(false);
            if (!Runner.Resume(checkpoint)) ShowTitle();
        }

        void OnNodeEntered()
        {
            plan = null;
            retriedNode = null;
            earned = 0;
            Write(SaveSystem.Save);
            Render(entered: true);
        }

        /// <summary>Saves and redraws after the debug menu changes the state.</summary>
        void Refresh()
        {
            Runner.CheckFailure();
            Write(SaveSystem.Save);
            Render();
        }

        void Write(Action<GameState> save)
        {
            try
            {
                save(Runner.State);
            }
            catch (IOException e)
            {
                Debug.LogWarning("Could not save: " + e.Message);
            }
        }

        /// <summary>Draws the current screen again after a setting changes, if a game is showing.</summary>
        void Redraw()
        {
            if (Runner.Current != null && hud.Visible) Render();
        }

        /// <summary>Draws the current node. Sounds and screen effects play only when it has just been entered.</summary>
        void Render(bool entered = false)
        {
            var node = Runner.Current;
            var state = Runner.State;

            Ui.Clear(content);
            timerFill = null;
            shell = null;
            SetBackground(node.background);
            hud.SetVisible(true);
            hud.Show(state);
            Sound.Music(state.music);
            Sound.Ambience(state.ambience);
            if (entered) PlayEntrance(node);

            if (Runner.HasFailed)
            {
                if (entered)
                {
                    Sound.Play(Sound.Fail);
                    Services.Track("fail", ("how", state.failure), ("chapter", state.chapterId), ("node", node.id));
                }
                Screens.GameOver(content, Runner.Table.FindFailure(state.failure), Runner.Chapter.number, RetryChapter, ShowTitle);
                return;
            }

            switch (node.type)
            {
                case NodeType.ChapterCard:
                    Screens.Card(content, Runner.Chapter, node, state, Runner.Continue);
                    break;
                case NodeType.Beat:
                    Screens.Beat(content, node, state, Runner.Continue);
                    break;
                case NodeType.Chat:
                    Screens.Chat(content, node, state, Runner.IsAvailable, Runner.Continue, Choose);
                    break;
                case NodeType.Choice:
                    timerFill = Screens.Choice(content, node, Runner, Choose);
                    timeLeft = node.timer;
                    break;
                case NodeType.Minigame:
                    var game = MinigameFactory.Create(node.minigame);
                    // A minigame that is not built yet shows a stand-in where the tester picks the outcome.
                    if (game == null) Screens.Minigame(content, node, Runner, Runner.Choose);
                    else
                    {
                        var player = ProfileStore.Current;
                        shell = new MinigameShell(content, node, Runner, game, FinishMinigame, new MinigameHelp
                        {
                            timeScale = player.easyMinigames ? Balance.Get("assist_time_percent") / 100f : 1f,
                            offerSkip = player.FailsAt(node.id) >= Balance.Get("assist_fails"),
                            retryWithAd = retriedNode != node.id && Services.Ads.RewardedReady ? RetryMinigame : (Action)null,
                        });
                    }
                    break;
                case NodeType.Rations:
                    plan = plan ?? DefaultPlan(state);
                    Screens.Rations(content, node, state, plan, SetPortion, () => Runner.Serve(plan));
                    break;
                case NodeType.Event:
                    Screens.Event(content, Runner.CurrentEvent, state, Runner.Continue);
                    break;
                case NodeType.ChapterEnd:
                    if (entered)
                    {
                        earned = Wallet.PayForChapter(ProfileStore.Current, state);
                        Write(SaveSystem.Save);   // the run remembers it has been paid
                        Services.Track("chapter_complete", ("chapter", state.chapterId), ("hope", state.hope), ("party", state.party.Count));
                    }
                    var next = Runner.NextChapter;
                    var wait = WaitFor(next);
                    ProfileStore.Save();
                    Screens.ChapterEnd(content, Runner.Chapter, node, state, next, wait, earned, NextChapter, ShowTitle);
                    break;
                case NodeType.Ending:
                    var profile = ProfileStore.Current;
                    if (entered)
                    {
                        if (profile.AddEnding(state.endingId)) Wallet.Earn(profile, earned = Balance.Get("tokens_ending"));
                        ProfileStore.Save();
                        Services.Track("ending", ("ending", state.endingId), ("day", state.day));
                    }
                    var found = Runner.Endings.endings.FindAll(e => profile.HasEnding(e.id)).Count;
                    Screens.Ending(content, Runner.CurrentEnding, node, state, found, Runner.Endings.endings.Count, earned,
                        () => NewGame(state.playerName), ShowGallery, ShowTitle);
                    break;
                default:
                    Debug.LogError("No screen for node type '" + node.type + "' (" + node.id + ").");
                    break;
            }
        }

        void ShowGallery() =>
            Screens.Gallery(overlay, Runner.Endings, ProfileStore.Current, () => Ui.Clear(overlay));

        void SetPortion(string memberId, Portion portion)
        {
            plan[memberId] = portion;
            Render();
        }

        /// <summary>The most generous plan the supplies allow, the same for everyone.</summary>
        static Dictionary<string, Portion> DefaultPlan(GameState state)
        {
            foreach (var portion in new[] { Portion.Full, Portion.Half, Portion.None })
            {
                var candidate = new Dictionary<string, Portion>();
                foreach (var member in state.party) candidate[member.id] = portion;
                if (Rations.CanServe(state, candidate)) return candidate;
            }
            return new Dictionary<string, Portion>();
        }

        void PlayEntrance(Node node)
        {
            Sound.Play(node.sfx);
            Sound.Voice(node.vo);
            if (ProfileStore.Current.calmScreen) return;
            foreach (var fx in node.fx)
            {
                switch (fx)
                {
                    case NodeFx.Shake:
                        Fx.Shake(content, 30f, 0.45f);
                        Fx.Shake(background.rectTransform, 18f, 0.45f);
                        break;
                    case NodeFx.Flicker:
                        Fx.Flicker(dim, 0f, 0.6f, 0.9f);
                        break;
                    case NodeFx.Flash:
                        Fx.Fade(flash, 0.85f, 0f, 0.4f);
                        break;
                }
            }
        }

        void SetBackground(string id)
        {
            id = string.IsNullOrEmpty(id) ? "BG_NONE" : id;
            if (id == backgroundId) return;
            backgroundId = id;

            Ui.Clear(background.transform);
            Art.Show(background, id);
            Art.Cover(background);

            // A new place fades up from black.
            var cover = Ui.Panel("SceneFade", background.transform, Color.black, 0f, 0f, 1f, 1f);
            Fx.Fade(cover, 1f, 0f, 0.35f, destroyAtEnd: true);
        }
    }
}
