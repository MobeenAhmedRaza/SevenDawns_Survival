using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Match-3 with quotas: swap neighbours to line up three, and collect the asked-for number of
    /// each wanted item before the timer ends. Swipe a tile, or tap one tile and then its neighbour.
    /// Settings: cols, rows, types, quota_water, quota_food, quota_batteries, quota_medicine.
    /// </summary>
    public class Match3Minigame : IMinigame
    {
        // The letter keeps tiles apart for players who cannot tell the colours apart.
        static readonly (string name, string letter, Color colour)[] Kinds =
        {
            ("Water", "W", new Color32(0x2F, 0x7F, 0xE0, 0xFF)),
            ("Food", "F", new Color32(0xD9, 0x77, 0x2B, 0xFF)),
            ("Batteries", "B", new Color32(0xC9, 0xA4, 0x12, 0xFF)),
            ("Medicine", "M", new Color32(0xC9, 0x3B, 0x4B, 0xFF)),
            ("Torch", "T", new Color32(0x6B, 0x74, 0x8F, 0xFF)),
            ("Soda", "S", new Color32(0x2F, 0x9E, 0x6B, 0xFF)),
        };

        const float StepSeconds = 0.16f;

        enum Phase { Idle, Clear, Fall }

        MinigameShell shell;
        Sprite[] art;              // per kind: TILE_<NAME>, else ICON_<NAME>, else null (letter on colour)
        Image[,] tiles, pictures;
        TextMeshProUGUI[,] letters;
        readonly List<TextMeshProUGUI> quotaLabels = new List<TextMeshProUGUI>();
        readonly List<int> quotaTypes = new List<int>();
        int[] quotas;
        float cell, wait;
        Phase phase;
        (int x, int y)? selected;
        (int x, int y) pressed;
        Vector2 pressedAt;

        public Match3Board Board { get; private set; }

        public void Init(MinigameShell shell)
        {
            this.shell = shell;
            // Seven columns is the most a phone can show with tiles still a comfortable size to touch.
            var cols = Mathf.Clamp(shell.Setting("cols", 6), 4, 7);
            var rows = Mathf.Clamp(shell.Setting("rows", 6), 4, 8);
            var types = Mathf.Clamp(shell.Setting("types", 5), 3, Kinds.Length);
            Board = new Match3Board(cols, rows, types, shell.Seed);

            art = new Sprite[Kinds.Length];
            for (var kind = 0; kind < Kinds.Length; kind++)
            {
                var id = Kinds[kind].name.ToUpperInvariant();
                art[kind] = Art.First("TILE_" + id, "ICON_" + id);
            }

            quotas = new int[types];
            for (var type = 0; type < types; type++)
            {
                quotas[type] = shell.Setting("quota_" + Kinds[type].name.ToLowerInvariant(), 0);
                if (quotas[type] > 0) quotaTypes.Add(type);
            }

            var width = 1f / Mathf.Max(1, quotaTypes.Count);
            for (var i = 0; i < quotaTypes.Count; i++)
            {
                var chip = Ui.Panel("Quota_" + Kinds[quotaTypes[i]].name, shell.Area, Kinds[quotaTypes[i]].colour,
                    i * width + 0.01f, 0.915f, (i + 1) * width - 0.01f, 0.995f).rectTransform;
                quotaLabels.Add(Ui.Label("Text", chip, "", 40, 0.03f, 0.05f, 0.97f, 0.95f));
                quotaLabels[i].fontStyle = FontStyles.Bold;
            }

            var area = shell.Area.rect.size;
            cell = Mathf.Min(area.x / cols, area.y * 0.89f / rows);
            var board = Ui.Rect("Board", shell.Area, 0f, 0f, 0f, 0f);
            board.anchorMin = board.anchorMax = new Vector2(0.5f, 0f);
            board.pivot = new Vector2(0.5f, 0f);
            board.sizeDelta = new Vector2(cols * cell, rows * cell);
            board.anchoredPosition = Vector2.zero;
            Ui.Panel("BoardBack", board, Ui.Shade, 0f, 0f, 1f, 1f);

            tiles = new Image[cols, rows];
            pictures = new Image[cols, rows];
            letters = new TextMeshProUGUI[cols, rows];
            for (var y = 0; y < rows; y++)
                for (var x = 0; x < cols; x++)
                {
                    tiles[x, y] = Ui.Panel("Tile_" + x + "_" + y, board, Color.clear,
                        (x + 0.05f) / cols, (y + 0.05f) / rows, (x + 0.95f) / cols, (y + 0.95f) / rows);
                    pictures[x, y] = Ui.Panel("Picture", tiles[x, y].transform, Color.clear, 0.1f, 0.1f, 0.9f, 0.9f);
                    pictures[x, y].preserveAspect = true;
                    letters[x, y] = Ui.Label("Letter", tiles[x, y].transform, "", 64, 0.1f, 0.1f, 0.9f, 0.9f);
                    letters[x, y].fontStyle = FontStyles.Bold;
                }

            var pad = PointerPad.Cover(board);
            pad.Down = Press;
            pad.Up = Release;
            Redraw();
        }

        public void Tick(float seconds)
        {
            if (phase == Phase.Idle || (wait -= seconds) > 0f) return;
            wait = StepSeconds;

            if (phase == Phase.Fall)
            {
                Board.Collapse();
                phase = Phase.Clear;
            }
            else if (Board.ClearMatches() > 0)
            {
                phase = Phase.Fall;
            }
            else
            {
                phase = Phase.Idle;
                if (!Board.HasMoves())
                {
                    Board.Shuffle();
                    shell.Flash("No moves left. Shuffled.", Color.white);
                }
            }

            Redraw();
            if (Score() >= 100) shell.Finish(Result());
        }

        public MinigameResult TimeUp() => Result();

        /// <summary>Percent of the quotas filled, 0 to 100.</summary>
        public int Score()
        {
            int have = 0, want = 0;
            for (var type = 0; type < quotas.Length; type++)
            {
                want += quotas[type];
                have += Mathf.Min(quotas[type], Board.Collected[type]);
            }
            return want == 0 ? 100 : have * 100 / want;
        }

        MinigameResult Result() => new MinigameResult(Score() >= 50, Score());

        void Press(Vector2 point)
        {
            pressed = CellAt(point);
            pressedAt = point;
        }

        void Release(Vector2 point)
        {
            var drag = point - pressedAt;
            if (drag.magnitude < cell * 0.4f)
            {
                TapCell(pressed.x, pressed.y);
            }
            else
            {
                // A swipe swaps with the neighbour in the direction it mostly went.
                var step = Mathf.Abs(drag.x) > Mathf.Abs(drag.y) ? ((int)Mathf.Sign(drag.x), 0) : (0, (int)Mathf.Sign(drag.y));
                Swap(pressed, (pressed.x + step.Item1, pressed.y + step.Item2));
            }
        }

        /// <summary>Tap one tile to pick it up, then a neighbour to swap them.</summary>
        public void TapCell(int x, int y)
        {
            if (phase != Phase.Idle || shell.IsOver) return;
            if (selected == null || !Match3Board.Adjacent(selected.Value.x, selected.Value.y, x, y))
            {
                selected = selected == (x, y) ? ((int, int)?)null : (x, y);
                Redraw();
            }
            else
            {
                Swap(selected.Value, (x, y));
            }
        }

        void Swap((int x, int y) a, (int x, int y) b)
        {
            if (phase != Phase.Idle || shell.IsOver) return;
            selected = null;
            if (Board.TrySwap(a.x, a.y, b.x, b.y))
            {
                Feedback.Hit();
                phase = Phase.Clear;
                wait = StepSeconds;
            }
            else
            {
                Feedback.Miss();
                shell.Flash("No match", Ui.Danger);
            }
            Redraw();
        }

        (int x, int y) CellAt(Vector2 point) =>
            (Mathf.Clamp((int)(point.x / cell), 0, Board.Cols - 1), Mathf.Clamp((int)(point.y / cell), 0, Board.Rows - 1));

        void Redraw()
        {
            for (var y = 0; y < Board.Rows; y++)
                for (var x = 0; x < Board.Cols; x++)
                {
                    var type = Board[x, y];
                    var picture = type == Match3Board.Empty ? null : art[type];
                    tiles[x, y].color = type == Match3Board.Empty ? Color.clear : Kinds[type].colour;
                    pictures[x, y].sprite = picture;
                    pictures[x, y].color = picture != null ? Color.white : Color.clear;
                    letters[x, y].text = type == Match3Board.Empty || picture != null ? "" : Kinds[type].letter;
                    tiles[x, y].rectTransform.localScale = Vector3.one * (selected == (x, y) ? 1.14f : 1f);
                }

            for (var i = 0; i < quotaTypes.Count; i++)
            {
                var type = quotaTypes[i];
                var have = Mathf.Min(quotas[type], Board.Collected[type]);
                quotaLabels[i].text = Kinds[type].name.ToUpperInvariant() + "  " + have + " / " + quotas[type];
            }
        }
    }
}
