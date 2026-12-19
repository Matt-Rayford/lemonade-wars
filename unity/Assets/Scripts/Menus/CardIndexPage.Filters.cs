using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LemonadeWars.Unity
{
    // A button per kind of card, right of the search bar: the mark its cards print in their corner,
    // lifted off the art, named in a tooltip. Its kind's bright colour while selected (yellow by
    // default), a dim one otherwise (grey). Selecting kinds
    // narrows the grid to them; with none selected, every card shows.
    public sealed partial class CardIndexPage
    {
        private const float TopRowHeightPx = 48f;
        private const float FilterGapPx = 14f;
        private const float FilterIconHeightPx = 46f;
        private static readonly Color DefaultIdleTint = new Color(0.55f, 0.57f, 0.62f);
        /// <summary>How far toward white a hovered button lightens.</summary>
        private const float FilterHoverLighten = 0.3f;
        private const int TooltipFontSize = 16;
        private static readonly Vector2 TooltipPaddingPx = new Vector2(12f, 6f);
        private const float TooltipGapPx = 6f;
        private static readonly Color TooltipColor = new Color(0.09f, 0.11f, 0.15f, 0.95f);

        private readonly HashSet<string> _selectedCategories = new HashSet<string>();
        private RectTransform _tooltip;
        private TMP_Text _tooltipText;
        /// <summary>Filled the first time the tab shows: card art loads from disk, and the game is still starting.</summary>
        private readonly List<(RawImage Icon, LayoutElement Size, Category Category)> _unloadedIcons =
            new List<(RawImage, LayoutElement, Category)>();
        /// <summary>Repaints each filter button for its kind's shown or hidden state.</summary>
        private readonly List<System.Action> _filterStateRefreshers = new List<System.Action>();

        /// <summary>The search bar with the filter buttons to its right, centred as one row.</summary>
        private void BuildTopRow()
        {
            var rowGo = new GameObject("SearchAndFilters", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(_root, false);
            var row = (RectTransform)rowGo.transform;
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = Vector2.zero;
            row.sizeDelta = new Vector2(0f, TopRowHeightPx);
            var layout = rowGo.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = FilterGapPx;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childControlWidth = true;
            layout.childControlHeight = true;

            BuildSearchBar(row);
            if (_deck.Categories.Count == 0)
            {
                return;
            }
            // An empty slot: the search stands two gaps clear of the buttons, which sit one apart.
            new GameObject("Gap", typeof(RectTransform), typeof(LayoutElement)).transform.SetParent(row, false);
            foreach (var category in _deck.Categories)
            {
                AddFilterButton(row, category);
            }
        }

        private void AddFilterButton(RectTransform row, Category category)
        {
            var iconGo = new GameObject(category.Label, typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
            iconGo.transform.SetParent(row, false);
            var icon = iconGo.GetComponent<RawImage>();
            icon.color = Color.clear; // until its glyph is lifted off the art
            var iconSize = iconGo.GetComponent<LayoutElement>();
            iconSize.preferredHeight = FilterIconHeightPx;
            iconSize.preferredWidth = FilterIconHeightPx * category.IconCrop.width / category.IconCrop.height;
            _unloadedIcons.Add((icon, iconSize, category));

            bool isHovered = false;
            void ShowState()
            {
                if (icon.texture == null)
                {
                    return;
                }
                var tint = _selectedCategories.Contains(category.Id) ? category.SelectedTint : category.IdleTint;
                icon.color = isHovered ? Color.Lerp(tint, Color.white, FilterHoverLighten) : tint;
            }
            _filterStateRefreshers.Add(ShowState);
            var iconRect = (RectTransform)iconGo.transform;
            UiKit.AddHover(iconGo,
                () =>
                {
                    isHovered = true;
                    ShowState();
                    ShowTooltip(iconRect, category.Label);
                },
                () =>
                {
                    isHovered = false;
                    ShowState();
                    _tooltip.gameObject.SetActive(false);
                });
            UiKit.AddClick(iconGo, () =>
            {
                Sfx.Play(Sfx.ButtonClick);
                if (!_selectedCategories.Remove(category.Id))
                {
                    _selectedCategories.Add(category.Id);
                }
                ShowState();
                ApplySearchAndFilters();
            });
        }

        /// <summary>The kind's name in a small dark tag just under its button, above everything else on the page.</summary>
        private void ShowTooltip(RectTransform icon, string label)
        {
            if (_tooltip == null)
            {
                _tooltip = UiKit.CreatePanel(_root, "Tooltip", TooltipColor);
                var background = _tooltip.GetComponent<Image>();
                background.sprite = UiSprites.RoundedRect;
                background.type = Image.Type.Sliced;
                background.raycastTarget = false; // under the pointer, it would steal the hover that shows it
                _tooltip.anchorMin = _tooltip.anchorMax = new Vector2(0.5f, 0.5f);
                _tooltip.pivot = new Vector2(0.5f, 1f);
                _tooltipText = UiKit.CreateText(_tooltip, "", TooltipFontSize, TextAnchor.MiddleCenter,
                    Color.white, body: true);
                _tooltipText.raycastTarget = false;
                _tooltipText.textWrappingMode = TextWrappingModes.NoWrap;
                UiKit.Anchor((RectTransform)_tooltipText.transform, Vector2.zero, Vector2.one);
            }
            _tooltipText.text = label;
            _tooltip.sizeDelta = _tooltipText.GetPreferredValues(label) + 2f * TooltipPaddingPx;
            _tooltip.position = icon.TransformPoint(new Vector3(icon.rect.center.x, icon.rect.yMin, 0f));
            _tooltip.anchoredPosition -= new Vector2(0f, TooltipGapPx);
            _tooltip.SetAsLastSibling(); // the grid is built after the buttons and would cover it
            _tooltip.gameObject.SetActive(true);
        }

        /// <summary>Each kind's icon: its ready-made one, or the glyph lifted off the art of its first card.
        /// Either way, white fill to tint and dark lines.</summary>
        private void LoadFilterIcons()
        {
            foreach (var (icon, size, category) in _unloadedIcons)
            {
                if (category.Icon != null)
                {
                    icon.texture = category.Icon();
                }
                else
                {
                    var firstOfKind = _sortedEntries.Find(entry => entry.CategoryId == category.Id);
                    var art = firstOfKind.LoadArt?.Invoke();
                    icon.texture = art == null ? null : LiftGlyph(art, category);
                }
                if (icon.texture != null)
                {
                    size.preferredWidth = FilterIconHeightPx * icon.texture.width / icon.texture.height;
                }
            }
            _unloadedIcons.Clear();
            foreach (var showState in _filterStateRefreshers)
            {
                showState();
            }
        }

        private static Texture2D LiftGlyph(Texture2D art, Category category)
        {
            var rgb = ReadRgbFromTop(art);
            if (rgb == null)
            {
                return null;
            }
            var crop = category.IconCrop;
            var rgbaFromTop = BadgeGlyphExtractor.Extract(rgb, art.width, crop.x, crop.y, crop.width, crop.height,
                category.GlyphInk);
            // Rows back to Unity's bottom-up order.
            var pixels = new Color32[crop.width * crop.height];
            for (int row = 0; row < crop.height; row++)
            {
                for (int x = 0; x < crop.width; x++)
                {
                    int source = (row * crop.width + x) * 4;
                    pixels[(crop.height - 1 - row) * crop.width + x] = new Color32(rgbaFromTop[source],
                        rgbaFromTop[source + 1], rgbaFromTop[source + 2], rgbaFromTop[source + 3]);
                }
            }
            // Mipmapped: the glyph shows at a third of its size, and would shimmer without.
            var glyph = new Texture2D(crop.width, crop.height, TextureFormat.RGBA32, true);
            glyph.SetPixels32(pixels);
            glyph.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            glyph.filterMode = FilterMode.Trilinear;
            glyph.wrapMode = TextureWrapMode.Clamp;
            return glyph;
        }
    }
}
