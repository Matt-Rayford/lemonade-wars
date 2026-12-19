using System.Collections.Generic;

namespace LemonadeWars.Unity
{
    /// <summary>
    /// Finds where words are printed on a card's art, so search hits can be marked on it: the card
    /// images carry no text layer. Text lines are bands of rows holding ink; words are runs of inked
    /// columns split by gaps wider than a letter's. Plain C#, so it is testable off Unity.
    /// The thresholds are measured on the 750x1050 card art.
    /// </summary>
    public static class PrintedWordFinder
    {
        public enum InkKind
        {
            /// <summary>The rules text.</summary>
            White,
            /// <summary>A play condition, in capitals above the rules.</summary>
            Yellow,
            /// <summary>The italic flavour line, and anything else in a muted colour.</summary>
            Grey,
        }

        /// <summary>Fractions of the card, measured from its top-left.</summary>
        public readonly struct Box
        {
            public readonly float Left;
            public readonly float Top;
            public readonly float Right;
            public readonly float Bottom;
            /// <summary>The middle of each blank run between letters, left to right: where a run of
            /// letters can be cut. Letters that touch leave none.</summary>
            public readonly IReadOnlyList<float> LetterGaps;

            public Box(float left, float top, float right, float bottom, IReadOnlyList<float> letterGaps)
            {
                Left = left;
                Top = top;
                Right = right;
                Bottom = bottom;
                LetterGaps = letterGaps ?? new float[0];
            }

            public float Width => Right - Left;
        }

        /// <summary>Where a card design puts its title banner and its rules panel, as fractions of its height.</summary>
        public readonly struct ArtLayout
        {
            /// <summary>Lemonade and Black Market cards.</summary>
            public static readonly ArtLayout Standard = new ArtLayout(0.585f, 0.68f, 0.70f);
            /// <summary>Timeout, Whiniest Baby, Spoiled Rotten: a taller panel, the banner raised to make room.</summary>
            public static readonly ArtLayout Timeout = new ArtLayout(0.525f, 0.615f, 0.645f);
            /// <summary>Stands, Turf and Bragging Rights: tall art, the banner low over a one-line tagline.</summary>
            public static readonly ArtLayout TallArt = new ArtLayout(0.705f, 0.795f, 0.815f);

            public readonly float BannerTop;
            public readonly float BannerBottom;
            public readonly float PanelTop;

            public ArtLayout(float bannerTop, float bannerBottom, float panelTop)
            {
                BannerTop = bannerTop;
                BannerBottom = bannerBottom;
                PanelTop = panelTop;
            }
        }

        public sealed class Line
        {
            public InkKind Kind;
            public readonly List<Box> Words = new List<Box>();
        }

        private const float TextLeft = 0.10f;
        private const float TextRight = 0.90f;
        private const float PanelBottom = 0.945f;

        /// <summary>Text glyphs stand well clear of the panel's near-black.</summary>
        private const int BodyInkMinBrightness = 105;
        /// <summary>Only a glyph's solid core, not its anti-aliased rim, says what colour the line is.</summary>
        private const int GlyphCoreMinBrightness = 170;
        private const int WhiteInkMinBrightness = 200;
        /// <summary>Other lines have no white at all; a rules line keeps a fair share of white cores
        /// even beside a big inline icon (a green square outweighs "First to 6+").</summary>
        private const float WhiteShareOfWhiteLine = 0.15f;
        /// <summary>The title's dark outline, against a white or yellow banner.</summary>
        private const int TitleInkMaxBrightness = 80;
        /// <summary>A title column needs this many inked pixels to count: banner texture is speckled.</summary>
        private const int TitleColumnMinInk = 3;
        /// <summary>Shorter bands are specks, not lines of text.</summary>
        private const int MinLineHeightPx = 8;
        /// <summary>Blank columns this many line-heights wide part two words of rules text: measured,
        /// letters sit at most ~0.16 apart and words at least ~0.25.</summary>
        private const float RulesWordGapPerLineHeight = 0.21f;
        private const int MinRulesWordGapPx = 3;
        /// <summary>The tallest line of plain rules text. An inline icon stands taller, and must not
        /// widen the gap that parts words.</summary>
        private const int MaxTextLineHeightPx = 40;
        /// <summary>Title letters touch through their outline; its words sit ~9px apart.</summary>
        private const int TitleWordGapPx = 5;

        /// <param name="rgb">The card, three bytes a pixel, rows from the top.</param>
        public static List<Line> FindPanelLines(byte[] rgb, int width, int height, ArtLayout layout)
        {
            var region = new Region(width, height, TextLeft, layout.PanelTop, TextRight, PanelBottom);
            bool IsInk(int x, int y) => Brightness(rgb, width, x, y) >= BodyInkMinBrightness;
            var lines = new List<Line>();
            foreach (var (top, bottom) in FindLineBands(region, IsInk, 1))
            {
                var line = new Line { Kind = ClassifyInk(rgb, width, region, top, bottom) };
                int textHeightPx = System.Math.Min(bottom - top, MaxTextLineHeightPx);
                int wordGapPx = System.Math.Max(MinRulesWordGapPx,
                    (int)System.Math.Ceiling(textHeightPx * RulesWordGapPerLineHeight));
                AddWords(line.Words, region, top, bottom, IsInk, 1, wordGapPx, width, height);
                lines.Add(line);
            }
            return lines;
        }

