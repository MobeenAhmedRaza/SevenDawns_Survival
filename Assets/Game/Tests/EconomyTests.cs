using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SevenDawns.Tests
{
    /// <summary>Checks tokens, the shop, purchases, the wait before chapters, consent and the translation tables.</summary>
    public class EconomyTests
    {
        Profile profile;
        long now;

        [SetUp]
        public void Begin()
        {
            Balance.Current = Balance.Parse(RulesTests.Sheet);
            ProfileStore.Use(profile = new Profile());
            now = 1000;
            Clock.Source = () => now;
            Services.Reset();
        }

        [TearDown]
        public void End()
        {
            Balance.Current = null;
            ProfileStore.Use(null);
            Clock.Source = () => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            Services.Reset();
            Loc.Use(Loc.Default);
        }

        static GameState Run(string chapterId = "chapter2")
        {
            var state = GameState.NewGame(null, 1);
            state.chapterId = chapterId;
            return state;
        }

        static Chapter ChapterNumber(int number) => new Chapter { id = "chapter" + number, number = number };

        // ---------- shop ----------

        [Test]
        public void TheShopFile_HasNoDataErrors()
        {
            Balance.Current = null;
            var catalog = ShopCatalog.Load();
            Assert.GreaterOrEqual(catalog.items.Count, 4);
            Assert.IsEmpty(Shop.Validate(catalog), string.Join("\n", Shop.Validate(catalog)));
        }

        [Test]
        public void Buying_TakesTokens_AppliesTheItem_AndSellsOutForTheChapter()
        {
            var item = new ShopItem { id = "water", title = "Water", cost = 20, limit = 1, effects = { "water +4" } };
            var state = Run();
            profile.tokens = 50;

            Assert.IsTrue(Shop.Buy(profile, state, item));
            Assert.AreEqual(30, profile.tokens);
            Assert.AreEqual(4, state.water);
            Assert.IsTrue(Shop.SoldOut(state, item));
            Assert.IsFalse(Shop.Buy(profile, state, item), "One for each chapter.");
            Assert.AreEqual(30, profile.tokens, "A refused purchase costs nothing.");

            state.chapterId = "chapter3";
            Assert.AreEqual(1, Shop.Left(state, item), "A new chapter restocks.");
            Assert.IsTrue(Shop.Buy(profile, state, item));
            Assert.IsFalse(Shop.Buy(profile, Run("chapter4"), item), "10 tokens is not enough.");

            var loaded = SaveSystem.FromJson(SaveSystem.ToJson(state));
            Assert.IsTrue(Shop.SoldOut(loaded, item), "What was bought is in the save.");
        }

        [Test]
        public void NothingIsSold_AfterTheRunIsOver()
        {
            var item = new ShopItem { id = "food", title = "Food", cost = 1, effects = { "food +4" } };
            profile.tokens = 10;
            var lost = Run();
            lost.failure = FailStates.Wasted;
            Assert.IsFalse(Shop.Buy(profile, lost, item));
            var ended = Run();
            ended.endingId = "home_to_maya";
            Assert.IsFalse(Shop.Buy(profile, ended, item));
            Assert.IsFalse(Shop.CanBuy(profile, null, item));
        }

        [Test]
        public void Validator_CatchesBadShopItems()
        {
            var catalog = ShopCatalog.FromJson(
                "{\"items\":[{\"id\":\"a\",\"title\":\"A\",\"cost\":0,\"effects\":[\"watr +1\"]},{\"id\":\"a\",\"title\":\"\",\"cost\":5}]}");
            Assert.GreaterOrEqual(Shop.Validate(catalog).Count, 4);
        }

        // ---------- tokens and purchases ----------

        [Test]
        public void AChapter_PaysOnce()
        {
            var state = Run();
            Assert.AreEqual(10, Wallet.PayForChapter(profile, state));
            Assert.AreEqual(0, Wallet.PayForChapter(profile, state), "Drawing the screen again pays nothing.");
            state.chapterId = "chapter3";
            Assert.AreEqual(10, Wallet.PayForChapter(profile, state));
            Assert.AreEqual(20, profile.tokens);
            Assert.IsFalse(Wallet.Spend(profile, 21));
            Assert.IsFalse(Wallet.Spend(profile, -5));
            Assert.IsTrue(Wallet.Spend(profile, 20));
        }

        [Test]
        public void Purchases_AreGranted_AndAOneTimeProductIsSafeToGrantTwice()
        {
            Assert.IsTrue(Products.Grant(profile, "tokens_small"));
            Assert.IsTrue(Products.Grant(profile, "tokens_small"));
            Assert.AreEqual(200, profile.tokens, "A pack can be bought again.");

            Assert.IsTrue(Products.Grant(profile, Products.RemoveAds));
            Assert.IsTrue(Products.Grant(profile, Products.RemoveAds));
            Assert.IsTrue(profile.removeAds);
            Assert.AreEqual(1, profile.purchases.Count);
            Assert.IsFalse(Products.Grant(profile, "no_such_thing"));

            var loaded = ProfileStore.FromJson(ProfileStore.ToJson(profile));
            Assert.IsTrue(loaded.removeAds);
            Assert.AreEqual(200, loaded.tokens);
        }

        [Test]
        public void WithAdsRemoved_OrOffline_NoAdIsShownBetweenChapters()
        {
            Assert.IsTrue(Services.CanShowInterstitial);
            Services.Online = () => false;
            Assert.IsFalse(Services.CanShowInterstitial);
            Services.Online = () => true;
            profile.removeAds = true;
            Assert.IsFalse(Services.CanShowInterstitial);
        }

        [Test]
        public void WithNoServices_NothingBreaks()
        {
            var rewarded = true;
            var closed = false;
            Services.Ads.ShowRewarded("test", watched => rewarded = watched);
            Services.Ads.ShowInterstitial("test", () => closed = true);
            Assert.IsFalse(rewarded, "No ad, no reward.");
            Assert.IsTrue(closed, "The game still moves on.");

            var bought = true;
            Services.Store.Buy(Products.All[0], ok => bought = ok);
            Assert.IsFalse(bought);
            Services.Notifications.Schedule("x", "t", "b", 5);
        }

        // ---------- the wait before a chapter ----------

        [Test]
        public void EarlyChapters_NeverWait()
        {
            Assert.IsTrue(ChapterGate.Check(profile, ChapterNumber(1), now));
            Assert.IsTrue(ChapterGate.Check(profile, ChapterNumber(2), now));
            Assert.IsFalse(ChapterGate.Check(profile, ChapterNumber(3), now));
        }

        [Test]
        public void ALaterChapter_OpensWhenTheTimeIsUp_AndStaysOpen()
        {
            var chapter = ChapterNumber(3);
            var readyAt = ChapterGate.Begin(profile, chapter, now);
            Assert.AreEqual(now + 30 * 60, readyAt);
            Assert.AreEqual(readyAt, ChapterGate.Begin(profile, chapter, now + 100), "Looking again does not restart the wait.");
            Assert.AreEqual(30 * 60 - 100, ChapterGate.SecondsLeft(profile, chapter, now + 100));
            Assert.IsFalse(ChapterGate.Check(profile, chapter, readyAt - 1));

            // The wait survives closing the game.
            ProfileStore.Use(profile = ProfileStore.FromJson(ProfileStore.ToJson(profile)));
            Assert.IsTrue(ChapterGate.Check(profile, chapter, readyAt));
            Assert.IsTrue(ChapterGate.Check(profile, chapter, 0), "Once open, always open.");
            Assert.IsNull(profile.gateChapter);
            Assert.IsFalse(ChapterGate.Check(profile, ChapterNumber(4), readyAt), "The next one has its own wait.");
        }

        [Test]
        public void ALaterChapter_OpensForTokens_OrAnAd()
        {
            var chapter = ChapterNumber(3);
            ChapterGate.Begin(profile, chapter, now);
            profile.tokens = 29;
            Assert.IsFalse(ChapterGate.OpenWithTokens(profile, chapter));
            Assert.AreEqual(29, profile.tokens);
            profile.tokens = 45;
            Assert.IsTrue(ChapterGate.OpenWithTokens(profile, chapter));
            Assert.AreEqual(15, profile.tokens);
            Assert.IsTrue(ChapterGate.Check(profile, chapter, now));

            var four = ChapterNumber(4);
            ChapterGate.Begin(profile, four, now);
            ChapterGate.Open(profile, four);   // what a watched ad does
            Assert.IsTrue(ChapterGate.Check(profile, four, now));
        }

        [Test]
        public void TheCountdown_ReadsWell()
        {
            Assert.AreEqual("29:59", ChapterGate.Countdown(1799));
            Assert.AreEqual("00:05", ChapterGate.Countdown(5));
            Assert.AreEqual("2h 05m", ChapterGate.Countdown(7500));
        }

        // ---------- consent and analytics ----------

        [Test]
        public void PlayData_IsOnlyRecordedWithConsent()
        {
            var analytics = new MemoryAnalytics();
            Services.Analytics = analytics;

            Services.Track("choice", ("node", "a"));
            Assert.IsEmpty(analytics.Events, "Nothing before the player answers.");
            profile.consent = Consent.Declined;
            Services.Track("choice", ("node", "a"));
            Assert.IsEmpty(analytics.Events);
            profile.consent = Consent.Accepted;
            Services.Track("choice", ("node", "c1_dog"), ("option", "open"));
            Assert.AreEqual("choice node=c1_dog option=open", analytics.Events[0]);
        }

        [Test]
        public void AgeGroup_TakesTheYoungerPossibleAge()
        {
            Assert.AreEqual(AgeBand.Child, AgeBand.For(2014, 2027), "12 until the birthday");
            Assert.AreEqual(AgeBand.Teen, AgeBand.For(2013, 2027));
            Assert.AreEqual(AgeBand.Teen, AgeBand.For(2009, 2027), "17 until the birthday");
            Assert.AreEqual(AgeBand.Adult, AgeBand.For(2008, 2027));
            Assert.AreEqual(AgeBand.Child, AgeBand.For(2027, 2027));
        }

        [Test]
        public void AgeGroup_RefusesImpossibleYears()
        {
            foreach (var year in new[] { 0, 95, 1900, 2028, 9999 })
                Assert.AreEqual(AgeBand.Unknown, AgeBand.For(year, 2027), year.ToString());
        }

        [Test]
        public void OnlyAdults_AreAskedAboutPlayData()
        {
            profile.SetAge(AgeBand.Adult);
            Assert.AreEqual(Consent.Unknown, profile.consent, "An adult is still to be asked.");
            profile.consent = Consent.Accepted;
            profile.SetAge(AgeBand.Teen);
            Assert.AreEqual(Consent.Declined, profile.consent, "An earlier yes does not count for a younger player.");
            Assert.AreEqual(AgeBand.Teen, ProfileStore.FromJson(ProfileStore.ToJson(profile)).ageBand);
        }

        [Test]
        public void MinigameFails_AreCountedForTheSkipOffer()
        {
            profile.minigameFails.AddRange(new[] { "c1_fix", "c1_grab", "c1_fix", "c1_fix" });
            Assert.AreEqual(3, profile.FailsAt("c1_fix"));
            Assert.AreEqual(0, profile.FailsAt("c5_code"));
            var loaded = ProfileStore.FromJson(ProfileStore.ToJson(profile));
            Assert.AreEqual(3, loaded.FailsAt("c1_fix"));
            Assert.IsTrue(ProfileStore.FromJson("{\"version\":1}").purchases != null, "An older profile still loads.");
        }

        // ---------- translation ----------

        [Test]
        public void Text_IsTranslatedFromATable_AndStaysEnglishWithoutARow()
        {
            Loc.Use("xx", "# a comment\n\"NEW GAME\",\"NUEVO JUEGO\"\n\"CHAPTER {0}\",\"CAPITULO {0}\"\n\"Say \"\"hi\"\", then go\",\"Di \"\"hola\"\"\"\nplain,simple\n\"EMPTY\",\"\"\n");
            Assert.AreEqual("NUEVO JUEGO", Loc.T("NEW GAME"));
            Assert.AreEqual("CAPITULO 3", Loc.T("CHAPTER {0}", 3));
            Assert.AreEqual("Di \"hola\"", Loc.T("Say \"hi\", then go"));
            Assert.AreEqual("simple", Loc.T("plain"));
            Assert.AreEqual("CONTINUE", Loc.T("CONTINUE"), "No row: English.");
            Assert.AreEqual("EMPTY", Loc.T("EMPTY"), "An empty translation: English.");
            Assert.IsNull(Loc.T(null));

            Loc.Use(Loc.Default);
            Assert.AreEqual("NEW GAME", Loc.T("NEW GAME"));
            Assert.AreEqual("\"a \"\"b\"\"\",\"\"", Loc.Row("a \"b\""));
        }

        [Test]
        public void ALanguageWithNoStoryFiles_FallsBackToTheOriginal()
        {
            Loc.Use("zz");
            Balance.Current = null;
            Assert.IsNotNull(Chapter.Load("chapter1"));
            Assert.AreEqual(7, EndingTable.Load().endings.Count);
        }
    }
}
