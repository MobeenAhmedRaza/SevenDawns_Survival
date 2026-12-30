using System;
using System.Collections.Generic;
using System.Text;

namespace SevenDawns
{
    /// <summary>What a batch of automatic runs found.</summary>
    public class BotReport
    {
        public int runs;
        public int completed;                                                    // reached an ending
        public int rescued;                                                      // reached an ending where someone flies out
        public readonly Dictionary<string, int> endings = new Dictionary<string, int>();
        public readonly Dictionary<string, int> failures = new Dictionary<string, int>();   // "overrun in chapter3"
        public readonly List<string> errors = new List<string>();                // dead ends and crashes

        public float RescueRate => runs == 0 ? 0f : (float)rescued / runs;

        public override string ToString()
        {
            var text = new StringBuilder();
            text.Append(runs).Append(" runs: ").Append(completed).Append(" endings, ").Append(rescued).Append(" rescued (")
                .Append((RescueRate * 100f).ToString("0")).Append("%), ").Append(errors.Count).Append(" errors");
            foreach (var pair in endings) text.Append("\n  ending ").Append(pair.Key).Append(": ").Append(pair.Value);
            foreach (var pair in failures) text.Append("\n  lost ").Append(pair.Key).Append(": ").Append(pair.Value);
            for (var i = 0; i < errors.Count && i < 5; i++) text.Append("\n  ERROR ").Append(errors[i]);
            return text.ToString();
        }
    }

    /// <summary>
    /// Plays the whole story without a screen, many times over, to find dead ends and to measure how hard it is.
    /// A careless bot decides everything at random. A careful one plays like a sensible first-time player:
    /// it feeds people when it can and wins a minigame as often as its skill says.
    /// </summary>
    public static class PlaythroughBot
    {
        public const string FirstChapter = "chapter1";
        const int MaxSteps = 2000;

        /// <summary>Endings in which nobody is flown out.</summary>
        static readonly string[] Unrescued = { "missed_dawn", "the_scratch" };

        public static BotReport Run(int runs, int seed, bool careful, float skill = 0.7f)
        {
            var chapters = new Dictionary<string, Chapter>();
            Chapter Load(string id)
            {
                if (string.IsNullOrEmpty(id)) return null;
                if (!chapters.TryGetValue(id, out var chapter)) chapters[id] = chapter = Chapter.Load(id);
                return chapter;
            }

            var table = EventTable.Load();
            var endings = EndingTable.Load();
            var report = new BotReport { runs = runs };
            for (var i = 0; i < runs; i++)
            {
                var random = new Random(seed + i);
                var runner = new StoryRunner(Load, table, endings);
                try
                {
                    runner.StartNew(GameState.NewGame(null, seed + i), FirstChapter);
                    var steps = 0;
                    while (!runner.HasFailed && runner.Current.type != NodeType.Ending)
                    {
                        if (++steps > MaxSteps) throw new InvalidOperationException("The run never ends.");
                        Step(runner, random, careful, skill);
                    }

                    if (runner.HasFailed)
                    {
                        Count(report.failures, runner.State.failure + " in " + runner.State.chapterId);
                    }
                    else
                    {
                        report.completed++;
                        var ending = runner.State.endingId ?? "(none)";
                        Count(report.endings, ending);
                        if (Array.IndexOf(Unrescued, ending) < 0) report.rescued++;
                    }
                }
                catch (Exception e)
                {
                    report.errors.Add("run " + (seed + i) + " at " + runner.State?.chapterId + "/" + runner.State?.nodeId + ": " + e.Message);
                }
            }
            return report;
        }

        static void Step(StoryRunner runner, Random random, bool careful, float skill)
        {
            var node = runner.Current;
            if (node.type == NodeType.Minigame)
            {
                // A win is the best outcome. Anything else is one of the others, picked evenly.
                var win = careful ? random.NextDouble() < skill : random.Next(node.options.Count) == 0;
                var index = win || node.options.Count == 1 ? 0 : 1 + random.Next(node.options.Count - 1);
                runner.Finish(new MinigameResult(index == 0, node.options[index].minScore));
            }
            else if (NodeType.HasOptions(node))
            {
                var open = node.options.FindAll(runner.IsAvailable);
                if (open.Count == 0) throw new InvalidOperationException("Every option is locked.");
                var timedOut = !careful && node.timer > 0 && random.Next(4) == 0;
                runner.Choose(timedOut ? node.defaultOption : open[random.Next(open.Count)].id);
            }
            else if (node.type == NodeType.Rations)
            {
                runner.Serve(careful ? CarefulPlan(runner.State) : RandomPlan(runner.State, random));
            }
            else
            {
                runner.Continue();
            }
        }

        static Dictionary<string, Portion> RandomPlan(GameState state, Random random)
        {
            var plan = new Dictionary<string, Portion>();
            foreach (var member in state.party)
            {
                plan[member.id] = (Portion)random.Next(3);
                if (!Rations.CanServe(state, plan)) plan[member.id] = Portion.None;
            }
            return plan;
        }

        /// <summary>
        /// Full portions while the stores cover the nights left, half portions when they run short,
        /// and the weakest fed first when there is not enough for everyone.
        /// </summary>
        static Dictionary<string, Portion> CarefulPlan(GameState state)
        {
            var nightsLeft = Math.Max(1, Balance.Get("total_days") - state.day);
            var stores = Math.Min(state.water, state.food);
            var fullNight = 0;
            foreach (var member in state.party) fullNight += Rations.Cost(member.id, Portion.Full);
            var wanted = stores >= fullNight * nightsLeft || stores >= fullNight * 2 ? Portion.Full : Portion.Half;

            var order = new List<Member>(state.party);
            order.Sort((a, b) => a.health != b.health ? a.health.CompareTo(b.health) : b.shortNights.CompareTo(a.shortNights));

            var plan = new Dictionary<string, Portion>();
            foreach (var member in order)
            {
                // Someone about to lose a health step gets a full portion if there is one.
                var portion = member.health <= 1 || member.shortNights > 0 ? Portion.Full : wanted;
                for (plan[member.id] = portion; !Rations.CanServe(state, plan) && plan[member.id] != Portion.None;)
                    plan[member.id] = plan[member.id] - 1;
            }
            return plan;
        }

        static void Count(Dictionary<string, int> counts, string key)
        {
            counts.TryGetValue(key, out var n);
            counts[key] = n + 1;
        }
    }
}
