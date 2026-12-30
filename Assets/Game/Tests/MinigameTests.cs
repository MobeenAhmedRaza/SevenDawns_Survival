using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SevenDawns.Tests
{
    /// <summary>Checks the minigame rules and how a result feeds back into the story.</summary>
    public class MinigameTests
    {
        [SetUp]
        public void UseTheFixedSheet() => Balance.Current = Balance.Parse(RulesTests.Sheet + "ring_hits,5\n");

        [TearDown]
        public void ForgetTheFixedSheet() => Balance.Current = null;

        const string Grab =
            "{\"id\":\"test\",\"start\":\"grab\",\"nodes\":[" +
            "{\"id\":\"grab\",\"type\":\"minigame\",\"minigame\":\"match3\",\"settings\":[\"time 30\",\"hits $ring_hits\"],\"options\":[" +
            "{\"id\":\"great\",\"minScore\":100,\"effects\":[\"water +$haul\"],\"next\":\"end\"}," +
            "{\"id\":\"good\",\"minScore\":60,\"effects\":[\"water +5\"],\"next\":\"end\"}," +
            "{\"id\":\"poor\",\"minScore\":0,\"effects\":[\"noise +1\"],\"next\":\"end\"}]}," +
            "{\"id\":\"end\",\"type\":\"ending\"}]}";

        static StoryRunner Run(string json)
        {
            var chapter = Chapter.FromJson(json);
            Assert.IsEmpty(StoryValidator.Validate(chapter), "The test chapter itself is broken.");
            var runner = new StoryRunner(id => chapter, new EventTable());
            runner.StartNew(GameState.NewGame(null, 1), "test");
            return runner;
        }

        [Test]
        public void Score_PicksTheBestOutcomeItReaches()
        {
            var node = Chapter.FromJson(Grab).Find("grab");
            Assert.AreEqual("great", Minigames.Outcome(node, 100).id);
            Assert.AreEqual("good", Minigames.Outcome(node, 99).id);
            Assert.AreEqual("good", Minigames.Outcome(node, 60).id);
            Assert.AreEqual("poor", Minigames.Outcome(node, 59).id);
            Assert.AreEqual("poor", Minigames.Outcome(node, 0).id);
        }

        [Test]
        public void Settings_ComeFromTheNodeTheSheetOrTheFallback()
        {
            var node = Chapter.FromJson(Grab).Find("grab");
            Assert.AreEqual(30, Minigames.Setting(node, "time", 99));
            Assert.AreEqual(5, Minigames.Setting(node, "hits", 99), "A $key reads the balance sheet.");
            Assert.AreEqual(99, Minigames.Setting(node, "cols", 99));
        }

        [Test]
        public void Finish_AppliesTheOutcomeAndWhatWasEarnedInPlay()
        {
            var runner = Run(Grab);
            var result = new MinigameResult(true, 100);
            result.rewards.Add("food +3");
            runner.Finish(result);
            Assert.AreEqual(14, runner.State.water, "Outcome effect, with the number from the sheet.");
            Assert.AreEqual(3, runner.State.food, "Reward earned in play.");
            Assert.AreEqual("end", runner.Current.id);

            runner = Run(Grab);
            runner.Finish(new MinigameResult(false, 10));
            Assert.AreEqual(0, runner.State.water);
            Assert.AreEqual(3, runner.State.noise);

            Assert.Throws<InvalidOperationException>(() => runner.Finish(new MinigameResult(true, 100)), "Not on a minigame.");
        }

        [Test]
        public void Validator_CatchesBadMinigameData()
        {
            var wrongOrder = Chapter.FromJson(Grab.Replace("\"minScore\":60", "\"minScore\":100"));
            Assert.IsNotEmpty(StoryValidator.Validate(wrongOrder));

            var noCatchAll = Chapter.FromJson(Grab.Replace("\"minScore\":0", "\"minScore\":10"));
            Assert.IsNotEmpty(StoryValidator.Validate(noCatchAll));

            var badSetting = Chapter.FromJson(Grab.Replace("time 30", "time soon"));
            Assert.IsNotEmpty(StoryValidator.Validate(badSetting));

            var missingKey = Chapter.FromJson(Grab.Replace("$ring_hits", "$no_such_key"));
            Assert.IsNotEmpty(StoryValidator.Validate(missingKey));
        }

        [Test]
        public void Chapter1_UsesOnlyMinigamesThatAreBuilt()
        {
            Balance.Current = null;   // the real sheet
            var built = new List<string> { "match3", "timing_ring", "drag_drop" };
            var chapter = Chapter.Load("chapter1");
            var used = new HashSet<string>();
            foreach (var node in chapter.nodes)
            {
                if (node.type != NodeType.Minigame) continue;
                CollectionAssert.Contains(built, node.minigame, node.id);
                used.Add(node.minigame);
            }
            Assert.AreEqual(3, used.Count, "Chapter 1 should show all three minigames.");
        }

        // ---------- match-3 ----------

        static bool FirstMove(Match3Board board, Random random)
        {
            var moves = new List<(int, int, int, int)>();
            for (var y = 0; y < board.Rows; y++)
                for (var x = 0; x < board.Cols; x++)
                {
                    moves.Add((x, y, x + 1, y));
                    moves.Add((x, y, x, y + 1));
                }
            for (var i = moves.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (moves[i], moves[j]) = (moves[j], moves[i]);
            }
            foreach (var (ax, ay, bx, by) in moves)
                if (board.TrySwap(ax, ay, bx, by)) return true;
            return false;
        }

        static int Count(Match3Board board, int type)
        {
            var count = 0;
            for (var y = 0; y < board.Rows; y++)
                for (var x = 0; x < board.Cols; x++)
                    if (board[x, y] == type) count++;
            return count;
        }

        [Test]
        public void Match3_DealsABoardWithNoLinesAndAMoveToPlay()
        {
            for (var seed = 0; seed < 200; seed++)
            {
                var board = new Match3Board(6, 6, 5, seed);
                Assert.IsEmpty(board.FindMatches(), "seed " + seed);
                Assert.IsTrue(board.HasMoves(), "seed " + seed);
                Assert.AreEqual(0, Count(board, Match3Board.Empty));
            }
        }

        [Test]
        public void Match3_RefusesSwapsThatMakeNoLine()
        {
            var board = new Match3Board(6, 6, 5, 7);
            Assert.IsFalse(board.TrySwap(0, 0, 2, 0), "Not neighbours.");
            Assert.IsFalse(board.TrySwap(0, 0, -1, 0), "Off the board.");

            // Find a neighbour swap that makes nothing and check the board is left as it was.
            var refused = false;
            for (var y = 0; y < 6 && !refused; y++)
                for (var x = 0; x < 5 && !refused; x++)
                {
                    int a = board[x, y], b = board[x + 1, y];
                    if (board.TrySwap(x, y, x + 1, y)) { board.Resolve(); continue; }
                    Assert.AreEqual(a, board[x, y]);
                    Assert.AreEqual(b, board[x + 1, y]);
                    refused = true;
                }
            Assert.IsTrue(refused);
        }

        [Test]
        public void Match3_ClearsCountsAndRefills()
        {
            var random = new Random(3);
            var board = new Match3Board(6, 6, 5, 11);
            Assert.IsTrue(FirstMove(board, random));

            var cleared = board.ClearMatches();
            Assert.GreaterOrEqual(cleared, 3);
            Assert.AreEqual(cleared, Count(board, Match3Board.Empty));
            var collected = 0;
            foreach (var count in board.Collected) collected += count;
            Assert.AreEqual(cleared, collected);

            board.Collapse();
            Assert.AreEqual(0, Count(board, Match3Board.Empty), "Refilled from the top.");
            board.Resolve();
            Assert.IsEmpty(board.FindMatches());
            Assert.IsTrue(board.HasMoves());
        }

        [Test]
        public void Match3_NeverGetsStuckAndIsTheSameForTheSameSeed()
        {
            var a = new Match3Board(6, 6, 5, 42);
            var b = new Match3Board(6, 6, 5, 42);
            Random ra = new Random(1), rb = new Random(1);
            for (var move = 0; move < 300; move++)
            {
                Assert.IsTrue(FirstMove(a, ra), "No move at " + move);
                a.Resolve();
                Assert.IsTrue(FirstMove(b, rb));
                b.Resolve();
            }
            for (var y = 0; y < 6; y++)
                for (var x = 0; x < 6; x++)
                    Assert.AreEqual(a[x, y], b[x, y]);
            CollectionAssert.AreEqual(a.Collected, b.Collected);
        }

        [Test]
        public void Match3_Chapter1QuotaIsReachableByCarelessPlay()
        {
            // A player who takes any move at all, never aiming for water or food, still fills
            // both quotas in a number of moves that fits the timer (about a move every 1.5 seconds).
            Balance.Current = null;
            var quota = Balance.Get("match3_quota");
            var budget = Balance.Get("match3_time") * 2 / 3;
            var inBudget = 0;
            const int runs = 300;
            for (var seed = 0; seed < runs; seed++)
            {
                var board = new Match3Board(6, 6, 5, seed);
                var random = new Random(seed);
                var moves = 0;
                while (moves < 200 && (board.Collected[0] < quota || board.Collected[1] < quota))
                {
                    FirstMove(board, random);
                    board.Resolve();
                    moves++;
                }
                if (moves <= budget) inBudget++;
            }
            Assert.Greater(inBudget, runs * 6 / 10, inBudget + " of " + runs + " careless runs filled the quota in " + budget + " moves.");
        }

        // ---------- timing ring ----------

        static void MoveTo(TimingRing ring, float offsetFromTarget)
        {
            var goal = (ring.Target + offsetFromTarget + 360f) % 360f;
            var gap = (goal - ring.Angle + 360f) % 360f;
            ring.Advance(gap / ring.Speed);
        }

        [Test]
        public void Ring_HitsInsideTheArcAndMissesOutside()
        {
            var ring = new TimingRing(3, 2, 180f, 30f, 40f, 5);
            MoveTo(ring, 0f);
            Assert.Less(ring.Offset, 0.5f);
            var target = ring.Target;
            Assert.IsTrue(ring.Tap());
            Assert.AreEqual(1, ring.Hits);
            Assert.AreEqual(210f, ring.Speed, 0.01f, "Each hit speeds it up.");
            Assert.AreNotEqual(target, ring.Target, "Each hit moves the target.");
            Assert.Greater(ring.Offset, 20f, "The new target is never under the needle.");

            MoveTo(ring, 19f);
            Assert.IsTrue(ring.Tap(), "Just inside the edge.");
            MoveTo(ring, 25f);
            Assert.IsFalse(ring.Tap(), "Just outside the edge.");
            Assert.AreEqual(1, ring.Misses);
            Assert.AreEqual(2, ring.Hits);
        }

        [Test]
        public void Ring_IsWonOnTheLastHitAndLostOnOneSlipTooMany()
        {
            var ring = new TimingRing(2, 1, 180f, 0f, 40f, 9);
            MoveTo(ring, 0f); ring.Tap();
            Assert.IsFalse(ring.Won);
            MoveTo(ring, 0f); ring.Tap();
            Assert.IsTrue(ring.Won);
            Assert.IsFalse(ring.Tap(), "Nothing counts after the end.");
            Assert.AreEqual(2, ring.Hits);

            ring = new TimingRing(2, 1, 180f, 0f, 40f, 9);
            MoveTo(ring, 90f); ring.Tap();
            Assert.IsFalse(ring.Lost, "One slip is allowed.");
            ring.Tap();
            Assert.IsTrue(ring.Lost);
            var angle = ring.Angle;
            ring.Advance(1f);
            Assert.AreEqual(angle, ring.Angle, "The needle stops at the end.");
        }
    }
}
