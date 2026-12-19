using LemonadeWars.Engine.Core;

namespace LemonadeWars.Server.Tests;

/// <summary>The time the server leaves for what clients are showing, before a bot may act again.</summary>
public class TableTheatreTests
{
    [Theory]
    [InlineData(1000)]
    [InlineData(3000)]
    public void APlayedCardRestsForTheActionPauseThenLeaves(int actionPauseMs)
    {
        var events = new GameEvent[]
        {
            new LemonCardPlayed { PlayerId = 1, DefId = "automation" },
            new PlayResolved { OwnerId = 1, DefId = "automation" },
        };

        // 0.3s to arrive, the pause, 0.5s to leave.
        Assert.Equal(300 + actionPauseMs + 500, TableTheatre.PlayMs(events, actionPauseMs));
    }

    [Fact]
    public void AReactionAndAReflectedAttackEachRestForTheActionPauseToo()
    {
        var tantrum = new GameEvent[]
        {
            new LemonCardPlayed { PlayerId = 2, DefId = "tantrum", RespondingToDefId = "taxes", RespondingToOwnerId = 1 },
            new PlayCancelled { OwnerId = 1, DefId = "taxes" },
        };
        var reflection = new GameEvent[] { new AttackReflected { ByPlayerId = 2, NewTargetId = 1 } };

        // The slap (0.3s) and the pause, then the cancelled card fades (0.4s).
        Assert.Equal(300 + 2000 + 400, TableTheatre.PlayMs(tantrum, actionPauseMs: 2000));
        // The crossing (0.6s) and the pause.
        Assert.Equal(600 + 2000, TableTheatre.PlayMs(reflection, actionPauseMs: 2000));
    }

    [Fact]
    public void APurchaseNobodyCouldStopIsShownForTheActionPause()
    {
        var setupPurchase = new GameEvent[] { new BlackMarketPurchased { PlayerId = 1, InstanceId = 7, DefId = "bouncer", Price = 4 } };
        var stand = new GameEvent[] { new StandPurchased { PlayerId = 1, StandInstanceId = 3, StandTypeId = "classic", Price = 2 } };
        var braggingRights = new GameEvent[] { new BraggingRightsPurchased { PlayerId = 1, Price = 16 } };

        // 0.3s to the buyer's showcase, the pause, 0.5s into the bar.
        foreach (var purchase in new[] { setupPurchase, stand, braggingRights })
        {
            Assert.Equal(300 + 2000 + 500, TableTheatre.PlayMs(purchase, actionPauseMs: 2000));
        }
    }

    [Fact]
    public void AnInGamePurchaseRestsOnceNotTwice()
    {
        var uncontested = new GameEvent[]
        {
            new BlackMarketPurchaseStarted { PlayerId = 1, InstanceId = 7, DefId = "bouncer", Price = 4 },
            new BlackMarketPurchased { PlayerId = 1, InstanceId = 7, DefId = "bouncer", Price = 4 },
        };
        var freeTake = new GameEvent[] { new BlackMarketPurchased { PlayerId = 1, InstanceId = 7, DefId = "bouncer", Price = 0 } };
        var rebrandSwap = new GameEvent[] { new StandPurchased { PlayerId = 1, StandInstanceId = 3, StandTypeId = "gourmet", Price = 0 } };

        Assert.Equal(300 + 2000 + 500, TableTheatre.PlayMs(uncontested, actionPauseMs: 2000));
        Assert.Equal(500, TableTheatre.PlayMs(freeTake, actionPauseMs: 2000));
        Assert.Equal(0, TableTheatre.PlayMs(rebrandSwap, actionPauseMs: 2000));
    }

    [Fact]
    public void EventsThatShowNoCardLeaveNoPause()
    {
        var events = new GameEvent[]
        {
            new TurnStarted { PlayerId = 0 },
            new MoneyChanged { PlayerId = 0, Amount = 3 },
        };

        Assert.Equal(0, TableTheatre.PlayMs(events, actionPauseMs: 3000));
        Assert.Equal(0, TableTheatre.RollMs(events));
    }
}
