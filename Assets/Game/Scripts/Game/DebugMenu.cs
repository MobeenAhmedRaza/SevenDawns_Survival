using System;
using TMPro;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>Development-only overlay: edit the state, jump to any node, wipe the save.</summary>
    class DebugMenu
    {
        const int Columns = 2, Rows = 7, PageSize = Columns * Rows;

        readonly RectTransform root;
        readonly Func<StoryRunner> runner;
        readonly Action onChanged, onTitle;
        int page;

        public bool IsOpen { get; private set; }

        public DebugMenu(RectTransform root, Func<StoryRunner> runner, Action onChanged, Action onTitle)
        {
            this.root = root;
            this.runner = runner;
            this.onChanged = onChanged;
            this.onTitle = onTitle;
        }

        public void Open()
        {
            IsOpen = true;
            Build();
        }

        public void Close()
        {
            IsOpen = false;
            Ui.Clear(root);
        }

        void Build()
        {
            Ui.Clear(root);
            var panel = Ui.Panel("DebugPanel", root, new Color(0.03f, 0.04f, 0.08f, 1f), 0f, 0f, 1f, 1f, blocksTaps: true)
                .rectTransform;
            Ui.Label("Header", panel, "DEBUG", 60, 0.05f, 0.93f, 0.95f, 0.98f, Ui.Accent).fontStyle = FontStyles.Bold;
            Ui.Button("CloseButton", panel, "CLOSE", Ui.SlateLight, Close, 0.06f, 0.03f, 0.48f, 0.09f, 36f);
            Ui.Button("DeleteSaveButton", panel, "DELETE SAVE", Ui.Danger, DeleteSave, 0.52f, 0.03f, 0.94f, 0.09f, 36f);

            var story = runner();
            if (story.Current == null)
            {
                Ui.Label("Empty", panel, "Start a game to edit its state.", 40, 0.05f, 0.5f, 0.95f, 0.6f, Ui.Muted);
                return;
            }

            const float step = 0.039f, height = 0.034f;
            var top = 0.925f;
            foreach (var stat in GameState.StatNames)
            {
                var name = stat;
                Row(panel, stat, stat + ": " + story.State.Get(stat), top, height, () => Change(name, -1), () => Change(name, 1));
                top -= step;
            }
            var player = story.State.Find(GameState.Player);
            if (player != null)
                Row(panel, "health", "player health: " + player.health, top, height, () => Hurt(-1), () => Hurt(1));

            var nodes = story.Chapter.nodes;
            var pages = Mathf.Max(1, Mathf.CeilToInt(nodes.Count / (float)PageSize));
            page = Mathf.Clamp(page, 0, pages - 1);
            Ui.Label("JumpHeader", panel, "Jump to node   (" + (page + 1) + " of " + pages + ")   now: " + story.Current.id,
                34, 0.06f, 0.495f, 0.94f, 0.53f, Ui.Muted);

            for (var i = 0; i < PageSize && page * PageSize + i < nodes.Count; i++)
            {
                var node = nodes[page * PageSize + i];
                var x = 0.06f + i % Columns * 0.45f;
                var y = 0.49f - i / Columns * 0.047f;
                Ui.Button("Jump_" + node.id, panel, node.id, node == story.Current ? Ui.Good : Ui.SlateLight,
                    () => Jump(node.id), x, y - 0.042f, x + 0.43f, y, 30f);
            }

            Ui.Button("PrevPageButton", panel, "< PREV", Ui.SlateLight, () => Turn(-1), 0.06f, 0.105f, 0.48f, 0.15f, 32f)
                .interactable = page > 0;
            Ui.Button("NextPageButton", panel, "NEXT >", Ui.SlateLight, () => Turn(1), 0.52f, 0.105f, 0.94f, 0.15f, 32f)
                .interactable = page < pages - 1;
        }

        static void Row(RectTransform panel, string id, string text, float top, float height, Action minus, Action plus)
        {
            Ui.Label("Stat_" + id, panel, text, 36, 0.08f, top - height, 0.50f, top, null, TextAlignmentOptions.Left);
            Ui.Button("Minus_" + id, panel, "-", Ui.SlateLight, minus, 0.54f, top - height, 0.72f, top);
            Ui.Button("Plus_" + id, panel, "+", Ui.SlateLight, plus, 0.76f, top - height, 0.94f, top);
        }

        void Change(string stat, int delta)
        {
            runner().State.Add(stat, delta);
            onChanged();
            Build();
        }

        void Hurt(int delta)
        {
            Effects.Apply(runner().State, "health " + GameState.Player + " " + delta);
            onChanged();
            Build();
        }

        void Turn(int delta)
        {
            page += delta;
            Build();
        }

        void Jump(string nodeId)
        {
            Close();
            runner().JumpTo(nodeId);
        }

        void DeleteSave()
        {
            SaveSystem.Delete();
            onTitle();
        }
    }
}
