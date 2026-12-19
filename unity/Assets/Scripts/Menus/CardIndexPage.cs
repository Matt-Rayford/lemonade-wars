using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LemonadeWars.Unity
{
    /// <summary>
    /// One deck's cards, eight to a page in a 2x4 grid, sorted by kind then name (or as given, for a deck without kinds). A search over each
    /// card's title and rules text marks its hits on the art; a button per kind of card filters.
    /// A tab of the rulebook screen.
    /// </summary>
    public sealed partial class CardIndexPage
    {
        /// <summary>A kind of card in the deck: what it is sorted and filtered by.</summary>
        public readonly struct Category
        {
            public readonly string Id;
            public readonly string Label;
            /// <summary>Around the kind's mark on its cards' art, in pixels from the top-left: the
            /// filter button's glyph is lifted from here.</summary>
            public readonly RectInt IconCrop;
            public readonly BadgeGlyphExtractor.GlyphInk GlyphInk;
            /// <summary>A ready-made icon (white to tint, dark lines), used instead of lifting one off the art; or null.</summary>
            public readonly System.Func<Texture2D> Icon;
            /// <summary>The filter button's colour while selected, and while not.</summary>
            public readonly Color SelectedTint;
            public readonly Color IdleTint;

            /// <param name="selectedTint">Default: the call-to-action yellow.</param>
            /// <param name="idleTint">Default: grey.</param>
            public Category(string id, string label, RectInt iconCrop, BadgeGlyphExtractor.GlyphInk glyphInk,
                Color? selectedTint = null, Color? idleTint = null)
            {
                Id = id;
                Label = label;
                IconCrop = iconCrop;
                GlyphInk = glyphInk;
                SelectedTint = selectedTint ?? UiKit.ButtonColor;
                IdleTint = idleTint ?? DefaultIdleTint;
                Icon = null;
            }

            /// <param name="icon">White to tint, with dark lines; loaded the first time the tab shows.</param>
            public Category(string id, string label, System.Func<Texture2D> icon, Color selectedTint, Color idleTint)
            {
                Id = id;
                Label = label;
                IconCrop = new RectInt(0, 0, 1, 1);
                GlyphInk = BadgeGlyphExtractor.GlyphInk.White;
                SelectedTint = selectedTint;
                IdleTint = idleTint;
                Icon = icon;
            }
        }

        public readonly struct Entry
        {
            public readonly string Name;
            public readonly string CategoryId;
            /// <summary>Printed above the rules ("Play after..."); null if none.</summary>
            public readonly string Condition;
            public readonly string Rules;
            /// <summary>Called each time the card comes onto a page: the art should be cached.</summary>
            public readonly System.Func<Texture2D> LoadArt;
            public readonly PrintedWordFinder.ArtLayout Layout;

            public Entry(string name, string categoryId, string condition, string rules,
                System.Func<Texture2D> loadArt, PrintedWordFinder.ArtLayout layout)
            {
                Name = name;
                CategoryId = categoryId;
                Condition = condition;
                Rules = rules;
                LoadArt = loadArt;
                Layout = layout;
            }

            public string SearchText => $"{Name} {Condition} {Rules}";
        }

        public sealed class Deck
        {
            /// <summary>In sorting order.</summary>
            public readonly IReadOnlyList<Category> Categories;
            public readonly IReadOnlyList<Entry> Entries;

            public Deck(IReadOnlyList<Category> categories, IReadOnlyList<Entry> entries)
            {
                Categories = categories;
                Entries = entries;
            }
        }

        private const int GridColumns = 4;
        private const int GridRows = 2;
        private const int CardsPerPage = GridColumns * GridRows;
        private const float CardAspect = 750f / 1050f;
        private const float CardGapPx = 18f;
        private const float SideMarginPx = 40f;
        private const float SearchWidthPx = 560f;
        private const float SearchHeightPx = 48f;
        private const float ControlSizePx = 46f;
        private const float PageLabelWidthPx = 300f;
        private const float BottomInsetPx = 22f;
        private const float RowGapPx = 14f;
        private const float GridTopInsetPx = TopRowHeightPx + RowGapPx;
        private static readonly Color NoteColor = new Color(0.7f, 0.72f, 0.76f);
        private static readonly Color PageLabelColor = new Color(0.85f, 0.87f, 0.9f);

        private readonly Deck _deck;
        /// <summary>The deck in display order.</summary>
        private readonly List<Entry> _sortedEntries;
        private readonly List<Entry> _matches = new List<Entry>();
        private readonly CardPreview _preview;
        private readonly RectTransform _root;
        private TMP_InputField _search;
        private string[] _queryTerms = new string[0];
        private RectTransform _gridHost;
        private GridLayoutGroup _grid;
        private TMP_Text _pageLabel;
        /// <summary>The page buttons and label: hidden while everything fits on one page.</summary>
        private readonly List<GameObject> _pageControls = new List<GameObject>();
        private TMP_Text _noMatchesNote;
        private Vector2 _cardSizePx;
        private int _currentPage;

        /// <param name="topInsetPx">Room left above for the tabs.</param>
        public CardIndexPage(RectTransform parent, string name, Deck deck, CardPreview preview, float topInsetPx)
        {
            _deck = deck;
            _preview = preview;
            // A deck without kinds keeps the order it was given in.
            _sortedEntries = deck.Categories.Count == 0
                ? deck.Entries.ToList()
                : deck.Entries
                    .OrderBy(entry => CategoryRank(entry.CategoryId))
                    .ThenBy(entry => entry.Name, System.StringComparer.OrdinalIgnoreCase)
                    .ToList();
            _root = UiKit.CreatePanel(parent, name, Color.clear);
            _root.GetComponent<Image>().raycastTarget = false;
            UiKit.Anchor(_root, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -topInsetPx));

            BuildTopRow();
            BuildGrid();
            BuildPageControls();
            ApplySearchAndFilters();
            _root.gameObject.SetActive(false);
        }

        public bool IsTyping => _search.isFocused;

        public void SetVisible(bool isVisible)
        {
            _root.gameObject.SetActive(isVisible);
            if (_tooltip != null)
            {
                _tooltip.gameObject.SetActive(false); // its icon's hover may never end, once hidden
            }
            if (isVisible)
            {
                LoadFilterIcons();
                Canvas.ForceUpdateCanvases(); // the grid's size, to fit the cards to, before the first frame
                FitCardsToGrid();
            }
        }

        /// <summary>Turn a page, by button or arrow key; the clamped ends stay silent.</summary>
        public void Step(int delta)
        {
            int before = _currentPage;
            _currentPage = Mathf.Clamp(_currentPage + delta, 0, PageCount - 1);
            if (_currentPage == before)
            {
                return;
            }
            Sfx.Play(Sfx.PageTurn);
            RenderPage();
        }

        private int PageCount => Mathf.Max(1, Mathf.CeilToInt(_matches.Count / (float)CardsPerPage));

        private int CategoryRank(string categoryId)
        {
            for (int rank = 0; rank < _deck.Categories.Count; rank++)
            {
                if (_deck.Categories[rank].Id == categoryId)
                {
                    return rank;
                }
            }
            return _deck.Categories.Count;
        }

        // ---------------------------------------------------------- chrome

        private void BuildSearchBar(RectTransform row)
        {
            _search = UiKit.CreateInput(row, "Search cards");
            var searchSize = _search.GetComponent<LayoutElement>();
            searchSize.preferredWidth = SearchWidthPx;
            searchSize.preferredHeight = SearchHeightPx;
            UiKit.AddSearchIcon(_search);
            _search.onValueChanged.AddListener(query =>
            {
                _queryTerms = (query ?? "").Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
                ApplySearchAndFilters();
            });
        }

        private void BuildGrid()
        {
            var hostGo = new GameObject("Cards", typeof(RectTransform), typeof(GridLayoutGroup),
                typeof(RectSizeWatcher));
            hostGo.transform.SetParent(_root, false);
            _gridHost = (RectTransform)hostGo.transform;
            UiKit.Anchor(_gridHost, Vector2.zero, Vector2.one,
                new Vector2(SideMarginPx, BottomInsetPx + ControlSizePx + RowGapPx),
                new Vector2(-SideMarginPx, -GridTopInsetPx));
            _grid = hostGo.GetComponent<GridLayoutGroup>();
            _grid.spacing = new Vector2(CardGapPx, CardGapPx);
            _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _grid.constraintCount = GridColumns;
            _grid.childAlignment = TextAnchor.UpperCenter;
            hostGo.GetComponent<RectSizeWatcher>().OnResized = FitCardsToGrid;

            _noMatchesNote = UiKit.CreateText(_root, "", 20, TextAnchor.MiddleCenter, NoteColor, body: true);
            UiKit.Anchor((RectTransform)_noMatchesNote.transform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0f, -30f), new Vector2(0f, 30f));
        }

        /// <summary>"&lt;  Page 1 / 3  &gt;", centred under the grid.</summary>
        private void BuildPageControls()
        {
            float halfRowWidthPx = PageLabelWidthPx / 2f + ControlSizePx;
            AddPageButton("<", -1, new Vector2(-halfRowWidthPx, BottomInsetPx), pivotX: 0f);
            AddPageButton(">", 1, new Vector2(halfRowWidthPx, BottomInsetPx), pivotX: 1f);

            _pageLabel = UiKit.CreateText(_root, "", 20, TextAnchor.MiddleCenter, PageLabelColor, body: true);
            var labelRect = (RectTransform)_pageLabel.transform;
            labelRect.anchorMin = labelRect.anchorMax = new Vector2(0.5f, 0f);
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.anchoredPosition = new Vector2(0f, BottomInsetPx);
            labelRect.sizeDelta = new Vector2(PageLabelWidthPx, ControlSizePx);
            _pageControls.Add(_pageLabel.gameObject);
        }

        private void AddPageButton(string glyph, int delta, Vector2 position, float pivotX)
        {
            var button = UiKit.CreateButton(_root, glyph, 26, () => Step(delta), clickSound: null);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(pivotX, 0f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(ControlSizePx, ControlSizePx);
            UiKit.CenterLabel(button);
            _pageControls.Add(button.gameObject);
        }

        // ---------------------------------------------------------- search

        /// <summary>A card shows if its kind is selected, or none are, and every word typed appears in it, in any order.</summary>
        private void ApplySearchAndFilters()
        {
            _matches.Clear();
            foreach (var entry in _sortedEntries)
            {
                bool isKindShown = _selectedCategories.Count == 0 || _selectedCategories.Contains(entry.CategoryId);
                if (isKindShown && ContainsEveryTerm(entry.SearchText, _queryTerms))
                {
                    _matches.Add(entry);
                }
            }
            _currentPage = 0;
            RenderPage();
        }

        private static bool ContainsEveryTerm(string text, string[] terms)
        {
            foreach (string term in terms)
            {
                if (text.IndexOf(term, System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }
            }
            return true;
        }

        // ---------------------------------------------------------- the grid

        /// <summary>The largest card that fits two rows of four in the grid's rect.</summary>
        private void FitCardsToGrid()
        {
            var areaPx = _gridHost.rect.size;
            float heightForRowsPx = (areaPx.y - (GridRows - 1) * CardGapPx) / GridRows;
            float widthForColumnsPx = (areaPx.x - (GridColumns - 1) * CardGapPx) / GridColumns;
            float cardHeightPx = Mathf.Max(1f, Mathf.Min(heightForRowsPx, widthForColumnsPx / CardAspect));
            var cardSizePx = new Vector2(cardHeightPx * CardAspect, cardHeightPx);
            if (cardSizePx == _cardSizePx)
            {
                return;
            }
            _cardSizePx = cardSizePx;
            _grid.cellSize = cardSizePx;
            RenderPage();
        }

        private void RenderPage()
        {
            _currentPage = Mathf.Clamp(_currentPage, 0, PageCount - 1);
            UiKit.Clear(_gridHost);
            bool isLaidOut = _cardSizePx.x > 1f;
            int first = _currentPage * CardsPerPage;
            int end = isLaidOut ? Mathf.Min(_matches.Count, first + CardsPerPage) : first;
            for (int index = first; index < end; index++)
            {
                AddCard(_matches[index]);
            }

            _noMatchesNote.text = _matches.Count == 0 ? "No cards match." : "";
            string cardCount = _matches.Count == 1 ? "1 card" : $"{_matches.Count} cards";
            _pageLabel.text = $"Page {_currentPage + 1} / {PageCount}  ·  {cardCount}";
            foreach (var control in _pageControls)
            {
                control.SetActive(PageCount > 1);
            }
        }

        private void AddCard(Entry entry)
        {
            var art = entry.LoadArt();
            var image = UiKit.CreateCardImage(_gridHost, art, _cardSizePx.x, _cardSizePx.y);
            image.transform.parent.name = entry.Name;
            _preview?.Attach(image.gameObject, art);
            MarkSearchHits(entry, art, (RectTransform)image.transform);
        }
    }
}
