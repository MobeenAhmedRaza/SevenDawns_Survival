using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// Drag to a drop zone: move every item into the zone before the timer ends. An item can be
    /// dragged there, or tapped to send it. Settings: items.
    /// </summary>
    public class DragDropMinigame : IMinigame
    {
        static readonly string[] Names = { "Shelf", "Workbench", "Fridge", "Crate", "Locker", "Table", "Chair", "Pallet" };

        const float ZoneBottom = 0.50f, TapPixels = 24f;

        class Item
        {
            public RectTransform rect;
            public bool placed;
        }

        MinigameShell shell;
        readonly List<Item> items = new List<Item>();
        TextMeshProUGUI zoneLabel;
        Vector2 area, grip, pressedAt;
        Item held;

        public int Placed { get; private set; }
        public int Count => items.Count;

        public void Init(MinigameShell shell)
        {
            this.shell = shell;
            area = shell.Area.rect.size;
            var count = Mathf.Clamp(shell.Setting("items", 5), 1, Names.Length);

            var zone = Art.Picture("DropZone", shell.Area, "BARRICADE_DOOR_DROP_ZONE", -0.02f, ZoneBottom - 0.02f, 1.02f, 1.02f);
            zone.preserveAspect = false;
            zoneLabel = Ui.Heading("ZoneText", zone.transform, "", 44, 0.1f, 0.82f, 0.9f, 0.94f, Ui.Accent);

            // The pad sits under the items and takes every touch; the items themselves ignore touches.
            var pad = PointerPad.Cover(shell.Area);
            pad.Down = Press;
            pad.Drag = Move;
            pad.Up = Release;

            // Items start scattered over the lower part, in three loose columns.
            var random = new System.Random(shell.Seed);
            var rows = (count + 2) / 3;
            var size = Vector2.one * Mathf.Min(area.x * 0.32f, area.y * ZoneBottom / rows);
            for (var i = 0; i < count; i++)
            {
                var rect = Art.Sized("Item_" + Names[i], shell.Area, "BARRICADE_" + Names[i].ToUpperInvariant(), 0f, 0f, size).rectTransform;
                rect.anchoredPosition = new Vector2(
                    area.x * (0.17f + 0.33f * (i % 3)) + (float)(random.NextDouble() - 0.5) * area.x * 0.04f,
                    area.y * ZoneBottom * (i / 3 + 0.5f) / rows + (float)(random.NextDouble() - 0.5) * area.y * 0.03f);
                items.Add(new Item { rect = rect });
            }
            Redraw();
        }

        public void Tick(float seconds) { }

        public MinigameResult TimeUp() => new MinigameResult(false, 0);

        /// <summary>Sends the next loose item to the zone, as a tap on it would.</summary>
        public void PlaceNext()
        {
            var item = items.Find(i => !i.placed);
            if (item != null) Place(item);
        }

        void Press(Vector2 point)
        {
            held = null;
            pressedAt = point;
            for (var i = items.Count - 1; i >= 0 && held == null; i--)
            {
                var rect = items[i].rect;
                var offset = point - rect.anchoredPosition;
                if (!items[i].placed && Mathf.Abs(offset.x) <= rect.sizeDelta.x / 2f && Mathf.Abs(offset.y) <= rect.sizeDelta.y / 2f)
                {
                    held = items[i];
                    grip = offset;
                    rect.SetAsLastSibling();
                }
            }
        }

        void Move(Vector2 point)
        {
            if (held == null || shell.IsOver) return;
            var position = point - grip;
            held.rect.anchoredPosition = new Vector2(Mathf.Clamp(position.x, 0f, area.x), Mathf.Clamp(position.y, 0f, area.y));
        }

        void Release(Vector2 point)
        {
            if (held == null || shell.IsOver) return;
            var tapped = (point - pressedAt).magnitude < TapPixels;
            if (tapped || held.rect.anchoredPosition.y >= area.y * ZoneBottom) Place(held);
            held = null;
        }

        void Place(Item item)
        {
            if (item.placed || shell.IsOver) return;
            item.placed = true;

            // Placed items pile up against the door, in two rows of four.
            var slot = Placed++;
            item.rect.sizeDelta = Vector2.one * area.x * 0.27f;
            item.rect.anchoredPosition = new Vector2(area.x * (0.17f + 0.22f * (slot % 4)), area.y * (ZoneBottom + 0.13f + 0.17f * (slot / 4)));
            Fx.Pop(item.rect);
            Feedback.Hit();
            Redraw();

            if (Placed == items.Count) shell.Finish(new MinigameResult(true, 1));
        }

        void Redraw() => zoneLabel.text = "DRAG HERE   " + Placed + " / " + items.Count;
    }
}
