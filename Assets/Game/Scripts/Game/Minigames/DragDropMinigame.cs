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

        const float ZoneBottom = 0.70f, TapPixels = 24f;

        class Item
        {
            public RectTransform rect;
            public Image image;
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

            var zone = Ui.Panel("DropZone", shell.Area, Ui.Shade, 0f, ZoneBottom, 1f, 1f).rectTransform;
            zoneLabel = Ui.Label("ZoneText", zone, "", 44, 0.05f, 0.72f, 0.95f, 0.98f, Ui.Accent);
            zoneLabel.fontStyle = FontStyles.Bold;

            // The pad sits under the items and takes every touch; the items themselves ignore touches.
            var pad = PointerPad.Cover(shell.Area);
            pad.Down = Press;
            pad.Drag = Move;
            pad.Up = Release;

            // Items start scattered over the lower part, in three loose columns.
            var random = new System.Random(shell.Seed);
            var size = new Vector2(area.x * 0.28f, area.y * 0.13f);
            var rows = (count + 2) / 3;
            for (var i = 0; i < count; i++)
            {
                var image = Ui.Panel("Item_" + Names[i], shell.Area, Ui.Placeholder(Names[i], 0.55f, 0.6f), 0f, 0f, 0f, 0f);
                var rect = image.rectTransform;
                rect.sizeDelta = size;
                rect.anchoredPosition = new Vector2(
                    area.x * (0.18f + 0.32f * (i % 3)) + (float)(random.NextDouble() - 0.5) * area.x * 0.04f,
                    area.y * (0.10f + 0.5f * (i / 3) / Mathf.Max(1, rows)) + (float)(random.NextDouble() - 0.5) * area.y * 0.03f);
                Ui.Label("Name", rect, Names[i], 36, 0.05f, 0.05f, 0.95f, 0.95f).fontStyle = FontStyles.Bold;
                items.Add(new Item { rect = rect, image = image });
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

            // Placed items line up along the bottom of the zone, in two rows of four.
            var slot = Placed++;
            item.rect.sizeDelta = new Vector2(area.x * 0.23f, area.y * 0.08f);
            item.rect.anchoredPosition = new Vector2(area.x * (0.125f + 0.25f * (slot % 4)), area.y * (ZoneBottom + 0.05f + 0.09f * (slot / 4)));
            item.image.color = Ui.Good;
            Feedback.Hit();
            Redraw();

            if (Placed == items.Count) shell.Finish(new MinigameResult(true, 1));
        }

        void Redraw() => zoneLabel.text = "DRAG HERE   " + Placed + " / " + items.Count;
    }
}
