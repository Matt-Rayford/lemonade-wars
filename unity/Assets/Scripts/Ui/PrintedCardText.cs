using System.Collections.Generic;

namespace LemonadeWars.Unity
{
    /// <summary>
    /// A card's searchable words paired with where each is printed on its art: the boxes
    /// <see cref="PrintedWordFinder"/> sees, matched in reading order to the card data's text.
    /// </summary>
    public sealed class PrintedCardText
    {
        public readonly struct Word
        {
            public readonly string Text;
            public readonly PrintedWordFinder.Box Box;
            /// <summary>Set in the display face, not the rules text's.</summary>
            public readonly bool IsTitle;

            public Word(string text, PrintedWordFinder.Box box, bool isTitle)
            {
                Text = text;
                Box = box;
                IsTitle = isTitle;
            }
        }

        public readonly List<Word> Words = new List<Word>();

        /// <param name="rgb">The card art, three bytes a pixel, rows from the top.</param>
        /// <param name="condition">Printed above the rules (a lemon card's "Play after..."); null if none.</param>
        public static PrintedCardText Read(byte[] rgb, int width, int height,
            PrintedWordFinder.ArtLayout layout, string title, string condition, string rules)
        {
            var text = new PrintedCardText();
            text.Match(Split(title), PrintedWordFinder.FindTitleWords(rgb, width, height, layout), isTitle: true);

            var lines = PrintedWordFinder.FindPanelLines(rgb, width, height, layout);
            int firstRulesLine = lines.FindIndex(line => line.Kind == PrintedWordFinder.InkKind.White);
            if (firstRulesLine < 0)
            {
                return text;
            }
            // Whatever is printed above the rules is the condition, in yellow or grey by card; on a
            // card with no condition in its data, it is the start of the rules (Timeout's pink lead-in).
            bool hasCondition = !string.IsNullOrWhiteSpace(condition);
            int rulesStart = hasCondition ? firstRulesLine : 0;
            if (hasCondition)
            {
                text.Match(Split(condition), WordsOf(lines, 0, firstRulesLine), isTitle: false);
            }
            int rulesEnd = firstRulesLine;
            while (rulesEnd < lines.Count && lines[rulesEnd].Kind == PrintedWordFinder.InkKind.White)
            {
                rulesEnd++;
            }
            text.Match(Split(rules), WordsOf(lines, rulesStart, rulesEnd), isTitle: false);
            return text;
        }

        /// <summary>
        /// The slice of a word's box printing its letters [start, start + length): placed by the
        /// letters' widths in a similar font, then each edge moved to the nearest gap the art leaves
        /// between letters, so the slice lands on the printed glyphs.
        /// </summary>
        /// <param name="advanceOf">A letter's width, in any unit.</param>
        public static PrintedWordFinder.Box LettersOf(Word word, int start, int length,
            System.Func<char, float> advanceOf)
        {
            var box = word.Box;
            float before = 0f, through = 0f, total = 0f;
            for (int index = 0; index < word.Text.Length; index++)
            {
                float advance = System.Math.Max(0.01f, advanceOf(word.Text[index]));
                total += advance;
                if (index < start)
                {
                    before += advance;
                }
                if (index < start + length)
                {
                    through += advance;
                }
            }
            float estimatedLeft = box.Left + box.Width * before / total;
            float estimatedRight = box.Left + box.Width * through / total;
            float left = start == 0 ? box.Left : NearestCut(box, estimatedLeft);
            float right = start + length >= word.Text.Length ? box.Right : NearestCut(box, estimatedRight);
            if (right <= left)
            {
                left = estimatedLeft; // the letters touch: no gap to snap to
                right = estimatedRight;
            }
            return new PrintedWordFinder.Box(left, box.Top, right, box.Bottom, null);
        }

        private static float NearestCut(PrintedWordFinder.Box box, float x)
        {
            float nearest = System.Math.Abs(x - box.Left) < System.Math.Abs(x - box.Right) ? box.Left : box.Right;
            foreach (float gap in box.LetterGaps)
            {
                if (System.Math.Abs(x - gap) < System.Math.Abs(x - nearest))
                {
                    nearest = gap;
                }
            }
            return nearest;
        }

        private static string[] Split(string text) =>
            (text ?? "").Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);

        private static List<PrintedWordFinder.Box> WordsOf(List<PrintedWordFinder.Line> lines, int start, int end)
        {
            var boxes = new List<PrintedWordFinder.Box>();
            for (int index = start; index < end; index++)
            {
                boxes.AddRange(lines[index].Words);
            }
            return boxes;
        }

        /// <summary>
        /// One box per word pairs them in order. Too many boxes (a wide "ll", widely spaced capitals)
        /// are first merged at their narrowest gaps. Still unequal, each word takes the box at the same
        /// point along the text, measured in letters against printed width: off by a word at worst.
        /// </summary>
        private void Match(string[] words, List<PrintedWordFinder.Box> boxes, bool isTitle)
        {
            if (words.Length == 0 || boxes.Count == 0)
            {
                return;
            }
            while (boxes.Count > words.Length && MergeNarrowestGap(boxes))
            {
            }
            if (words.Length == boxes.Count)
            {
                for (int index = 0; index < words.Length; index++)
                {
                    Words.Add(new Word(words[index], boxes[index], isTitle));
                }
                return;
            }

            float totalLetters = 0f;
            foreach (string word in words)
            {
                totalLetters += word.Length + 1;
            }
            float totalWidth = 0f;
            foreach (var box in boxes)
            {
                totalWidth += box.Width;
            }
            float lettersBefore = 0f;
            foreach (string word in words)
            {
                float middle = (lettersBefore + word.Length / 2f) / totalLetters;
                Words.Add(new Word(word, BoxAt(boxes, middle * totalWidth), isTitle));
                lettersBefore += word.Length + 1;
            }
        }

        /// <returns>False when no two boxes share a line.</returns>
        private static bool MergeNarrowestGap(List<PrintedWordFinder.Box> boxes)
        {
            int narrowest = -1;
            float narrowestGap = float.MaxValue;
            for (int index = 0; index + 1 < boxes.Count; index++)
            {
                var left = boxes[index];
                var right = boxes[index + 1];
                bool isSameLine = left.Top == right.Top;
                if (isSameLine && right.Left - left.Right < narrowestGap)
                {
                    narrowestGap = right.Left - left.Right;
                    narrowest = index;
                }
            }
            if (narrowest < 0)
            {
                return false;
            }
            var first = boxes[narrowest];
            var second = boxes[narrowest + 1];
            var letterGaps = new List<float>(first.LetterGaps) { (first.Right + second.Left) / 2f };
            letterGaps.AddRange(second.LetterGaps);
            boxes[narrowest] = new PrintedWordFinder.Box(first.Left, first.Top, second.Right, first.Bottom, letterGaps);
            boxes.RemoveAt(narrowest + 1);
            return true;
        }

        private static PrintedWordFinder.Box BoxAt(List<PrintedWordFinder.Box> boxes, float widthAlong)
        {
            foreach (var box in boxes)
            {
                if (widthAlong < box.Width)
                {
                    return box;
                }
                widthAlong -= box.Width;
            }
            return boxes[boxes.Count - 1];
        }
    }
}
