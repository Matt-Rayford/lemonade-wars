using System.Linq;
using LemonadeWars.Engine.Data;
using UnityEngine;

namespace LemonadeWars.Unity
{
    // The rulebook's card index tabs: each deck's cards, each card once however many copies the
    // deck holds. Flavour text is left out of the search: it would match words that say nothing
    // about what a card does.
    public sealed partial class LemonadeWarsApp
    {
        // Around each kind's mark on the 750x1050 art, in pixels from the top-left.
        /// <summary>The lemon badge in a lemon card's top-left corner: a gear, a burst or a bolt.</summary>
        private static readonly RectInt LemonBadgeCrop = new RectInt(30, 28, 110, 100);
        /// <summary>The stand or turf badge in a Black Market card's top-left corner.</summary>
        private static readonly RectInt EquipBadgeCrop = new RectInt(16, 20, 162, 152);
        /// <summary>Outline-only line art in the icons folder: one crown for every kind of victory point card.</summary>
        private const string CrownIconFile = "Crown.png";
        // Each kind of victory point card in its banner's colour: bright while selected, dim while not.
        private static readonly Color FirstDibsGreen = new Color(0.35f, 0.85f, 0.35f);
        private static readonly Color FirstDibsGreenDim = new Color(0.20f, 0.42f, 0.22f);
        private static readonly Color LemonLordPurple = new Color(0.72f, 0.45f, 1f);
        private static readonly Color LemonLordPurpleDim = new Color(0.36f, 0.24f, 0.50f);
        private static readonly Color BraggingRightsYellow = new Color(1f, 0.85f, 0.2f);
        private static readonly Color BraggingRightsYellowDim = new Color(0.50f, 0.43f, 0.16f);
        private const string BraggingRightsKind = "BraggingRights";

        private Texture2D _crownIcon;

        /// <summary>Loaded once, the first time the Victory Points tab shows; its three filters share it.</summary>
        private Texture2D CrownIcon() => _crownIcon ??= UiKit.LoadOutlineIconFilled(CrownIconFile);
        private const BadgeGlyphExtractor.GlyphInk WhiteGlyph = BadgeGlyphExtractor.GlyphInk.White;
        private const BadgeGlyphExtractor.GlyphInk WarmGlyph = BadgeGlyphExtractor.GlyphInk.Warm;

        private CardIndexPage.Deck LemonadeCardIndex()
        {
            var categories = new[]
            {
                new CardIndexPage.Category(nameof(LemonCardType.Plan), "Plan", LemonBadgeCrop, WhiteGlyph),
                new CardIndexPage.Category(nameof(LemonCardType.Attack), "Attack", LemonBadgeCrop, WhiteGlyph),
                new CardIndexPage.Category(nameof(LemonCardType.Instant), "Reaction", LemonBadgeCrop, WhiteGlyph),
            };
            // Timeout is shuffled into the Lemon deck but is a supporting card: it lists there.
            var entries = _db.LemonCards
                .Where(card => card.Type != LemonCardType.Timeout)
                .Select(card => new CardIndexPage.Entry(card.Name, card.Type.ToString(), card.Condition,
                    card.Effect, () => _art.Lemon(card.Id), PrintedWordFinder.ArtLayout.Standard))
                .ToList();
            return new CardIndexPage.Deck(categories, entries);
        }

        /// <summary>A card printed on several stand shapes is shown once, on its first.</summary>
        private CardIndexPage.Deck BlackMarketCardIndex()
        {
            var categories = new[]
            {
                new CardIndexPage.Category(nameof(EquipTarget.Stand), "Stand", EquipBadgeCrop, WarmGlyph),
                new CardIndexPage.Category(nameof(EquipTarget.Turf), "Turf", EquipBadgeCrop, WarmGlyph),
            };
            var entries = _db.BlackMarketCards
                .Select(card => new CardIndexPage.Entry(card.Name, card.Target.ToString(), null, card.Effect,
                    () => _art.BlackMarket(card.Id, card.Shapes.Count > 0 ? card.Shapes[0] : Shape.Square),
                    PrintedWordFinder.ArtLayout.Standard))
                .ToList();
            return new CardIndexPage.Deck(categories, entries);
        }

