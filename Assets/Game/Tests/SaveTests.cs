using System.IO;
using NUnit.Framework;

namespace SevenDawns.Tests
{
    /// <summary>Checks that a save or profile survives being cut off or damaged.</summary>
    public class SaveTests
    {
        string folder;

        [SetUp]
        public void UseAFolderOfOurOwn()
        {
            Balance.Current = Balance.Parse(RulesTests.Sheet);
            folder = Path.Combine(Path.GetTempPath(), "SevenDawnsTests_" + Path.GetRandomFileName());
            Directory.CreateDirectory(folder);
            SaveSystem.Folder = ProfileStore.Folder = folder;
            ProfileStore.Use(null);
        }

        [TearDown]
        public void PutThingsBack()
        {
            SaveSystem.Folder = ProfileStore.Folder = null;
            ProfileStore.Use(null);
            Balance.Current = null;
            Directory.Delete(folder, true);
        }

        string File_(string name) => Path.Combine(folder, name);

        static GameState StateWithWater(int water)
        {
            var state = GameState.NewGame("Ana", 1);
            state.chapterId = "chapter1";
            state.nodeId = "c1_card";
            state.water = water;
            return state;
        }

        [Test]
        public void ASave_IsReadBack()
        {
            Assert.IsNull(SaveSystem.Load(), "Nothing saved yet.");
            SaveSystem.Save(StateWithWater(7));
            Assert.AreEqual(7, SaveSystem.Load().water);
            Assert.AreEqual("Ana", SaveSystem.Load().playerName);
            Assert.IsFalse(File.Exists(File_("save.json.tmp")), "No temporary file is left behind.");
        }

        [Test]
        public void ADamagedSave_FallsBackToTheOneBefore()
        {
            SaveSystem.Save(StateWithWater(7));
            SaveSystem.Save(StateWithWater(9));
            Assert.AreEqual(9, SaveSystem.Load().water);

            File.WriteAllText(File_("save.json"), "{\"version\":2,\"water\":");   // cut off mid-write
            Assert.AreEqual(7, SaveSystem.Load().water, "The backup is used.");

            File.WriteAllText(File_("save.json"), "");
            Assert.AreEqual(7, SaveSystem.Load().water, "An empty file too.");

            File.Delete(File_("save.json"));
            Assert.AreEqual(7, SaveSystem.Load().water, "And a missing one: a kill between the two steps of a swap.");
        }

        [Test]
        public void AKillMidWrite_LeavesTheOldSaveReadable()
        {
            SaveSystem.Save(StateWithWater(7));
            File.WriteAllText(File_("save.json.tmp"), "{\"version\":2,\"wat");   // the new save never finished
            Assert.AreEqual(7, SaveSystem.Load().water);
            SaveSystem.Save(StateWithWater(8));
            Assert.AreEqual(8, SaveSystem.Load().water, "The next save writes over the leftover.");
        }

        [Test]
        public void WithEverythingDamaged_ThereIsNoSave_RatherThanACrash()
        {
            File.WriteAllText(File_("save.json"), "not json");
            File.WriteAllText(File_("save.json.bak"), "{\"version\":1}");   // from an older version of the game
            Assert.IsNull(SaveSystem.Load());
        }

        [Test]
        public void Delete_RemovesTheSave_TheCheckpoint_AndTheirBackups()
        {
            SaveSystem.Save(StateWithWater(1));
            SaveSystem.Save(StateWithWater(2));
            SaveSystem.SaveCheckpoint(StateWithWater(3));
            SaveSystem.Delete();
            Assert.IsNull(SaveSystem.Load());
            Assert.IsNull(SaveSystem.LoadCheckpoint());
            Assert.IsEmpty(Directory.GetFiles(folder));
        }

        [Test]
        public void TheProfile_KeepsTokensAndPurchases_ThroughADamagedFile()
        {
            ProfileStore.Current.tokens = 120;
            ProfileStore.Current.removeAds = true;
            ProfileStore.Save();
            ProfileStore.Current.tokens = 140;
            ProfileStore.Save();

            File.WriteAllText(File_("profile.json"), "{\"version\":1,\"tok");
            ProfileStore.Use(null);
            Assert.AreEqual(120, ProfileStore.Current.tokens, "The backup is one save old, not empty.");
            Assert.IsTrue(ProfileStore.Current.removeAds);

            File.WriteAllText(File_("profile.json"), "x");
            File.WriteAllText(File_("profile.json.bak"), "y");
            ProfileStore.Use(null);
            Assert.AreEqual(0, ProfileStore.Current.tokens, "With nothing readable, a fresh profile.");
            Assert.IsTrue(ProfileStore.Current.sound);
        }

        [Test]
        public void ARunKilledInAMinigame_ComesBackAtThatMinigame()
        {
            Balance.Current = null;
            var runner = new StoryRunner();
            runner.StartNew(GameState.NewGame(null, 1), "chapter1");
            runner.NodeEntered += () => SaveSystem.Save(runner.State);
            while (runner.Current.type != NodeType.Minigame) Play.Step(runner, new System.Random(1));
            var node = runner.Current.id;
            var hope = runner.State.hope;

            var resumed = new StoryRunner();
            Assert.IsTrue(resumed.Resume(SaveSystem.Load()));
            Assert.AreEqual(node, resumed.Current.id);
            Assert.AreEqual(hope, resumed.State.hope, "Entering the node again does not apply its effects again.");
            resumed.Finish(new MinigameResult(true, 1));
            Assert.AreNotEqual(node, resumed.Current.id);
        }
    }
}
