using UnityEngine;
using UnityEngine.UI;

namespace LemonadeWars.Unity
{
    // The tabs across the top: the rulebook itself, then an index of each deck's cards.
    public sealed partial class RulebookViewer
    {
        private enum Tab
        {
            Rulebook,
            LemonadeCards,
            BlackMarketCards,
            SupportingCards,
            VictoryPoints,
        }

        private static readonly (Tab Tab, string Label)[] TabLabels =
        {
            (Tab.Rulebook, "Rulebook"),
            (Tab.LemonadeCards, "Lemonade Cards"),
            (Tab.BlackMarketCards, "Black Market Cards"),
            (Tab.SupportingCards, "Supporting Cards"),
            (Tab.VictoryPoints, "Victory Points"),
        };

        private const float TabWidthPx = 240f;
        private const float TabHeightPx = 48f;
        private const float TabGapPx = 12f;
        private const float TabBarTopInsetPx = 16f;
        /// <summary>Where the card tabs' own content may start, down from the screen's top.</summary>
        private const float BelowTabBarPx = TabBarTopInsetPx + TabHeightPx + 14f;

        private readonly CardIndexPage _lemonadeCards;
        private readonly CardIndexPage _blackMarketCards;
        private readonly CardIndexPage _supportingCards;
        private readonly CardIndexPage _victoryPointCards;
        private RectTransform _tabBar;
        private Tab _currentTab = Tab.Rulebook;

        private CardIndexPage CurrentCardIndex =>
            _currentTab == Tab.LemonadeCards ? _lemonadeCards
            : _currentTab == Tab.BlackMarketCards ? _blackMarketCards
            : _currentTab == Tab.SupportingCards ? _supportingCards
            : _victoryPointCards;

        private void BuildTabBar()
        {
            var barGo = new GameObject("Tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            barGo.transform.SetParent(_root, false);
            _tabBar = (RectTransform)barGo.transform;
            _tabBar.anchorMin = _tabBar.anchorMax = new Vector2(0.5f, 1f);
            _tabBar.pivot = new Vector2(0.5f, 1f);
            _tabBar.anchoredPosition = new Vector2(0f, -TabBarTopInsetPx);
            _tabBar.sizeDelta = new Vector2(
                TabLabels.Length * TabWidthPx + (TabLabels.Length - 1) * TabGapPx, TabHeightPx);
            var layout = barGo.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = TabGapPx;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
        }

        private void ShowTab(Tab tab)
        {
            _currentTab = tab;
            RenderTabBar();
            _rulebookContent.gameObject.SetActive(tab == Tab.Rulebook);
            _lemonadeCards.SetVisible(tab == Tab.LemonadeCards);
            _blackMarketCards.SetVisible(tab == Tab.BlackMarketCards);
            _supportingCards.SetVisible(tab == Tab.SupportingCards);
            _victoryPointCards.SetVisible(tab == Tab.VictoryPoints);
            if (tab == Tab.Rulebook && _pages.Count > 0)
            {
                ShowPage(_currentPage);
                RenderResults();
            }
        }

        /// <summary>The open tab wears the call-to-action yellow.</summary>
        private void RenderTabBar()
        {
            UiKit.Clear(_tabBar);
            foreach (var (tab, label) in TabLabels)
            {
                UiKit.CreateButton(_tabBar, label, 22, () => ShowTab(tab), highlighted: tab == _currentTab);
            }
        }
    }
}
