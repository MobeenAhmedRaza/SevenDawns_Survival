using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SevenDawns.Tests
{
    static class Play
    {
        /// <summary>Takes one step, deciding at random wherever the player would decide.</summary>
        public static void Step(StoryRunner runner, Random random)
        {
            var node = runner.Current;
            if (NodeType.HasOptions(node))
            {
                var open = node.options.FindAll(runner.IsAvailable);
                Assert.IsNotEmpty(open, "Every option is locked on " + node.id);
                runner.Choose(open[random.Next(open.Count)].id);
            }
            else if (node.type == NodeType.Rations)
            {
                var plan = new Dictionary<string, Portion>();
                foreach (var member in runner.State.party)
                {
                    plan[member.id] = (Portion)random.Next(3);
                    if (!Rations.CanServe(runner.State, plan)) plan[member.id] = Portion.None;
                }
                runner.Serve(plan);
            }
            else
            {
                runner.Continue();
            }
        }

        /// <summary>Feeds everyone the same portion, or nothing if the supplies do not cover it.</summary>
        public static void ServeAll(StoryRunner runner, Portion portion)
        {
            var plan = new Dictionary<string, Portion>();
            foreach (var member in runner.State.party) plan[member.id] = portion;
            runner.Serve(Rations.CanServe(runner.State, plan) ? plan : new Dictionary<string, Portion>());
        }
    }

    /// <summary>Checks the shipped data: the chapter files, the event table and the balance sheet.</summary>
    public class StoryDataTests
    {
        const string ChapterId = "chapter1";

        [SetUp]
        public void ReadTheRealSheet() => Balance.Current = null;

        static StoryRunner NewRun(int seed = 1)
        {
            var runner = new StoryRunner();
            runner.StartNew(GameState.NewGame("Sam", seed), ChapterId);
            return runner;
        }

        [Test]
        public void Chapter1_HasNoDataErrors()
        {
            var errors = StoryValidator.Validate(Chapter.Load(ChapterId));
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void EventsFailStatesAndBalanceSheet_HaveNoDataErrors()
        {
            var table = EventTable.Load();
            Assert.IsNotEmpty(table.events);
            var errors = StoryValidator.Validate(table);
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void RandomRuns_ReachTheChapterEnd_AndCoverEveryNode()
        {
            var random = new Random(7);
            var visited = new HashSet<string>();
            var events = new HashSet<string>();

            for (var run = 0; run < 500; run++)
            {
                var runner = NewRun(run);
                for (var steps = 0; runner.Current.type != NodeType.ChapterEnd; steps++)
                {
                    Assert.Less(steps, 200, "Run " + run + " is stuck at " + runner.Current.id);
                    Assert.IsFalse(runner.HasFailed, "Chapter 1 should not be losable, but run " + run + " hit " + runner.State.failure);
                    visited.Add(runner.Current.id);
                    if (runner.CurrentEvent != null) events.Add(runner.CurrentEvent.id);
                    Play.Step(runner, random);
                }
                visited.Add(runner.Current.id);
                Assert.AreEqual(2, runner.State.day, "Night 1 should end on day 2.");
                Assert.AreEqual(Balance.Get("morning_hour"), runner.State.hour);
                Assert.LessOrEqual(runner.State.seenEvents.Count, 1);
            }

            foreach (var node in Chapter.Load(ChapterId).nodes)
                Assert.IsTrue(visited.Contains(node.id), "Never visited " + node.id);
            Assert.Greater(events.Count, 3, "The evening should bring a mix of events.");
        }

        [Test]
        public void Save_ResumesAtTheSameNode_WithoutRepeatingEffects()
        {
            var runner = NewRun();
            while (runner.Current.id != "c1_grab")
            {
                if (runner.Current.type == NodeType.Minigame) runner.Finish(new MinigameResult(false, 0));
                else runner.Continue();
            }
            runner.Finish(new MinigameResult(true, 100));
            runner.Continue();
            runner.Choose("open");   // the dog joins and adds noise

            var loaded = SaveSystem.FromJson(SaveSystem.ToJson(runner.State));
            var resumed = new StoryRunner();
            Assert.IsTrue(resumed.Resume(loaded));

            Assert.AreEqual("c1_dog_in", resumed.Current.id);
            Assert.AreEqual("Sam", loaded.playerName);
            Assert.AreEqual(Balance.Get("start_water") + Balance.Get("haul_great"), loaded.water);
            Assert.AreEqual(Balance.Get("start_noise") + 1, loaded.noise);
            Assert.AreEqual(13, loaded.hour);
            Assert.IsTrue(loaded.HasFlag("has_biscuit"));
            Assert.IsNotNull(loaded.Find(GameState.Dog));
            Assert.AreEqual(Member.MaxHealth, loaded.Find(GameState.Player).health);
        }

        [Test]
        public void Choices_ChangeTheState()
        {
            var runner = NewRun();
            while (runner.Current.id != "c1_scratch") Play.Step(runner, new Random(1));
            var hope = runner.State.hope;
            runner.Choose("shut");
            Assert.AreEqual(hope - 1, runner.State.hope);
            Assert.AreEqual("c1_dog_out", runner.Current.id);
            Assert.IsFalse(runner.State.HasFlag("has_biscuit"));
        }

        [Test]
        public void TheClock_CountsDownToRescue()
        {
            var state = GameState.NewGame(null);
            var atStart = (Balance.Get("total_days") - 1) * 24 + Balance.Get("rescue_hour") - Balance.Get("start_hour");
            Assert.AreEqual(atStart, state.HoursToRescue);

            Effects.Apply(state, "time 21");
            Assert.AreEqual(atStart - (21 - Balance.Get("start_hour")), state.HoursToRescue);

            state.day = 99;
            Assert.AreEqual(0, state.HoursToRescue);
        }
    }

    /// <summary>Checks the rules against a fixed sheet, so tuning the real one cannot break them.</summary>
    public class RulesTests
    {
        internal const string Sheet =
            "key,value,note\n" +
            "start_water,0\nstart_food,0\nstart_batteries,4\nstart_medicine,0\nstart_hope,6\nstart_noise,2\nstart_hour,9\n" +
            "total_days,7\nrescue_hour,6\nmorning_hour,7\n" +
            "meter_max,10\nnoise_stirring,4\nnoise_swarming,7\nnoise_overrun,10\nnoise_decay,1\nlow_supply,4\nlow_hope,2\n" +
            "ration_full,2\nration_half,1\nration_dog,1\nhalf_nights_to_lose,2\ndog_skip_hope,1\n" +
            "companion_death_hope,3\ntrust_full_night,1\ntrust_empty_night,1\n" +
            "tokens_start,20\ntokens_chapter,10\ntokens_ending,25\ntokens_ad,15\n" +
            "gate_free_chapters,2\ngate_minutes,30\ngate_tokens,30\nassist_fails,3\nassist_time_percent,150\n" +
            "# a reward used by the tests\nhaul,14,Supply grab\n";

        [SetUp]
        public void UseTheFixedSheet() => Balance.Current = Balance.Parse(Sheet);

        [TearDown]
        public void ForgetTheFixedSheet() => Balance.Current = null;

        static StoryRunner Run(string chapterJson, EventTable table = null, int seed = 1, params string[] effects)
        {
            var chapter = Chapter.FromJson(chapterJson);
            Assert.IsEmpty(StoryValidator.Validate(chapter), "The test chapter itself is broken.");
            var state = GameState.NewGame(null, seed);
            Effects.Apply(state, effects);
            var runner = new StoryRunner(id => chapter, table ?? new EventTable());
            runner.StartNew(state, "test");
            return runner;
        }

        // Six nights of rations, then rescue.
        static string SixNights()
        {
            var nodes = "{\"id\":\"start\",\"type\":\"card\",\"next\":\"night1\"}";
            for (var night = 1; night <= 6; night++)
                nodes += ",{\"id\":\"night" + night + "\",\"type\":\"rations\",\"next\":\"" + (night < 6 ? "night" + (night + 1) : "rescue") + "\"}";
            return "{\"id\":\"test\",\"start\":\"start\",\"nodes\":[" + nodes + ",{\"id\":\"rescue\",\"type\":\"ending\"}]}";
        }

        const string ThreeEvenings =
            "{\"id\":\"test\",\"start\":\"e1\",\"nodes\":[" +
            "{\"id\":\"e1\",\"type\":\"event\",\"next\":\"e2\"}," +
            "{\"id\":\"e2\",\"type\":\"event\",\"next\":\"e3\"}," +
            "{\"id\":\"e3\",\"type\":\"event\",\"next\":\"end\"}," +
            "{\"id\":\"end\",\"type\":\"ending\"}]}";

        static EventTable TwoEvents(int plainWeight = 1, int gatedWeight = 1) => EventTable.FromJson(
            "{\"events\":[" +
            "{\"id\":\"plain\",\"text\":\"x\",\"weight\":" + plainWeight + ",\"effects\":[\"water +2\"]}," +
            "{\"id\":\"gated\",\"text\":\"y\",\"weight\":" + gatedWeight + ",\"conditions\":[\"flag dog\"],\"effects\":[\"food +3\"]}]}");

        [Test]
        public void BalanceSheet_ParsesAndRejectsBadRows()
        {
            Assert.AreEqual(14, Balance.Get("haul"));
            Assert.Throws<KeyNotFoundException>(() => Balance.Get("nope"));
            Assert.Throws<FormatException>(() => Balance.Parse("a,1\na,2"));
            Assert.Throws<FormatException>(() => Balance.Parse("a,lots"));
            Assert.Throws<FormatException>(() => Balance.Parse("a"));
        }

        [Test]
        public void Effects_ClampAndRejectTypos()
        {
            var state = GameState.NewGame(null);
            Effects.Apply(state, "water -5");
            Effects.Apply(state, "hope +99");
            Effects.Apply(state, "noise -99");
            Assert.AreEqual(0, state.water);
            Assert.AreEqual(10, state.hope);
            Assert.AreEqual(0, state.noise);

            Assert.Throws<FormatException>(() => Effects.Apply(state, "watr +1"));
            Assert.Throws<FormatException>(() => Effects.Apply(state, "water lots"));
            Assert.Throws<FormatException>(() => Conditions.Check(state, "water ~ 3"));
        }

        [Test]
        public void Effects_ReadTheBalanceSheetAndSetTheClock()
        {
            var state = GameState.NewGame(null);
            Effects.Apply(state, new[] { "water +$haul", "food +$haul", "food -$ration_full", "time 19", "hour +2" });
            Assert.AreEqual(14, state.water);
            Assert.AreEqual(12, state.food);
            Assert.AreEqual(21, state.hour);

            Effects.Apply(state, "hour +9");
            Assert.AreEqual(23, state.hour, "The hour stays inside the day.");
            Assert.Throws<KeyNotFoundException>(() => Effects.Apply(state, "water +$nope"));
            Assert.IsTrue(Conditions.Check(state, "noise < $noise_overrun"));
        }

        [Test]
        public void Tags_AreReadFromTheEffects()
        {
            var tags = StoryText.Tags(new[] { "Door holds" }, new[] { "water +$haul", "noise -1", "flag x", "join juno", "time 9", "hope +0" });
            CollectionAssert.AreEqual(new[] { "Door holds", "+14 Water", "-1 Noise" }, tags);
            Assert.IsEmpty(StoryText.Tags(null, null));
        }

        [Test]
        public void Conditions_ReadFlagsPartyAndStats()
        {
            var state = GameState.NewGame(null);
            Effects.Apply(state, new[] { "flag radio_fixed", "join juno", "health juno -2", "batteries -4" });

            Assert.IsTrue(Conditions.All(state, new[] { "flag radio_fixed", "has juno", "!has victor", "!flag has_flare" }));
            Assert.IsTrue(Conditions.Check(state, "health juno <= 1"));
            Assert.IsFalse(Conditions.Check(state, "batteries >= 1"));
            Assert.IsTrue(Conditions.All(state, null));
        }

        [Test]
        public void Validator_ReportsBrokenData()
        {
            var chapter = Chapter.FromJson(
                "{\"id\":\"x\",\"start\":\"a\",\"nodes\":[" +
                "{\"id\":\"a\",\"type\":\"beat\",\"next\":\"missing\",\"effects\":[\"watr +1\",\"water +$nope\"]}," +
                "{\"id\":\"b\",\"type\":\"choice\",\"timer\":5,\"options\":[{\"id\":\"only\"}]}," +
                "{\"id\":\"c\",\"type\":\"event\",\"chance\":2}]}");

            var errors = string.Join("\n", StoryValidator.Validate(chapter));
            StringAssert.Contains("missing node 'missing'", errors);
            StringAssert.Contains("Bad effect", errors);
            StringAssert.Contains("no 'nope'", errors);
            StringAssert.Contains("at least 2", errors);
            StringAssert.Contains("defaultOption", errors);
            StringAssert.Contains("leads nowhere", errors);
            StringAssert.Contains("'b' can never be reached", errors);
            StringAssert.Contains("chance must be between 0 and 1", errors);
            StringAssert.Contains("'c': has no next node", errors);

            var table = string.Join("\n", StoryValidator.Validate(EventTable.FromJson(
                "{\"events\":[{\"id\":\"e\",\"weight\":0,\"effects\":[\"fod +1\"]}]}")));
            StringAssert.Contains("has no text", table);
            StringAssert.Contains("weight must be 1 or more", table);
            StringAssert.Contains("Bad effect", table);
            StringAssert.Contains("Fail state 'overrun'", table);
        }

        [Test]
        public void Rations_FollowTheStoryBible()
        {
            var state = GameState.NewGame(null);
            Effects.Apply(state, new[] { "water +20", "food +20", "join biscuit", "join victor", "time 23" });
            var elias = state.Find(GameState.Player);
            var victor = state.Find("victor");

            // Night 1: one half night costs nothing yet; skipping the dog costs hope.
            Rations.Serve(state, new Dictionary<string, Portion> { { GameState.Player, Portion.Half }, { "victor", Portion.Full } });
            Assert.AreEqual(3, elias.health);
            Assert.AreEqual(5, state.hope);
            Assert.AreEqual(1, state.trust);
            Assert.AreEqual(17, state.water);
            Assert.AreEqual(1, state.noise);
            Assert.AreEqual(2, state.day);
            Assert.AreEqual(7, state.hour, "The night ends in the morning.");

            // Night 2: the second half night in a row costs a health step. The dog eats 1 + 1.
            Rations.Serve(state, new Dictionary<string, Portion>
                { { GameState.Player, Portion.Half }, { GameState.Dog, Portion.Full }, { "victor", Portion.None } });
            Assert.AreEqual(2, elias.health);
            Assert.AreEqual(2, victor.health);
            Assert.AreEqual(0, state.trust);
            Assert.AreEqual(15, state.food);

            // Night 3: a full night restores a step.
            Rations.Serve(state, new Dictionary<string, Portion> { { GameState.Player, Portion.Full }, { "victor", Portion.None } });
            Assert.AreEqual(3, elias.health);

            // Night 4: a companion who reaches zero is gone, and it costs 3 hope.
            var hope = state.hope;
            Rations.Serve(state, new Dictionary<string, Portion> { { GameState.Player, Portion.Full } });
            Assert.IsNull(state.Find("victor"));
            Assert.AreEqual(hope - 3 - 1, state.hope);   // 3 for Victor, 1 for the unfed dog

            state.water = 1;
            Assert.IsFalse(Rations.CanServe(state, new Dictionary<string, Portion> { { GameState.Player, Portion.Full } }));
        }

        [Test]
        public void Forecast_PredictsWithoutChangingTheMember()
        {
            var member = new Member { id = "juno", health = 2, shortNights = 1 };

            Rations.Forecast(member, Portion.Half, out var health, out var shortNights);
            Assert.AreEqual(1, health);
            Assert.AreEqual(0, shortNights);

            Rations.Forecast(member, Portion.Full, out health, out _);
            Assert.AreEqual(3, health);
            Rations.Forecast(member, Portion.None, out health, out _);
            Assert.AreEqual(1, health);

            Assert.AreEqual(2, member.health);
            Assert.AreEqual(1, member.shortNights);
        }

        [Test]
        public void ARun_IsWonOrLostOnSuppliesAlone()
        {
            // Enough for six full nights: the player reaches rescue in good health.
            var fed = Run(SixNights(), null, 1, "water +12", "food +12");
            fed.Continue();
            while (fed.Current.type == NodeType.Rations) Play.ServeAll(fed, Portion.Full);
            Assert.AreEqual("rescue", fed.Current.id);
            Assert.IsFalse(fed.HasFailed);
            Assert.AreEqual(Member.MaxHealth, fed.State.Find(GameState.Player).health);
            Assert.AreEqual(0, fed.State.water);

            // A third less food still makes it, if the half nights are broken up by full ones.
            var stretched = Run(SixNights(), null, 1, "water +8", "food +8");
            stretched.Continue();
            foreach (var portion in new[] { Portion.Half, Portion.Half, Portion.Full, Portion.Half, Portion.Half, Portion.Full })
                Play.ServeAll(stretched, portion);
            Assert.AreEqual("rescue", stretched.Current.id);
            Assert.IsFalse(stretched.HasFailed);
            Assert.AreEqual(Member.MaxHealth, stretched.State.Find(GameState.Player).health);

            // Half rations every night do not: each pair costs a health step, and the sixth night is the last.
            var halved = Run(SixNights(), null, 1, "water +6", "food +6");
            halved.Continue();
            for (var night = 0; night < 6; night++) Play.ServeAll(halved, Portion.Half);
            Assert.AreEqual(FailStates.Wasted, halved.State.failure);

            // Nothing to eat: dead on the third morning, and the story stops there.
            var starved = Run(SixNights());
            starved.Continue();
            for (var night = 0; night < 3; night++) Play.ServeAll(starved, Portion.Full);
            Assert.IsTrue(starved.HasFailed);
            Assert.AreEqual(FailStates.Wasted, starved.State.failure);
            Assert.AreEqual("night4", starved.Current.id);
            Assert.Throws<InvalidOperationException>(() => Play.ServeAll(starved, Portion.None));
        }

        [Test]
        public void Noise_OverrunsTheShelter_AndTheCheckpointBringsTheChapterBack()
        {
            const string loud =
                "{\"id\":\"test\",\"start\":\"a\",\"nodes\":[" +
                "{\"id\":\"a\",\"type\":\"beat\",\"next\":\"b\"}," +
                "{\"id\":\"b\",\"type\":\"choice\",\"options\":[" +
                "{\"id\":\"quiet\",\"next\":\"c\"},{\"id\":\"generator\",\"effects\":[\"noise +8\"],\"next\":\"c\"}]}," +
                "{\"id\":\"c\",\"type\":\"ending\"}]}";

            var chapter = Chapter.FromJson(loud);
            var runner = new StoryRunner(id => chapter, new EventTable());
            string checkpoint = null;
            runner.ChapterStarted += () => checkpoint = SaveSystem.ToJson(runner.State);
            runner.StartNew(GameState.NewGame(null), "test");

            runner.Continue();
            runner.Choose("generator");
            Assert.AreEqual(FailStates.Overrun, runner.State.failure);
            Assert.Throws<InvalidOperationException>(() => runner.Continue());

            // The failure is part of the save, so quitting does not undo it.
            var reloaded = new StoryRunner(id => chapter, new EventTable());
            Assert.IsTrue(reloaded.Resume(SaveSystem.FromJson(SaveSystem.ToJson(runner.State))));
            Assert.IsTrue(reloaded.HasFailed);

            // Retry: the chapter as it was when it began.
            Assert.IsTrue(runner.Resume(SaveSystem.FromJson(checkpoint)));
            Assert.IsFalse(runner.HasFailed);
            Assert.AreEqual("a", runner.Current.id);
            Assert.AreEqual(2, runner.State.noise);
            runner.Continue();
            runner.Choose("quiet");
            Assert.AreEqual("c", runner.Current.id);
        }

        [Test]
        public void Events_HappenOncePerRun_AndOnlyWhenTheirConditionsHold()
        {
            // Without the flag only the plain event can happen; the other two evenings pass straight through.
            var runner = Run(ThreeEvenings, TwoEvents());
            Assert.AreEqual("e1", runner.Current.id);
            Assert.AreEqual("plain", runner.CurrentEvent.id);
            Assert.AreEqual(2, runner.State.water, "The event's effects are applied.");
            runner.Continue();
            Assert.AreEqual("end", runner.Current.id);
            Assert.IsNull(runner.CurrentEvent);
            CollectionAssert.AreEqual(new[] { "plain" }, runner.State.seenEvents);

            // With the flag both happen, once each, and the third evening is quiet.
            runner = Run(ThreeEvenings, TwoEvents(), 1, "flag dog");
            runner.Continue();
            Assert.AreEqual("e2", runner.Current.id);
            runner.Continue();
            Assert.AreEqual("end", runner.Current.id);
            CollectionAssert.AreEquivalent(new[] { "plain", "gated" }, runner.State.seenEvents);
            Assert.AreEqual(2, runner.State.water);
            Assert.AreEqual(3, runner.State.food);
        }

        [Test]
        public void Events_FollowWeightsChanceAndTheSeed()
        {
            var heavy = 0;
            for (var seed = 0; seed < 400; seed++)
                if (Run(ThreeEvenings, TwoEvents(9, 1), seed, "flag dog").CurrentEvent.id == "plain") heavy++;
            Assert.That(heavy, Is.InRange(320, 395), "A weight of 9 against 1 should win about nine times in ten.");

            const string maybe =
                "{\"id\":\"test\",\"start\":\"e1\",\"nodes\":[" +
                "{\"id\":\"e1\",\"type\":\"event\",\"chance\":0.5,\"next\":\"end\"},{\"id\":\"end\",\"type\":\"ending\"}]}";
            var happened = 0;
            for (var seed = 0; seed < 400; seed++)
                if (Run(maybe, TwoEvents(), seed).CurrentEvent != null) happened++;
            Assert.That(happened, Is.InRange(150, 250), "A chance of 0.5 should hit about half the time.");

            // The same seed plays out the same way, and a save made on an event shows it again.
            var first = Run(ThreeEvenings, TwoEvents(), 42, "flag dog");
            var second = Run(ThreeEvenings, TwoEvents(), 42, "flag dog");
            Assert.AreEqual(first.CurrentEvent.id, second.CurrentEvent.id);

            var chapter = Chapter.FromJson(ThreeEvenings);
            var resumed = new StoryRunner(id => chapter, TwoEvents());
            Assert.IsTrue(resumed.Resume(SaveSystem.FromJson(SaveSystem.ToJson(first.State))));
            Assert.AreEqual(first.CurrentEvent.id, resumed.CurrentEvent.id);
            Assert.AreEqual(first.State.water + first.State.food, resumed.State.water + resumed.State.food, "No effect is applied twice.");
        }

        [Test]
        public void Save_RejectsGarbageAndOtherVersions()
        {
            Assert.IsNull(SaveSystem.FromJson("not json"));
            Assert.IsNull(SaveSystem.FromJson("{\"version\":999}"));
            Assert.IsFalse(new StoryRunner().Resume(null));
        }

        [Test]
        public void Text_HighlightsKeywordsAndInsertsTheName()
        {
            var state = GameState.NewGame("  <b>Sam</b>  ");
            Assert.AreEqual("bSam/b", state.playerName);
            Assert.AreEqual("Elias", GameState.NewGame("   ").playerName);

            state.playerName = "Sam";
            Assert.AreEqual("Hi Sam, the dark is near.", StoryText.Plain("Hi {name}, the **dark** is !!near!!.", state));
            Assert.AreEqual(
                "<color=" + StoryText.HighlightColor + ">dark</color> <color=" + StoryText.DangerColor + ">near</color>",
                StoryText.Rich("**dark** !!near!!", state));
        }
    }
}
