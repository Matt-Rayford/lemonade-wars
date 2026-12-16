using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LemonadeWars.Unity
{
    public static partial class UiKit
    {
        private const int DropdownFontSize = 18;
        private const float DropdownHeightPx = 44f;
        private const float DropdownItemHeightPx = 40f;
        private const float DropdownTextInsetPx = 14f;
        private const float DropdownListGapPx = 4f;
        private const float DropdownListPaddingPx = 4f;
        private const float DropdownTickSizePx = 10f;
        private const float ChevronSlotWidthPx = 36f;
        private const float ChevronArmLengthPx = 11f;
        private const float ChevronArmThicknessPx = 3f;
        private static readonly Color DropdownFieldColor = new Color(0.09f, 0.11f, 0.15f, 0.95f);
        private static readonly Color DropdownFieldHoverColor = new Color(0.16f, 0.19f, 0.25f, 0.95f);
        private static readonly Color DropdownListColor = new Color(0.09f, 0.11f, 0.15f, 1f);
        private static readonly Color DropdownItemHoverColor = new Color(0.58f, 0.61f, 0.67f, 0.32f);
        private static readonly Color DropdownInkColor = new Color(0.93f, 0.93f, 0.90f);

        /// <summary>A field showing the current choice; a click lists every choice below it.
        /// Subscribe to onValueChanged for the picked index, which fires only on a change.</summary>
        public static TMP_Dropdown CreateDropdown(Transform parent, IReadOnlyList<string> options,
            int initialIndex)
        {
            var go = new GameObject("Dropdown", typeof(RectTransform), typeof(Image),
                typeof(TMP_Dropdown), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().minHeight = DropdownHeightPx;
            var field = go.GetComponent<Image>();
            field.sprite = UiSprites.RoundedRect;
            field.type = Image.Type.Sliced;
            field.color = DropdownFieldColor;
            AddHover(go, () => field.color = DropdownFieldHoverColor, () => field.color = DropdownFieldColor);
            AddClick(go, () => Sfx.Play(Sfx.ButtonClick));

            CreateDropdownChevron(go.transform);
            var dropdown = go.GetComponent<TMP_Dropdown>();
            dropdown.transition = Selectable.Transition.None;
            dropdown.targetGraphic = field;
            dropdown.captionText = CreateDropdownCaption(go.transform);
            dropdown.template = CreateDropdownList(go.transform, options.Count, out var itemText);
            dropdown.itemText = itemText;
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string>(options));
            dropdown.SetValueWithoutNotify(initialIndex);
            dropdown.onValueChanged.AddListener(_ => Sfx.Play(Sfx.ButtonClick));
            return dropdown;
        }

        private static TMP_Text CreateDropdownCaption(Transform field)
        {
            var caption = CreateText(field, "", DropdownFontSize, TextAnchor.MiddleLeft, DropdownInkColor, body: true);
            caption.raycastTarget = false;
            Anchor((RectTransform)caption.transform, Vector2.zero, Vector2.one,
                new Vector2(DropdownTextInsetPx, 2), new Vector2(-ChevronSlotWidthPx, -2));
            return caption;
        }

        /// <summary>A "v" of two bars, drawn so it never depends on a font having an arrow glyph.</summary>
        private static void CreateDropdownChevron(Transform field)
        {
            var chevron = new GameObject("Chevron", typeof(RectTransform)).GetComponent<RectTransform>();
            chevron.SetParent(field, false);
            chevron.anchorMin = chevron.anchorMax = new Vector2(1f, 0.5f);
            chevron.anchoredPosition = new Vector2(-ChevronSlotWidthPx / 2f, 0f);
            chevron.sizeDelta = Vector2.zero;

            // Each arm's centre sits half its length along a 45° line from the tip, so they meet below.
            float armCentreOffsetPx = ChevronArmLengthPx * 0.5f * Mathf.Cos(45f * Mathf.Deg2Rad);
            foreach (float side in new[] { -1f, 1f })
            {
                var arm = CreatePanel(chevron, "Arm", DropdownInkColor);
                arm.GetComponent<Image>().raycastTarget = false;
                arm.sizeDelta = new Vector2(ChevronArmLengthPx, ChevronArmThicknessPx);
                arm.anchoredPosition = new Vector2(side * armCentreOffsetPx, 0f);
                arm.localRotation = Quaternion.Euler(0f, 0f, side * 45f);
            }
        }

        /// <summary>The hidden template TMP_Dropdown copies each time it opens: one item, cloned per choice.</summary>
        private static RectTransform CreateDropdownList(Transform field, int optionCount, out TMP_Text itemText)
        {
            var list = CreatePanel(field, "List", DropdownListColor);
            var listImage = list.GetComponent<Image>();
            listImage.sprite = UiSprites.RoundedRect;
            listImage.type = Image.Type.Sliced;
            list.anchorMin = new Vector2(0f, 0f);
            list.anchorMax = new Vector2(1f, 0f);
            list.pivot = new Vector2(0.5f, 1f);
            list.anchoredPosition = new Vector2(0f, -DropdownListGapPx);
            list.sizeDelta = new Vector2(0f, optionCount * DropdownItemHeightPx + 2f * DropdownListPaddingPx);

            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(list, false);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = new Vector2(0f, -DropdownListPaddingPx);
            content.sizeDelta = new Vector2(-2f * DropdownListPaddingPx, DropdownItemHeightPx);

            itemText = CreateDropdownItem(content);
            list.gameObject.SetActive(false);
            return list;
        }

        private static TMP_Text CreateDropdownItem(RectTransform content)
        {
            var item = new GameObject("Item", typeof(RectTransform), typeof(Toggle)).GetComponent<RectTransform>();
            item.SetParent(content, false);
            Anchor(item, Vector2.zero, Vector2.one);

            var highlight = CreatePanel(item, "Highlight", Color.white);
            var highlightImage = highlight.GetComponent<Image>();
            highlightImage.sprite = UiSprites.RoundedRect;
            highlightImage.type = Image.Type.Sliced;
            Anchor(highlight, Vector2.zero, Vector2.one);

            var tick = CreatePanel(item, "Tick", ButtonColor);
            var tickImage = tick.GetComponent<Image>();
            tickImage.sprite = UiSprites.RoundedRect;
            tickImage.type = Image.Type.Sliced;
            tickImage.pixelsPerUnitMultiplier = 4f; // a small mark wants a small corner
            tickImage.raycastTarget = false;
            tick.anchorMin = tick.anchorMax = new Vector2(0f, 0.5f);
            tick.anchoredPosition = new Vector2(DropdownTextInsetPx + DropdownTickSizePx / 2f, 0f);
            tick.sizeDelta = new Vector2(DropdownTickSizePx, DropdownTickSizePx);

            var label = CreateText(item, "", DropdownFontSize, TextAnchor.MiddleLeft, DropdownInkColor, body: true);
            label.raycastTarget = false;
            Anchor((RectTransform)label.transform, Vector2.zero, Vector2.one,
                new Vector2(2f * DropdownTextInsetPx + DropdownTickSizePx, 2), new Vector2(-DropdownTextInsetPx, -2));

            var toggle = item.GetComponent<Toggle>();
            toggle.targetGraphic = highlightImage;
            toggle.graphic = tickImage;
            toggle.transition = Selectable.Transition.ColorTint;
            var tints = toggle.colors;
            tints.normalColor = Color.clear;
            tints.highlightedColor = DropdownItemHoverColor;
            tints.pressedColor = DropdownItemHoverColor;
            // The open list selects the current choice for keyboard use; tinting that too would
            // leave two rows lit while the mouse hovers another.
            tints.selectedColor = Color.clear;
            tints.fadeDuration = 0.05f;
            toggle.colors = tints;
            return label;
        }
    }
}
