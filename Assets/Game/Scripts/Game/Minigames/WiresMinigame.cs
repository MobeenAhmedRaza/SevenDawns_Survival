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
        static readonly (string letter, Color colour)[] Kinds =
        {
            ("A", new Color32(0xD9, 0x3B, 0x3B, 0xFF)), ("B", new Color32(0x2F, 0x7F, 0xE0, 0xFF)),
            ("C", new Color32(0xE0, 0xB4, 0x12, 0xFF)), ("D", new Color32(0x2F, 0x9E, 0x6B, 0xFF)),
            ("E", new Color32(0x9B, 0x59, 0xD0, 0xFF)), ("F", new Color32(0xE0, 0x7B, 0x2B, 0xFF)),
        };

        MinigameShell shell;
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
            area = shell.Area.rect.size;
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
            left = new RectTransform[Wires];
            right = new RectTransform[Wires];
            joined = new bool[Wires];
            for (var i = 0; i < Wires; i++)
            {
                left[i] = Terminal("Left_" + i, i, 0.02f, i);
                right[i] = Terminal("Right_" + i, rightKind[i], 0.74f, i);
            }

            var pad = PointerPad.Cover(shell.Area);
            pad.Down = point => Press(point);
            pad.Up = point => Release(point);
            Redraw();
        }

        RectTransform Terminal(string name, int kind, float x, int row)
        {
            var height = 0.88f / Wires;
            var panel = Ui.Panel(name, shell.Area, Kinds[kind].colour, x, row * height + 0.02f, x + 0.24f, (row + 1) * height - 0.02f);
            Ui.Label("Letter", panel.transform, Kinds[kind].letter, 80, 0.1f, 0.1f, 0.9f, 0.9f).fontStyle = FontStyles.Bold;
            return panel.rectTransform;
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
            for (var i = 0; i < Wires; i++) left[i].localScale = Vector3.one * (i == selected ? 1.1f : 1f);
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
            Wire(Centre(left[leftIndex], 1f), Centre(right[rightIndex], 0f), Kinds[leftIndex].colour);
            Redraw();
            if (Joined == Wires) shell.Finish(new MinigameResult(true, 1));
        }

        Vector2 Centre(RectTransform terminal, float side) => new Vector2(
            Mathf.Lerp(terminal.anchorMin.x, terminal.anchorMax.x, side) * area.x,
            (terminal.anchorMin.y + terminal.anchorMax.y) / 2f * area.y);

        // A wire is a thin bar turned to run from one point to the other.
        void Wire(Vector2 from, Vector2 to, Color colour)
        {
            var bar = Ui.Panel("Wire", shell.Area, colour, 0f, 0f, 0f, 0f).rectTransform;
            bar.sizeDelta = new Vector2((to - from).magnitude, 18f);
            bar.anchoredPosition = (from + to) / 2f;
            bar.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
        }

        void Redraw() =>
            status.text = "JOINED " + Joined + " / " + Wires + "     SPARKS LEFT " + Mathf.Max(0, missesAllowed - Misses);
    }
}
