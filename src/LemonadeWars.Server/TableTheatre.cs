using LemonadeWars.Engine.Core;

namespace LemonadeWars.Server;

/// <summary>
/// How long clients take to show what a burst of events did. The server cannot see their
/// animations, so these mirror the client's own timings (DiceRoller, EffectsPlayer, PlayTheatre):
/// keep the two in step.
/// </summary>
internal static class TableTheatre
{
    /// <summary>A die: tumble, settle, hold.</summary>
    private const int DieMs = 2800;
    /// <summary>Per earner: the bill pile (0.25s in, 0.6s hold, 0.5s to the bar, 0.5s breath).</summary>
    private const int BillPileMs = 1850;
    private const int CardArriveMs = 300;
    private const int ReactionSlapMs = 300;
    private const int ReflectCrossMs = 600;
    private const int CardDepartMs = 500;
    private const int CardFadeMs = 400;

    /// <summary>
    /// Each die, then one bill pile per earner on it. A burst can hold more than one roll (the
    /// turn's sale, then a Trade Winds roll): each gets its own time.
    /// </summary>
    public static int RollMs(IReadOnlyList<GameEvent> events)
    {
        int dice = 0;
        int piles = 0;
        var earnersOnThisDie = new HashSet<int>();
        foreach (var gameEvent in events)
        {
            switch (gameEvent)
            {
                case SaleRolled _:
                case DieRerolled _:
                case RollModified _:
                    dice++;
                    piles += earnersOnThisDie.Count;
                    earnersOnThisDie.Clear();
                    break;
                case StandSold sold:
                    earnersOnThisDie.Add(sold.PlayerId);
                    break;
                case MoneyChanged money when money.Amount > 0:
                    earnersOnThisDie.Add(money.PlayerId);
                    break;
            }
        }
        if (dice == 0)
        {
            return 0;
        }
        piles += earnersOnThisDie.Count;
        return dice * DieMs + piles * BillPileMs;
    }

    /// <summary>
    /// A card arriving in the action zone, a reaction landing on it and a reflected attack
    /// reaching its new owner each rest for the game's Action Pause; leaving takes a beat more.
    /// So does a purchase nobody could stop, shown at its buyer's bar with the money paid for it.
    /// </summary>
    public static int PlayMs(IReadOnlyList<GameEvent> events, int actionPauseMs)
    {
        int shownPurchaseMs = CardArriveMs + actionPauseMs + CardDepartMs;
        var stagedThisBurst = new HashSet<int>();
        int theatreMs = 0;
        foreach (var gameEvent in events)
        {
            switch (gameEvent)
            {
                case LemonCardPlayed played:
                    bool isReaction = played.RespondingToDefId != null;
                    theatreMs += (isReaction ? ReactionSlapMs : CardArriveMs) + actionPauseMs;
                    break;
                case BlackMarketPurchaseStarted started:
                    stagedThisBurst.Add(started.InstanceId);
                    theatreMs += CardArriveMs + actionPauseMs;
                    break;
                case BlackMarketPurchased bought when stagedThisBurst.Contains(bought.InstanceId) || bought.Price == 0:
                    // Already resting since it was staged, or a free take sliding home beside its play.
                    theatreMs += CardDepartMs;
                    break;
                case BlackMarketPurchased _:
                    // A setup purchase, or a contested one going through: the card or its money is shown in full.
                    theatreMs += shownPurchaseMs;
                    break;
                case StandPurchased stand when stand.Price > 0:
                case BraggingRightsPurchased _:
                    theatreMs += shownPurchaseMs;
                    break;
                case AttackReflected _:
                    theatreMs += ReflectCrossMs + actionPauseMs;
                    break;
                case PlayResolved _:
                    theatreMs += CardDepartMs;
                    break;
                case PlayCancelled _:
                    theatreMs += CardFadeMs;
                    break;
            }
        }
        return theatreMs;
    }
}
