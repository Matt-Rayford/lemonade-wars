using UnityEngine;

namespace LemonadeWars.Unity
{
    /// <summary>
    /// Holds a horizontal rule to whole screen pixels. A layout puts its slot at any fraction of
    /// a pixel, and the canvas scale turns its thickness into another: two rules of the same size
    /// would then cover a different number of pixel rows, and read as two thicknesses.
    /// On a screen-space overlay canvas, where world units are screen pixels.
    /// </summary>
    public sealed class PixelSnappedRule : MonoBehaviour
    {
        /// <summary>The line drawn inside this slot, hung from the slot's bottom edge.</summary>
        public RectTransform Line;
        /// <summary>In canvas units; rounded down to whole screen pixels, never below one.</summary>
        public float Thickness;

        private RectTransform _slot;
        private Canvas _canvas;

        private void Awake()
        {
            _slot = (RectTransform)transform;
        }

        private void LateUpdate()
        {
            if (_canvas == null)
            {
                _canvas = GetComponentInParent<Canvas>();
            }
            if (_canvas == null || Line == null)
            {
                return;
            }
            float pixelsPerUnit = _canvas.scaleFactor;
            float slotBottomPx = _slot.TransformPoint(new Vector3(0f, _slot.rect.yMin, 0f)).y;
            float nudgeToPixelGrid = (Mathf.Round(slotBottomPx) - slotBottomPx) / pixelsPerUnit;
            float wholePixelThickness = Mathf.Max(1f, Mathf.Floor(Thickness * pixelsPerUnit)) / pixelsPerUnit;

            var position = new Vector2(0f, nudgeToPixelGrid);
            var size = new Vector2(0f, wholePixelThickness);
            if (Line.anchoredPosition != position || Line.sizeDelta != size)
            {
                Line.anchoredPosition = position;
                Line.sizeDelta = size;
            }
        }
    }
}
