using System.Collections.Generic;

namespace LemonadeWars.Unity
{
    /// <summary>
    /// Fills an outline-only icon (drawn as dark lines on transparency) with white inside its lines,
    /// so a tint colours the icon rather than just darkening the lines. Plain C#, testable off Unity.
    /// </summary>
    public static class OutlineIconFiller
    {
        /// <summary>Clearer than this is see-through: the outside floods through it, and the inside fills.</summary>
        private const int OpaqueMinAlpha = 128;

        /// <summary>
        /// Everything the outline walls off from the image's edge is laid over white, its soft inner
        /// edge blending into the fill; outside the lines stays as it was.
        /// </summary>
        /// <param name="rgba">Four bytes a pixel, rows in either order; filled in place.</param>
        public static void FillInside(byte[] rgba, int width, int height)
        {
            var isOutside = FloodClearFromEdges(rgba, width, height);
            for (int index = 0; index < width * height; index++)
            {
                if (isOutside[index])
                {
                    continue;
                }
                int alpha = rgba[index * 4 + 3];
                for (int channel = 0; channel < 3; channel++)
                {
                    int colour = rgba[index * 4 + channel];
                    rgba[index * 4 + channel] = (byte)((colour * alpha + 255 * (255 - alpha)) / 255);
                }
                rgba[index * 4 + 3] = 255;
            }
        }

        private static bool[] FloodClearFromEdges(byte[] rgba, int width, int height)
        {
            var isReached = new bool[width * height];
            var frontier = new Queue<int>();
            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= width || y >= height)
                {
                    return;
                }
                int index = y * width + x;
                if (isReached[index] || rgba[index * 4 + 3] >= OpaqueMinAlpha)
                {
                    return;
                }
                isReached[index] = true;
                frontier.Enqueue(index);
            }
            for (int x = 0; x < width; x++)
            {
                Visit(x, 0);
                Visit(x, height - 1);
            }
            for (int y = 0; y < height; y++)
            {
                Visit(0, y);
                Visit(width - 1, y);
            }
            while (frontier.Count > 0)
            {
                int index = frontier.Dequeue();
                int x = index % width, y = index / width;
                Visit(x + 1, y);
                Visit(x - 1, y);
                Visit(x, y + 1);
                Visit(x, y - 1);
            }
            return isReached;
        }
    }
}