        /// <summary>The title's words, read off the dark outline that every title letter wears.</summary>
        public static List<Box> FindTitleWords(byte[] rgb, int width, int height, ArtLayout layout)
        {
            var region = new Region(width, height, TextLeft, layout.BannerTop, TextRight, layout.BannerBottom);
            bool IsInk(int x, int y) => Brightness(rgb, width, x, y) <= TitleInkMaxBrightness;
            var words = new List<Box>();
            var bands = FindLineBands(region, IsInk, TitleColumnMinInk);
            if (bands.Count == 0)
            {
                return words;
            }
            // The title is one line; the tallest band, past the banner's edges and stray texture.
            var tallest = bands[0];
            foreach (var band in bands)
            {
                if (band.Bottom - band.Top > tallest.Bottom - tallest.Top)
                {
                    tallest = band;
                }
            }
            AddWords(words, region, tallest.Top, tallest.Bottom, IsInk, TitleColumnMinInk, TitleWordGapPx,
                width, height);
            return words;
        }

        private readonly struct Region
        {
            public readonly int Left;
            public readonly int Top;
            public readonly int Right;
            public readonly int Bottom;

            public Region(int width, int height, float left, float top, float right, float bottom)
            {
                Left = (int)(width * left);
                Top = (int)(height * top);
                Right = (int)(width * right);
                Bottom = (int)(height * bottom);
            }
        }

        private static int Brightness(byte[] rgb, int width, int x, int y)
        {
            int index = (y * width + x) * 3;
            return System.Math.Max(rgb[index], System.Math.Max(rgb[index + 1], rgb[index + 2]));
        }

        private static List<(int Top, int Bottom)> FindLineBands(Region region,
            System.Func<int, int, bool> isInk, int rowMinInk)
        {
            var bands = new List<(int, int)>();
            int bandTop = -1;
            for (int y = region.Top; y <= region.Bottom; y++)
            {
                bool hasInk = y < region.Bottom && CountRowInk(region, y, isInk) >= rowMinInk;
                if (hasInk && bandTop < 0)
                {
                    bandTop = y;
                }
                else if (!hasInk && bandTop >= 0)
                {
                    if (y - bandTop >= MinLineHeightPx)
                    {
                        bands.Add((bandTop, y));
                    }
                    bandTop = -1;
                }
            }
            return bands;
        }

        private static int CountRowInk(Region region, int y, System.Func<int, int, bool> isInk)
        {
            int count = 0;
            for (int x = region.Left; x < region.Right; x++)
            {
                if (isInk(x, y))
                {
                    count++;
                }
            }
            return count;
        }

        private static void AddWords(List<Box> words, Region region, int top, int bottom,
            System.Func<int, int, bool> isInk, int columnMinInk, int wordGapPx, int width, int height)
        {
            int wordLeft = -1;
            int lastInkX = -1;
            var letterGaps = new List<float>();
            for (int x = region.Left; x < region.Right; x++)
            {
                if (CountColumnInk(x, top, bottom, isInk) < columnMinInk)
                {
                    continue;
                }
                if (wordLeft < 0)
                {
                    wordLeft = x;
                }
                else if (x - lastInkX - 1 >= wordGapPx)
                {
                    words.Add(ToBox(wordLeft, top, lastInkX + 1, bottom, letterGaps, width, height));
                    wordLeft = x;
                    letterGaps = new List<float>();
                }
                else if (x - lastInkX > 1)
                {
                    letterGaps.Add((lastInkX + 1 + x) / 2f / width);
                }
                lastInkX = x;
            }
            if (wordLeft >= 0)
            {
                words.Add(ToBox(wordLeft, top, lastInkX + 1, bottom, letterGaps, width, height));
            }
        }

        private static int CountColumnInk(int x, int top, int bottom, System.Func<int, int, bool> isInk)
        {
            int count = 0;
            for (int y = top; y < bottom; y++)
            {
                if (isInk(x, y))
                {
                    count++;
                }
            }
            return count;
        }

        private static Box ToBox(int left, int top, int right, int bottom, List<float> letterGaps,
            int width, int height) =>
            new Box(left / (float)width, top / (float)height, right / (float)width, bottom / (float)height,
                letterGaps);

        /// <summary>
        /// By the line's glyph cores, counted rather than averaged: an icon printed inline with the
        /// rules (a green square, a die) must not tip a white line into another colour.
        /// </summary>
        private static InkKind ClassifyInk(byte[] rgb, int width, Region region, int top, int bottom)
        {
            int white = 0, yellow = 0, other = 0;
            for (int y = top; y < bottom; y++)
            {
                for (int x = region.Left; x < region.Right; x++)
                {
                    if (Brightness(rgb, width, x, y) < GlyphCoreMinBrightness)
                    {
                        continue;
                    }
                    int index = (y * width + x) * 3;
                    byte red = rgb[index], green = rgb[index + 1], blue = rgb[index + 2];
                    if (System.Math.Min(red, System.Math.Min(green, blue)) >= WhiteInkMinBrightness)
                    {
                        white++;
                    }
                    else if (blue * 10 < red * 6 && green * 10 > red * 6)
                    {
                        yellow++;
                    }
                    else
                    {
                        other++;
                    }
                }
            }
            int cores = white + yellow + other;
            if (cores > 0 && white >= cores * WhiteShareOfWhiteLine)
            {
                return InkKind.White;
            }
            return yellow > other ? InkKind.Yellow : InkKind.Grey;
        }
    }
}
