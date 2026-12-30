using System;
using System.Collections.Generic;

namespace SevenDawns
{
    /// <summary>
    /// The rules of the match-3 board, with no drawing in them. Cells hold an item type, or
    /// Empty just after a match is cleared. (0, 0) is the bottom-left cell.
    /// </summary>
    public class Match3Board
    {
        public const int Empty = -1;

        public readonly int Cols, Rows, Types;
        public readonly int[] Collected;   // cleared cells, counted per item type

        readonly int[,] cells;
        readonly Random random;

        public Match3Board(int cols, int rows, int types, int seed)
        {
            Cols = cols;
            Rows = rows;
            Types = Math.Max(3, types);
            Collected = new int[Types];
            cells = new int[cols, rows];
            random = new Random(seed);
            Deal();
        }

        public int this[int x, int y] => cells[x, y];

        public static bool Adjacent(int ax, int ay, int bx, int by) => Math.Abs(ax - bx) + Math.Abs(ay - by) == 1;

        /// <summary>Swaps two neighbours if that makes a line. Otherwise leaves the board alone and returns false.</summary>
        public bool TrySwap(int ax, int ay, int bx, int by)
        {
            if (!Inside(ax, ay) || !Inside(bx, by) || !Adjacent(ax, ay, bx, by)) return false;
            Swap(ax, ay, bx, by);
            if (FindMatches().Count > 0) return true;
            Swap(ax, ay, bx, by);
            return false;
        }

        /// <summary>Every cell that is part of a line of three or more.</summary>
        public HashSet<(int x, int y)> FindMatches()
        {
            var found = new HashSet<(int, int)>();
            for (var y = 0; y < Rows; y++)
                for (var x = 0; x < Cols; x++)
                {
                    var type = cells[x, y];
                    if (type == Empty) continue;
                    if (x + 2 < Cols && cells[x + 1, y] == type && cells[x + 2, y] == type)
                        for (var i = 0; i < 3; i++) found.Add((x + i, y));
                    if (y + 2 < Rows && cells[x, y + 1] == type && cells[x, y + 2] == type)
                        for (var i = 0; i < 3; i++) found.Add((x, y + i));
                }
            return found;
        }

        /// <summary>Empties every matched cell and counts it. Returns how many were cleared.</summary>
        public int ClearMatches()
        {
            var matches = FindMatches();
            foreach (var (x, y) in matches)
            {
                Collected[cells[x, y]]++;
                cells[x, y] = Empty;
            }
            return matches.Count;
        }

        /// <summary>Drops cells into the gaps below them and deals new ones in at the top.</summary>
        public void Collapse()
        {
            for (var x = 0; x < Cols; x++)
            {
                var write = 0;
                for (var y = 0; y < Rows; y++)
                {
                    if (cells[x, y] == Empty) continue;
                    var type = cells[x, y];
                    cells[x, y] = Empty;
                    cells[x, write++] = type;
                }
                for (; write < Rows; write++) cells[x, write] = random.Next(Types);
            }
        }

        /// <summary>Clears and collapses until nothing matches, then makes sure a move exists.</summary>
        public void Resolve()
        {
            while (ClearMatches() > 0) Collapse();
            if (!HasMoves()) Shuffle();
        }

        public bool HasMoves()
        {
            for (var y = 0; y < Rows; y++)
                for (var x = 0; x < Cols; x++)
                    if (WouldMatch(x, y, x + 1, y) || WouldMatch(x, y, x, y + 1)) return true;
            return false;
        }

        /// <summary>Deals the board again, for when no move is left.</summary>
        public void Shuffle() => Deal();

        // A fresh board with no line already made and at least one move to play.
        void Deal()
        {
            do
            {
                for (var y = 0; y < Rows; y++)
                    for (var x = 0; x < Cols; x++)
                    {
                        int type;
                        do type = random.Next(Types);
                        while ((x >= 2 && cells[x - 1, y] == type && cells[x - 2, y] == type) ||
                               (y >= 2 && cells[x, y - 1] == type && cells[x, y - 2] == type));
                        cells[x, y] = type;
                    }
            }
            while (!HasMoves());
        }

        bool WouldMatch(int ax, int ay, int bx, int by)
        {
            if (!Inside(bx, by)) return false;
            Swap(ax, ay, bx, by);
            var matched = FindMatches().Count > 0;
            Swap(ax, ay, bx, by);
            return matched;
        }

        bool Inside(int x, int y) => x >= 0 && y >= 0 && x < Cols && y < Rows;

        void Swap(int ax, int ay, int bx, int by)
        {
            var held = cells[ax, ay];
            cells[ax, ay] = cells[bx, by];
            cells[bx, by] = held;
        }
    }
}
