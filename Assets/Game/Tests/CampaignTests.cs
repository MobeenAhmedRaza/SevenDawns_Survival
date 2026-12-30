using System.Collections.Generic;
using NUnit.Framework;

namespace SevenDawns.Tests
{
    /// <summary>Checks the whole shipped story: every chapter file, the chain between them, and automatic playthroughs.</summary>
    public class CampaignTests
    {
        static readonly string[] Chapters = { "chapter1", "chapter2", "chapter3", "chapter4", "chapter5" };

        [SetUp]
        public void ReadTheRealSheet() => Balance.Current = null;

        [TestCaseSource(nameof(Chapters))]
        public void EveryChapter_HasNoDataErrors(string id)
        {
            var chapter = Chapter.Load(id);
            Assert.IsNotNull(chapter, id + " did not load.");
            Assert.AreEqual(id, chapter.id);
            var errors = StoryValidator.Validate(chapter);
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void TheChapters_RunInOrder_AndTheLastHasTheEnding()
        {
            for (var i = 0; i < Chapters.Length; i++)
            {
                var chapter = Chapter.Load(Chapters[i]);
                Assert.AreEqual(i + 1, chapter.number);
                var last = i == Chapters.Length - 1;
                Assert.AreEqual(last ? "" : Chapters[i + 1], chapter.nextChapter ?? "");
                Assert.AreEqual(last, chapter.nodes.Exists(n => n.type == NodeType.Ending), "Only the last chapter ends the story.");
                Assert.AreEqual(!last, chapter.nodes.Exists(n => n.type == NodeType.ChapterEnd));
            }
        }

        [Test]
        public void EveryFlagThatIsRead_IsSetSomewhere()
        {
            var set = new HashSet<string>();
            var read = new HashSet<string>();
            void Effects(IEnumerable<string> effects)
            {
                foreach (var effect in effects)
                {
                    var p = effect.Split(' ');
                    if (p[0] == "flag") set.Add(p[1]);
                }
            }
            void Conditions(IEnumerable<string> conditions)
            {
                foreach (var condition in conditions)
                {
                    var p = condition.Split(' ');
                    if (p[0] == "flag" || p[0] == "!flag") read.Add(p[1]);
                }
            }

            foreach (var id in Chapters)
            {
                var chapter = Chapter.Load(id);
                foreach (var line in chapter.recap) Conditions(line.conditions);
                foreach (var node in chapter.nodes)
                {
                    Effects(node.effects);
                    foreach (var branch in node.branches) Conditions(branch.conditions);
                    foreach (var option in node.options)
                    {
                        Effects(option.effects);
                        Conditions(option.conditions);
                    }
                }
            }
            foreach (var e in EventTable.Load().events) Conditions(e.conditions);
            foreach (var rule in EndingTable.Load().rules) Conditions(rule.conditions);
            foreach (var member in new[] { "juno", "nadia", "victor", "biscuit" }) set.Add("lost_" + member);

            read.ExceptWith(set);
            Assert.IsEmpty(read, "Read but never set: " + string.Join(", ", read));
        }

        [Test]
        public void AThousandCarelessRuns_NeverGetStuck()
        {
            var report = PlaythroughBot.Run(1000, 1, careful: false);
            TestContext.WriteLine(report.ToString());
            Assert.IsEmpty(report.errors, report.ToString());
            Assert.Greater(report.completed, 0);
        }

        [Test]
        public void EveryEnding_IsReachedByPlay()
        {
            // The best ending needs everything to go right, so it takes good play to see it.
            var careless = PlaythroughBot.Run(600, 1, careful: false);
            var skilled = PlaythroughBot.Run(600, 20000, careful: true, skill: 0.9f);
            foreach (var ending in EndingTable.Load().endings)
                Assert.IsTrue(careless.endings.ContainsKey(ending.id) || skilled.endings.ContainsKey(ending.id),
                    "Never reached: " + ending.id + "\n" + careless + "\n" + skilled);
        }

        [Test]
        public void ACarefulFirstTimePlayer_IsRescuedAboutHalfTheTime()
        {
            var report = PlaythroughBot.Run(1000, 5000, careful: true);
            TestContext.WriteLine(report.ToString());
            Assert.IsEmpty(report.errors, report.ToString());
            Assert.That(report.RescueRate, Is.InRange(0.45f, 0.65f), report.ToString());
        }

        [Test]
        public void ASkilledPlayer_DoesBetterThanACarelessOne()
        {
            var careless = PlaythroughBot.Run(400, 9000, careful: false);
            var skilled = PlaythroughBot.Run(400, 9000, careful: true, skill: 0.95f);
            Assert.Greater(skilled.RescueRate, careless.RescueRate + 0.1f, careless + "\n" + skilled);
        }
    }
}
