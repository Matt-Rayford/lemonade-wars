using System.Collections.Generic;

namespace LemonadeWars.Unity
{
    /// <summary>
    /// Lifts the glyph out of a card's corner badge (a lemon's gear, a stand, a flag): the glyph's
    /// fill comes out white and its outline black, the badge and art around it transparent, so it can
    /// be tinted. Everything reachable from the crop's edge through bright pixels is background: the
    /// badge's dark rim walls the glyph off from it. Plain C#, so it is testable off Unity.
    /// </summary>
    public static class BadgeGlyphExtractor
    {
        public enum GlyphInk
        {
            /// <summary>White glyphs: the lemon badges, the stop sign's letters and rim.</summary>
            White,
            /// <summary>Tan and yellow glyphs: the stand, the flag.</summary>
            Warm,
        }

        /// <summary>Darker than this is outline, which walls off the badge's inside.</summary>
        private const int OutlineMaxBrightness = 95;
        private const int WhiteMinChannel = 175;
        private const int WarmMinRed = 170;
        private const int WarmMinRedOverBlue = 60;
        /// <summary>Outline thickness to keep around the fill, measured on the card art.</summary>
        private const int OutlineReachPx = 5;
        /// <summary>Smaller patches of fill are highlights and specks, not glyph.</summary>
        private const int MinFillPatchPx = 25;
        /// <summary>A glyph is centred in its crop; a patch centred further out than this fraction of
        /// the crop's shorter side is art showing round the badge (a sliver of plank in a corner).</summary>
        private const float MaxPatchOffCentre = 0.38f;
        private static readonly byte[] OutlineColor = { 24, 18, 44 };

        /// <param name="rgb">The card, three bytes a pixel, rows from the top.</param>
        /// <returns>The crop as RGBA, rows from the top.</returns>
        public static byte[] Extract(byte[] rgb, int width, int cropLeft, int cropTop, int cropWidth,
            int cropHeight, GlyphInk ink)
        {
            int count = cropWidth * cropHeight;
            var brightness = new int[count];
            var isFill = new bool[count];
            for (int y = 0; y < cropHeight; y++)
            {
                for (int x = 0; x < cropWidth; x++)
                {
                    int source = ((cropTop + y) * width + cropLeft + x) * 3;
                    byte red = rgb[source], green = rgb[source + 1], blue = rgb[source + 2];
                    brightness[y * cropWidth + x] = System.Math.Max(red, System.Math.Max(green, blue));
                    isFill[y * cropWidth + x] = IsGlyphInk(red, green, blue, ink);
                }
            }

            var isBackground = FloodFromEdges(brightness, cropWidth, cropHeight);
            for (int index = 0; index < count; index++)
            {
                isFill[index] &= !isBackground[index];
            }
            DropStrayPatches(isFill, cropWidth, cropHeight);
            var isOutline = OutlineAround(isFill, brightness, cropWidth, cropHeight);

            var rgba = new byte[count * 4];
            for (int index = 0; index < count; index++)
            {
                if (isFill[index])
                {
                    rgba[index * 4] = rgba[index * 4 + 1] = rgba[index * 4 + 2] = rgba[index * 4 + 3] = 255;
                }
                else if (isOutline[index])
                {
                    rgba[index * 4] = OutlineColor[0];
                    rgba[index * 4 + 1] = OutlineColor[1];
                    rgba[index * 4 + 2] = OutlineColor[2];
                    rgba[index * 4 + 3] = 255;
                }
            }
            return rgba;
        }

        private static bool IsGlyphInk(byte red, byte green, byte blue, GlyphInk ink) =>
            ink == GlyphInk.White
                ? System.Math.Min(red, System.Math.Min(green, blue)) >= WhiteMinChannel
                : red >= WarmMinRed && red - blue >= WarmMinRedOverBlue;

        private static bool[] FloodFromEdges(int[] brightness, int width, int height)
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
                if (isReached[index] || brightness[index] <= OutlineMaxBrightness)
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

        private static void DropStrayPatches(bool[] isFill, int width, int height)
        {
            float maxOffCentrePx = MaxPatchOffCentre * System.Math.Min(width, height);
            var isSeen = new bool[isFill.Length];
            var patch = new List<int>();
            for (int start = 0; start < isFill.Length; start++)
            {
                if (!isFill[start] || isSeen[start])
                {
                    continue;
                }
                patch.Clear();
                patch.Add(start);
                isSeen[start] = true;
                long sumX = 0, sumY = 0;
                for (int next = 0; next < patch.Count; next++)
                {
                    int x = patch[next] % width, y = patch[next] / width;
                    sumX += x;
                    sumY += y;
                    foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                    {
                        int neighbour = ny * width + nx;
                        if (nx >= 0 && ny >= 0 && nx < width && ny < height && isFill[neighbour] && !isSeen[neighbour])
                        {
                            isSeen[neighbour] = true;
                            patch.Add(neighbour);
                        }
                    }
                }
                float offCentreX = sumX / (float)patch.Count - width / 2f;
                float offCentreY = sumY / (float)patch.Count - height / 2f;
                bool isOffCentre = offCentreX * offCentreX + offCentreY * offCentreY > maxOffCentrePx * maxOffCentrePx;
                if (patch.Count < MinFillPatchPx || isOffCentre)
                {
                    foreach (int index in patch)
                    {
                        isFill[index] = false;
                    }
                }
            }
        }

        /// <summary>The dark pixels hugging the fill: the glyph's own outline, not the badge's rim beyond it.</summary>
        private static bool[] OutlineAround(bool[] isFill, int[] brightness, int width, int height)
        {
            var isOutline = new bool[isFill.Length];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    if (!isFill[index] && brightness[index] <= OutlineMaxBrightness + 30 &&
                        HasFillWithin(isFill, width, height, x, y))
                    {
                        isOutline[index] = true;
                    }
                }
            }
            return isOutline;
        }

        private static bool HasFillWithin(bool[] isFill, int width, int height, int x, int y)
        {
            for (int dy = -OutlineReachPx; dy <= OutlineReachPx; dy++)
            {
                for (int dx = -OutlineReachPx; dx <= OutlineReachPx; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < width && ny < height && dx * dx + dy * dy <= OutlineReachPx * OutlineReachPx &&
                        isFill[ny * width + nx])
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
