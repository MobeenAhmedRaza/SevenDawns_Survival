using System;
using System.Collections.Generic;

namespace SevenDawns
{
    /// <summary>Steps through a chapter's nodes and keeps the game state in step with them.</summary>
    public class StoryRunner
    {
        readonly Func<string, Chapter> load;
        EventTable table;
        EndingTable endings;

        public GameState State { get; private set; }
        public Chapter Chapter { get; private set; }
        public Node Current { get; private set; }

        /// <summary>Raised after a node is entered and its effects are applied. Save here.</summary>
        public event Action NodeEntered;

        /// <summary>Raised after the first node of a chapter is entered. Take the retry checkpoint here.</summary>
        public event Action ChapterStarted;

        public StoryRunner(Func<string, Chapter> load = null, EventTable table = null, EndingTable endings = null)
        {
            this.load = load ?? Chapter.Load;
            this.table = table;
            this.endings = endings;
        }

        public EndingTable Endings => endings ?? (endings = EndingTable.Load());

        /// <summary>The ending the story reached, or null while it is still running.</summary>
        public Ending CurrentEnding =>
            State == null || string.IsNullOrEmpty(State.endingId) ? null : Endings.Find(State.endingId);

        public EventTable Table => table ?? (table = EventTable.Load());

        /// <summary>True once the run is lost. Nothing but a retry moves the story after that.</summary>
        public bool HasFailed => State != null && !string.IsNullOrEmpty(State.failure);

        /// <summary>The random event showing on the current node, or null.</summary>
        public RandomEvent CurrentEvent =>
            State == null || string.IsNullOrEmpty(State.eventId) ? null : Table.FindEvent(State.eventId);

        public void StartNew(GameState state, string chapterId)
        {
            State = state;
            OpenChapter(chapterId);
            Enter(Chapter.start);
            ChapterStarted?.Invoke();
        }

        /// <summary>Returns to the saved node without applying its effects a second time.</summary>
        public bool Resume(GameState state)
        {
            var chapter = state == null ? null : load(state.chapterId);
            var node = chapter?.Find(state.nodeId);
            if (node == null) return false;

            State = state;
            Chapter = chapter;
            Current = node;
            NodeEntered?.Invoke();
            return true;
        }

        /// <summary>The chapter after this one, or null at the end of the story.</summary>
        public Chapter NextChapter => Chapter == null ? null : load(Chapter.nextChapter);

        public bool HasNextChapter =>
            Current != null && Current.type == NodeType.ChapterEnd && load(Chapter.nextChapter) != null;

        /// <summary>Moves on from a node that needs no decision.</summary>
        public void Continue()
        {
            RequireRunning();
            if (NodeType.HasOptions(Current) || Current.type == NodeType.Rations)
                throw new InvalidOperationException("Node '" + Current.id + "' needs a decision.");

            if (Current.type == NodeType.ChapterEnd)
            {
                OpenChapter(Chapter.nextChapter);
                Enter(Chapter.start);
                ChapterStarted?.Invoke();
            }
            else if (Current.type != NodeType.Ending)
            {
                Enter(NextOf(Current));
            }
        }

        public bool IsAvailable(Option option) => Conditions.All(State, option.conditions);

        /// <summary>Picks a choice option, or reports the outcome of a minigame.</summary>
        public void Choose(string optionId)
        {
            RequireRunning();
            var option = NodeType.HasOptions(Current) ? Current.FindOption(optionId) : null;
            if (option == null)
                throw new InvalidOperationException("No option '" + optionId + "' on node '" + Current.id + "'.");
            if (!IsAvailable(option))
                throw new InvalidOperationException("Option '" + optionId + "' is locked.");

            Effects.Apply(State, option.effects);
            Enter(string.IsNullOrEmpty(option.next) ? NextOf(Current) : option.next);
        }

        /// <summary>Ends a minigame: applies what was earned in play, then takes the outcome its score maps to.</summary>
        public void Finish(MinigameResult result)
        {
            RequireRunning();
            if (Current.type != NodeType.Minigame)
                throw new InvalidOperationException("Node '" + Current.id + "' is not a minigame.");
            var outcome = Minigames.Outcome(Current, result.score);
            Effects.Apply(State, result.rewards);
            Choose(outcome.id);
        }

        public void Serve(IReadOnlyDictionary<string, Portion> plan)
        {
            RequireRunning();
            if (Current.type != NodeType.Rations)
                throw new InvalidOperationException("Node '" + Current.id + "' is not a rations node.");
            Rations.Serve(State, plan);
            Enter(NextOf(Current));
        }

        /// <summary>Debug: go straight to a node, applying its effects.</summary>
        public void JumpTo(string nodeId) => Enter(nodeId);

        /// <summary>Marks the run as lost if the state is in a fail state. Returns true if it is lost.</summary>
        public bool CheckFailure()
        {
            if (!HasFailed) State.failure = FailStates.Check(State);
            return HasFailed;
        }

        void RequireRunning()
        {
            if (HasFailed) throw new InvalidOperationException("The run is over (" + State.failure + ").");
        }

        string NextOf(Node node)
        {
            foreach (var branch in node.branches)
                if (Conditions.All(State, branch.conditions)) return branch.next;
            return node.next;
        }

        void OpenChapter(string chapterId)
        {
            Chapter = load(chapterId)
                ?? throw new InvalidOperationException("Chapter '" + chapterId + "' was not found.");
        }

        void Enter(string nodeId)
        {
            var node = Find(nodeId);
            RandomEvent picked = null;

            // Gates, and event nodes with nothing to show, are passed straight through.
            for (var hops = 0; ; hops++)
            {
                if (hops > 200) throw new InvalidOperationException("The story loops without stopping at '" + node.id + "'.");
                var passThrough = node.type == NodeType.Gate ||
                    (node.type == NodeType.Event && (picked = Table.Pick(State, node)) == null);
                if (!passThrough) break;
                Effects.Apply(State, node.effects);
                node = Find(NextOf(node));
            }

            Effects.Apply(State, node.effects);
            State.eventId = picked?.id;
            if (picked != null)
            {
                State.seenEvents.Add(picked.id);
                Effects.Apply(State, picked.effects);
            }

            if (node.type == NodeType.Ending)
                State.endingId = string.IsNullOrEmpty(node.ending) ? Endings.Pick(State)?.id : node.ending;

            State.chapterId = Chapter.id;
            State.nodeId = node.id;
            Current = node;
            CheckFailure();
            NodeEntered?.Invoke();
        }

        Node Find(string nodeId) =>
            Chapter.Find(nodeId)
            ?? throw new InvalidOperationException("Node '" + nodeId + "' was not found in " + Chapter.id + ".");
    }
}
