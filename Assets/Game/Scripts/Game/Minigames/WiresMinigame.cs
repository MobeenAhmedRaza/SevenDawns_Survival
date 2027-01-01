using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Wire connect: join each terminal on the left to its partner on the right. Drag from one to the
    /// other, or tap one and then the other. A wrong join is a spark, and only so many are allowed.
    /// Settings: wires, misses. Score: 1 = all joined, 0 = not.
    /// </summary>
    public class WiresMinigame : IMinigame
    {
        // A letter as well as a colour, so the pairs can be told apart without colour.
        static readonly (string letter, string wire, Color colour)[] Kinds =
        {
            ("A", "RADIO_WIRE_RED", new Color32(0xD9, 0x3B, 0x3B, 0xFF)), ("B", "RADIO_WIRE_BLUE", new Color32(0x2F, 0x7F, 0xE0, 0xFF)),
            ("C", "RADIO_WIRE_YELLOW", new Color32(0xE0, 0xB4, 0x12, 0xFF)), ("D", "RADIO_WIRE_GREEN", new Color32(0x2F, 0x9E, 0x6B, 0xFF)),
            ("E", "RADIO_WIRE_PURPLE", new Color32(0x9B, 0x59, 0xD0, 0xFF)), ("F", "RADIO_WIRE_ORANGE", new Color32(0xE0, 0x7B, 0x2B, 0xFF)),
        };

        MinigameShell shell;
        RectTransform board;
        RectTransform[] left, right;
        int[] rightKind;       // which wire each right-hand terminal belongs to
        bool[] joined;
        int selected = -1, missesAllowed;
        Vector2 area;
        TextMeshProUGUI status;

        public int Wires { get; private set; }
        public int Joined { get; private set; }
        public int Misses { get; private set; }

        /// <summary>The right-hand terminal that completes a left-hand one.</summary>
        public int PartnerOf(int leftIndex) => System.Array.IndexOf(rightKind, leftIndex);

        public void Init(MinigameShell shell)
        {
            this.shell = shell;
            Wires = Mathf.Clamp(shell.Setting("wires", 4), 2, Kinds.Length);
            missesAllowed = Mathf.Max(0, shell.Setting("misses", 2));

            // Shuffle the right-hand side so no wire runs straight across by luck of the deal alone.
            var random = new System.Random(shell.Seed);
            rightKind = new int[Wires];
            for (var i = 0; i < Wires; i++) rightKind[i] = i;
            for (var i = Wires - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (rightKind[i], rightKind[j]) = (rightKind[j], rightKind[i]);
            }

            status = Ui.Label("Status", shell.Area, "", 42, 0f, 0.92f, 1f, 1f, Ui.Accent);
            status.fontStyle = FontStyles.Bold;

            // The terminals sit on the open back of the radio, under its dial.
            var size = Mathf.Min(shell.Area.rect.width, shell.Area.rect.height * 0.9f);
            board = Art.Sized("Radio", shell.Area, "RADIO_OPEN_RADIO_PANEL", 0.5f, 0.45f, Vector2.one * size).rectTransform;
            area = board.sizeDelta;
            left = new RectTransform[Wires];
            right = new RectTransform[Wires];
            joined = new bool[Wires];
            for (var i = 0; i < Wires; i++)
            {
                left[i] = Terminal("Left_" + i, i, 0.12f, i);
                right[i] = Terminal("Right_" + i, rightKind[i], 0.66f, i);
            }

            var pad = PointerPad.Cover(board);
            pad.Down = point => Press(point);
            pad.Up = point => Release(point);
            Redraw();
        }

        RectTransform Terminal(string name, int kind, float x, int row)
        {
            const float bottom = 0.10f, height = 0.61f;
            var terminal = Ui.Rect(name, board, x, bottom + height * row / Wires, x + 0.22f, bottom + height * (row + 1) / Wires);
            var size = Mathf.Min(0.22f, height / Wires * 0.94f) * area.x;
            var socket = Art.Sized("Socket", terminal, "RADIO_SOCKET", 0.5f, 0.5f, Vector2.one * size).transform;
            var plug = Art.Picture("Plug", socket, "UI Blue/button_round_flat", 0.24f, 0.24f, 0.76f, 0.76f);
            plug.color = Kinds[kind].colour;
            Ui.Heading("Letter", plug.transform, Kinds[kind].letter, 60, 0.15f, 0.12f, 0.85f, 0.88f);
            return terminal;
        }

        public void Tick(float seconds) { }

        public MinigameResult TimeUp() => new MinigameResult(false, 0);

        void Press(Vector2 point)
        {
            var hit = Hit(left, point);
            if (hit >= 0 && !joined[hit]) Select(hit);
        }

        void Release(Vector2 point)
        {
            var hit = Hit(right, point);
            if (hit >= 0 && selected >= 0) Connect(selected, hit);
        }

        int Hit(RectTransform[] terminals, Vector2 point)
        {
            for (var i = 0; i < terminals.Length; i++)
            {
                var min = Vector2.Scale(terminals[i].anchorMin, area);
                var max = Vector2.Scale(terminals[i].anchorMax, area);
                if (point.x >= min.x && point.x <= max.x && point.y >= min.y && point.y <= max.y) return i;
            }
            return -1;
        }

        void Select(int leftIndex)
        {
            selected = leftIndex;
            for (var i = 0; i < Wires; i++) left[i].localScale = Vector3.one * (i == selected ? 1.15f : 1f);
        }

        /// <summary>Tries to join a left-hand terminal to a right-hand one.</summary>
        public void Connect(int leftIndex, int rightIndex)
        {
            if (shell.IsOver || joined[leftIndex]) return;
            Select(-1);

            if (rightKind[rightIndex] != leftIndex)
            {
                Misses++;
                Feedback.Miss();
                shell.Flash("Spark!", Ui.Danger);
                Redraw();
                if (Misses > missesAllowed) shell.Finish(new MinigameResult(false, 0));
                return;
            }

            joined[leftIndex] = true;
            Joined++;
            Feedback.Hit();
            Wire(Centre(left[leftIndex]), Centre(right[rightIndex]), Kinds[leftIndex].wire);
            Redraw();
            if (Joined == Wires) shell.Finish(new MinigameResult(true, 1));
        }

        Vector2 Centre(RectTransform terminal) => Vector2.Scale((terminal.anchorMin + terminal.anchorMax) / 2f, area);

        // A wire is a strip across the middle of its canvas, 26 pixels high out of 512, turned to run from one point to the other.
        void Wire(Vector2 from, Vector2 to, string id)
        {
            const float thickness = 30f;
            var wire = Art.Sized("Wire", board, id, 0f, 0f, new Vector2((to - from).magnitude, thickness * 512f / 26f));
            wire.preserveAspect = false;
            wire.rectTransform.anchoredPosition = (from + to) / 2f;
            wire.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
        }

        void Redraw() =>
            status.text = "JOINED " + Joined + " / " + Wires + "     SPARKS LEFT " + Mathf.Max(0, missesAllowed - Misses);
    }
}