        /// <summary>
        /// One of each supporting card, no kinds to filter by, in the order the rules meet them. The
        /// text is as printed: the game data words some of it differently and leaves the "takes" lines
        /// and taglines out, and the search and its marks must match the art.
        /// </summary>
        private CardIndexPage.Deck SupportingCardIndex()
        {
            var timeout = _db.LemonCards.First(card => card.Type == LemonCardType.Timeout);
            var raised = PrintedWordFinder.ArtLayout.Timeout;
            var tall = PrintedWordFinder.ArtLayout.TallArt;
            CardIndexPage.Entry Card(string name, string condition, string rules, System.Func<Texture2D> art,
                PrintedWordFinder.ArtLayout layout) =>
                new CardIndexPage.Entry(name, "", condition, rules, art, layout);
            var entries = new[]
            {
                Card(timeout.Name, null, timeout.Effect, () => _art.Lemon(timeout.Id), raised),
                Card("Whiniest Baby",
                    "Player with the most tantrums takes In the event of a tie, the player who gained the last tantrum takes.",
                    "At the start of each turn, draw 2 Lemon cards instead of 1, then discard 1 of them. You must pay $3 " +
                    "per tantrum when the Timeout card is drawn, then discard all your played tantrums.",
                    _art.WhiniestBaby, raised),
                Card("Spoiled Rotten",
                    "Player with the fewest victory points takes In the event of a tie, no player takes this card.",
                    "You get 1 free sale roll for only yourself at the start of each of your turns. Return this card " +
                    "to the market if there is a tie for last place.",
                    _art.SpoiledRotten, raised),
                Card("Turf", null, "Your base of operations", () => _art.Turf(1), tall),
                Card("Bargain Stand", null, "Low potential & earnings, sells often", () => _art.Stand("bargain"), tall),
                Card("Classic Stand", null, "Decent potential, sales, and earnings", () => _art.Stand("classic"), tall),
                Card("Gourmet Stand", null, "High potential & earnings, few sales", () => _art.Stand("gourmet"), tall),
            };
            return new CardIndexPage.Deck(new CardIndexPage.Category[0], entries);
        }

        /// <summary>
        /// Every First Dibs and Lemon Lord title, and Bragging Rights once: its eleven cards differ only
        /// in price. A title's condition prints under a line naming its kind and when it scores, which
        /// the data leaves out: it is given here so the search and its marks match the art.
        /// </summary>
        private CardIndexPage.Deck VictoryPointCardIndex()
        {
            var categories = new[]
            {
                new CardIndexPage.Category(nameof(TitleKind.FirstDibs), "First Dibs", CrownIcon,
                    FirstDibsGreen, FirstDibsGreenDim),
                new CardIndexPage.Category(nameof(TitleKind.LemonLord), "Lemon Lord", CrownIcon,
                    LemonLordPurple, LemonLordPurpleDim),
                new CardIndexPage.Category(BraggingRightsKind, "Bragging Rights", CrownIcon,
                    BraggingRightsYellow, BraggingRightsYellowDim),
            };
            CardIndexPage.Entry Title(TitleDef title, string kindLine) =>
                new CardIndexPage.Entry(title.Name, title.Kind.ToString(), kindLine, title.Condition,
                    () => _art.Title(title.Id), PrintedWordFinder.ArtLayout.Standard);
            var entries = _db.FirstDibsTitles.Select(title => Title(title, "First Dibs | In-Game"))
                .Concat(_db.LemonLordTitles.Select(title => Title(title, "Lemon Lord | End-Game")))
                .Append(new CardIndexPage.Entry("Bragging Rights I", BraggingRightsKind, null,
                    "Buy it before another player does.", () => _art.BraggingRights(0),
                    PrintedWordFinder.ArtLayout.TallArt))
                .ToList();
            return new CardIndexPage.Deck(categories, entries);
        }
    }
}
