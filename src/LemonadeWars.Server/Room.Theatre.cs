using LemonadeWars.Engine.Core;
using LemonadeWars.Protocol;

namespace LemonadeWars.Server;

// What the table spends time showing that the server cannot see: dice, payouts, and cards
// pausing in the action zone. Bots wait it out, so the next move never lands on top of the last.
public sealed partial class Room
{
    private DateTime _theatreUntil = DateTime.MinValue;

    /// <summary>
    /// How long a played card rests in the action zone, on every client and for the bots; see
    /// <see cref="ActionPauseLimits"/>. The host's to set, before the game or during it.
    /// </summary>
    public int ActionPauseMs { get; private set; } = ActionPauseLimits.DefaultMs;

    public string SetActionPause(int requestingSeat, int pauseMs)
    {
        List<Seat> toNotify;
        lock (_sync)
        {
            if (requestingSeat != 0)
            {
                return "Only the host can change the action pause.";
            }
            if (!ActionPauseLimits.IsOffered(pauseMs))
            {
                return "The action pause must be 0.5 to 3 seconds, in half seconds.";
            }
            ActionPauseMs = pauseMs;
            // A host who picked the wrong pace may change it mid-game; a restart must not put it back.
            if (_game != null)
            {
                PersistHeaderField("actionPauseMs", pauseMs);
            }
            toNotify = _seats.ToList();
        }
        BroadcastRoom(toNotify);
        return "";
    }

    private TimeSpan TheatreRemaining()
    {
        lock (_sync)
        {
            return _theatreUntil - DateTime.UtcNow;
        }
    }

    /// <summary>
    /// Run with _sync held. Clients play their theatre one piece after another, so a new piece
    /// is added to the end of whatever is still showing, not started over the top of it.
    /// </summary>
    private void HoldBotsForTheatre(IReadOnlyList<GameEvent> events)
    {
        if (BotDelayMs <= 0)
        {
            return;
        }
        int theatreMs = TableTheatre.RollMs(events) + TableTheatre.PlayMs(events, ActionPauseMs);
        if (theatreMs == 0)
        {
            return;
        }
        var now = DateTime.UtcNow;
        _theatreUntil = (_theatreUntil > now ? _theatreUntil : now).AddMilliseconds(theatreMs);
    }
}
