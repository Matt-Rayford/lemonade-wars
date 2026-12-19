using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LemonadeWars.Unity
{
    // Search hits marked on the cards: just the letters matching what the player typed wear a
    // yellow wash, the way the rulebook marks its pages.
    public sealed partial class CardIndexPage
    {
        private const float MarkPaddingFraction = 0.003f;
        private static readonly Color MarkColor = new Color(0.98f, 0.83f, 0.10f, 0.45f);

        /// <summary>Where each card's words are printed, by card name: read from its pixels the first time it shows a hit.</summary>
        private readonly Dictionary<string, PrintedCardText> _printedTextByName = new Dictionary<string, PrintedCardText>();
        private readonly Dictionary<(TMP_FontAsset, char), float> _advanceByLetter = new Dictionary<(TMP_FontAsset, char), float>();

        private void MarkSearchHits(Entry entry, Texture2D art, RectTransform card)
        {
            if (_queryTerms.Length == 0 || art == null)
            {
                return;
            }
            foreach (var word in PrintedTextOf(entry, art).Words)
            {
                var font = word.IsTitle ? UiKit.TitleFont : UiKit.BodyFont;
                foreach (string term in _queryTerms)
                {
                    for (int at = word.Text.IndexOf(term, System.StringComparison.OrdinalIgnoreCase);
                         at >= 0;
                         at = word.Text.IndexOf(term, at + term.Length, System.StringComparison.OrdinalIgnoreCase))
                    {
                        AddMark(card, PrintedCardText.LettersOf(word, at, term.Length, letter => AdvanceOf(font, letter)));
                    }
                }
            }
        }

        /// <summary>How far a letter moves the pen, in the font's units; any constant without the font.</summary>
        private float AdvanceOf(TMP_FontAsset font, char letter)
        {
            if (_advanceByLetter.TryGetValue((font, letter), out float advance))
            {
                return advance;
            }
            advance = 1f;
            if (font != null && font.HasCharacter(letter, false, true) &&
                font.characterLookupTable.TryGetValue(letter, out var character))
            {
                advance = character.glyph.metrics.horizontalAdvance;
            }
            _advanceByLetter[(font, letter)] = advance;
            return advance;
        }

        private PrintedCardText PrintedTextOf(Entry entry, Texture2D art)
        {
            if (!_printedTextByName.TryGetValue(entry.Name, out var text))
            {
                var rgb = ReadRgbFromTop(art);
                text = rgb == null
                    ? new PrintedCardText()
                    : PrintedCardText.Read(rgb, art.width, art.height, entry.Layout, entry.Name, entry.Condition,
                        entry.Rules);
                _printedTextByName[entry.Name] = text;
            }
            return text;
        }

        /// <summary>The art as three bytes a pixel, rows from the top as the finders read it (Unity's run up).</summary>
        /// <returns>Null if the texture's pixels cannot be read back.</returns>
        private static byte[] ReadRgbFromTop(Texture2D art)
        {
            if (!art.isReadable)
            {
                return null;
            }
            var pixels = art.GetPixels32();
            int width = art.width;
            int height = art.height;
            var rgb = new byte[width * height * 3];
            for (int row = 0; row < height; row++)
            {
                int source = (height - 1 - row) * width;
                int target = row * width * 3;
                for (int x = 0; x < width; x++)
                {
                    var pixel = pixels[source + x];
                    rgb[target++] = pixel.r;
                    rgb[target++] = pixel.g;
                    rgb[target++] = pixel.b;
                }
            }
            return rgb;
        }

        private static void AddMark(RectTransform card, PrintedWordFinder.Box box)
        {
            var markGo = new GameObject("SearchHit", typeof(RectTransform), typeof(Image));
            markGo.transform.SetParent(card, false);
            var mark = (RectTransform)markGo.transform;
            // Box fractions run down from the top; anchors run up from the bottom.
            mark.anchorMin = new Vector2(box.Left - MarkPaddingFraction, 1f - box.Bottom - MarkPaddingFraction);
            mark.anchorMax = new Vector2(box.Right + MarkPaddingFraction, 1f - box.Top + MarkPaddingFraction);
            mark.offsetMin = mark.offsetMax = Vector2.zero;
            var image = markGo.GetComponent<Image>();
            image.color = MarkColor;
            image.raycastTarget = false; // the card beneath keeps its hover preview
        }
    }
}
