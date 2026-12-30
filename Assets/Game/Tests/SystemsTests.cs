using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SevenDawns.Tests
{
    /// <summary>Checks the systems of the later phases: endings, rolls, companion loss, chat replies, the profile.</summary>
    public class SystemsTests
    {
        [SetUp]
        public void UseTheFixedSheet() => Balance.Current = Balance.Parse(RulesTests.Sheet);

        [TearDown]
        public void ForgetTheFixedSheet() => Balance.Current = null;

        static GameState State(params string[] effects)
        {
            var state = GameState.NewGame(null, 1);
            Effects.Apply(state, effects);
            return state;
        }

        // ---------- endings ----------

        [Test]
        public void TheEndingsTable_HasNoDataErrors()
        {
            Balance.Current = null;
            var table = EndingTable.Load();
            Assert.AreEqual(7, table.endings.Count);
            Assert.IsEmpty(StoryValidator.Validate(table), string.Join("\n", StoryValidator.Validate(table)));
        }

        [Test]
        public void Endings_ArePickedInTheOrderOfTheRules()
        {
            var table = EndingTable.Load();
            string Pick(params string[] effects) => table.Pick(State(effects)).id;

            Assert.AreEqual("missed_dawn", Pick(), "No signal.");
            Assert.AreEqual("missed_dawn", Pick("flag signalled", "hope -10"), "No hope.");
            Assert.AreEqual("the_scratch", Pick("flag signalled", "flag scratched", "join juno"));
            Assert.AreEqual("empty_seats", Pick("flag signalled"));
            Assert.AreEqual("empty_seats", Pick("flag signalled", "join biscuit"), "The dog is not a person.");
            Assert.AreEqual("home_to_maya", Pick("flag signalled", "join juno"));
            Assert.AreEqual("last_seat", Pick("flag signalled", "join juno", "join nadia", "join victor", "flag stayed_behind"));
            Assert.AreEqual("price_of_a_seat", Pick("flag signalled", "join juno", "join nadia", "flag left_someone"));

            var everyone = new[] { "flag signalled", "join juno", "join nadia", "join victor", "flag radio_fixed" };
            Assert.AreEqual("nobody_left_behind", Pick(everyone));
            Assert.AreEqual("home_to_maya", Pick(new List<string>(everyone) { "hope -1" }.ToArray()), "Hope below 6.");
            Assert.AreEqual("home_to_maya", Pick(new List<string>(everyone) { "health nadia -2" }.ToArray()), "Nadia is Critical.");
            Assert.AreEqual("home_to_maya", Pick("flag signalled", "join juno", "join nadia", "join victor"), "Radio never fixed.");
        }

        [Test]
        public void Validator_CatchesBadEndingData()
        {
            var noCatchAll = EndingTable.FromJson(
                "{\"endings\":[{\"id\":\"a\",\"title\":\"A\",\"text\":\"x\"}],\"rules\":[{\"ending\":\"a\",\"conditions\":[\"flag x\"]}]}");
            Assert.IsNotEmpty(StoryValidator.Validate(noCatchAll));

            var unknown = EndingTable.FromJson(
                "{\"endings\":[{\"id\":\"a\",\"title\":\"A\",\"text\":\"x\"}],\"rules\":[{\"ending\":\"b\"}]}");
            Assert.IsNotEmpty(StoryValidator.Validate(unknown));

            var orphan = EndingTable.FromJson(
                "{\"endings\":[{\"id\":\"a\",\"title\":\"A\",\"text\":\"x\"},{\"id\":\"b\",\"title\":\"B\",\"text\":\"y\"}],\"rules\":[{\"ending\":\"a\"}]}");
            Assert.IsNotEmpty(StoryValidator.Validate(orphan));
        }

        [Test]
        public void AnEndingNode_RecordsWhichEndingWasReached()
        {
            var chapter = Chapter.FromJson(
                "{\"id\":\"test\",\"start\":\"a\",\"nodes\":[" +
                "{\"id\":\"a\",\"type\":\"beat\",\"effects\":[\"flag signalled\",\"join juno\"],\"next\":\"end\"}," +
                "{\"id\":\"end\",\"type\":\"ending\"}]}");
            var runner = new StoryRunner(id => chapter, new EventTable(), EndingTable.Load());
            runner.StartNew(GameState.NewGame(null, 1), "test");
            Assert.IsNull(runner.CurrentEnding);
            runner.Continue();
            Assert.AreEqual("home_to_maya", runner.State.endingId);
            Assert.AreEqual("Home to Maya", runner.CurrentEnding.title);

            var loaded = SaveSystem.FromJson(SaveSystem.ToJson(runner.State));
            Assert.AreEqual("home_to_maya", loaded.endingId, "The ending is in the save.");
        }

        // ---------- effects and conditions ----------

        [Test]
        public void ACompanionAtZeroHealth_IsLost()
        {
            var state = State("join juno", "join nadia", "join biscuit");
            Effects.Apply(state, "health juno -3");
            Assert.IsNull(state.Find("juno"));
            Assert.IsTrue(state.HasFlag("lost_juno"));
            Assert.AreEqual(6 - 3, state.hope);
            Assert.AreEqual(2, state.Get("people"), "Elias and Nadia; the dog is not counted.");

            Effects.Apply(state, "health elias -3");
            Assert.IsNotNull(state.Find(GameState.Player), "The player at 0 is a fail state, not a leaving.");
            Assert.AreEqual(FailStates.Wasted, FailStates.Check(state));
        }

        [Test]
        public void HealthAll_ChangesEveryoneButTheDog()
        {
            var state = State("join juno", "join biscuit", "health all -2");
            Assert.AreEqual(1, state.Find("juno").health);
            Assert.AreEqual(1, state.Find(GameState.Player).health);
            Assert.AreEqual(Member.MaxHealth, state.Find(GameState.Dog).health);
            Effects.Apply(state, "health all +1");
            Assert.AreEqual(2, state.Find("juno").health);
        }

        [Test]
        public void Roll_IsRepeatableFromTheSave_AndSpreadOut()
        {
            var a = GameState.NewGame(null, 77);
            var b = GameState.NewGame(null, 77);
            var low = 0;
            for (var i = 0; i < 400; i++)
            {
                Effects.Apply(a, "roll");
                Effects.Apply(b, "roll");
                Assert.AreEqual(a.roll, b.roll);
                Assert.That(a.roll, Is.InRange(0, 99));
                if (Conditions.Check(a, "roll < 50")) low++;
            }
            Assert.That(low, Is.InRange(150, 250), "About half the rolls are under 50.");
            Assert.Throws<FormatException>(() => Effects.Apply(a, "roll +1"), "A roll cannot be set by hand.");
        }

        [Test]
        public void MusicAndAmbience_AreKeptInTheState()
        {
            var state = State("music MUS_DREAD", "ambience AMB_STREET");
            Assert.AreEqual("MUS_DREAD", state.music);
            var loaded = SaveSystem.FromJson(SaveSystem.ToJson(state));
            Assert.AreEqual("AMB_STREET", loaded.ambience);
            Effects.Apply(state, "music none");
            Assert.IsNull(state.music);
        }

        // ---------- chat replies ----------

        [Test]
        public void AChatWithOptions_WaitsForAReply()
        {
            var chapter = Chapter.FromJson(
                "{\"id\":\"test\",\"start\":\"talk\",\"nodes\":[" +
                "{\"id\":\"talk\",\"type\":\"chat\",\"lines\":[{\"speaker\":\"Nadia\",\"text\":\"Please.\"}],\"options\":[" +
                "{\"id\":\"open\",\"title\":\"Open the door\",\"effects\":[\"join nadia\"],\"next\":\"end\"}," +
                "{\"id\":\"no\",\"title\":\"Say nothing\",\"effects\":[\"hope -2\"],\"next\":\"end\"}]}," +
                "{\"id\":\"plain\",\"type\":\"chat\",\"lines\":[{\"speaker\":\"You\",\"text\":\"Hello?\",\"failed\":true}],\"next\":\"end\"}," +
                "{\"id\":\"end\",\"type\":\"ending\",\"ending\":\"fixed\"}]}");
            var errors = StoryValidator.Validate(chapter);
            errors.RemoveAll(e => e.Contains("plain"));   // only reached by the jump below
            Assert.IsEmpty(errors);

            var runner = new StoryRunner(id => chapter, new EventTable(), new EndingTable());
            runner.StartNew(GameState.NewGame(null, 1), "test");
            Assert.Throws<InvalidOperationException>(() => runner.Continue(), "A reply is needed.");
            runner.Choose("open");
            Assert.IsNotNull(runner.State.Find("nadia"));
            Assert.AreEqual("fixed", runner.State.endingId, "A node can name its ending outright.");

            runner.JumpTo("plain");
            Assert.IsTrue(runner.Current.lines[0].failed);
            runner.Continue();
            Assert.AreEqual("end", runner.Current.id);
        }

        [Test]
        public void Validator_CatchesUnknownScreenEffects()
        {
            var chapter = Chapter.FromJson(
                "{\"id\":\"test\",\"start\":\"a\",\"recap\":[{\"conditions\":[\"flagg x\"],\"text\":\"t\"}],\"nodes\":[" +
                "{\"id\":\"a\",\"type\":\"beat\",\"fx\":[\"shake\",\"wobble\"],\"next\":\"end\"},{\"id\":\"end\",\"type\":\"ending\"}]}");
            var errors = StoryValidator.Validate(chapter);
            Assert.AreEqual(2, errors.Count, string.Join("\n", errors));
        }

        // ---------- profile ----------

        [Test]
        public void TheProfile_RemembersEndingsAndSettings()
        {
            var profile = new Profile { music = false, textSize = 2 };
            Assert.IsTrue(profile.AddEnding("home_to_maya"));
            Assert.IsFalse(profile.AddEnding("home_to_maya"), "Counted once.");
            Assert.IsFalse(profile.AddEnding(null));

            var loaded = ProfileStore.FromJson(ProfileStore.ToJson(profile));
            Assert.IsFalse(loaded.music);
            Assert.IsTrue(loaded.sound);
            Assert.AreEqual(2, loaded.textSize);
            Assert.IsTrue(loaded.HasEnding("home_to_maya"));

            Assert.IsTrue(ProfileStore.FromJson("not json").sound, "A broken file gives a fresh profile.");
            Assert.IsTrue(ProfileStore.FromJson("{\"version\":99,\"sound\":false}").sound, "So does one from another version.");
        }
    }
}
