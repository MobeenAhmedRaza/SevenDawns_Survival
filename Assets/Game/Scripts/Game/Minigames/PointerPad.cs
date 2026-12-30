using System;
using UnityEngine;
using UnityEngine.EventSystems;
using Image = UnityEngine.UI.Image;

namespace SevenDawns
{
    /// <summary>
    /// A touch surface for minigames. Reports press, drag and release as a position in pixels
    /// from its own bottom-left corner, for a finger or the mouse alike.
    /// </summary>
    public class PointerPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public Action<Vector2> Down, Drag, Up;

        RectTransform Rect => (RectTransform)transform;

        public Vector2 Size => Rect.rect.size;

        /// <summary>Covers a rect with an invisible pad.</summary>
        public static PointerPad Cover(RectTransform parent)
        {
            var image = Ui.Panel("PointerPad", parent, Color.clear, 0f, 0f, 1f, 1f, blocksTaps: true);
            return image.gameObject.AddComponent<PointerPad>();
        }

        public void OnPointerDown(PointerEventData eventData) => Down?.Invoke(Local(eventData));

        public void OnDrag(PointerEventData eventData) => Drag?.Invoke(Local(eventData));

        public void OnPointerUp(PointerEventData eventData) => Up?.Invoke(Local(eventData));

        Vector2 Local(PointerEventData eventData)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Rect, eventData.position, eventData.pressEventCamera, out var point);
            return point - Rect.rect.min;
        }
    }
}
