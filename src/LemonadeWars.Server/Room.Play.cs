using LemonadeWars.Engine.Ai;
using LemonadeWars.Engine.Core;
using LemonadeWars.Protocol;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LemonadeWars.Server;

public sealed partial class Room
{
    private const int MaxBotSteps = 20000;
    /// <summary>
    /// How long clients spend showing a die (tumble, settle, hold). The server cannot see
    /// the animation, so bots hold this long after any roll before the next turn starts.
    /// </summary>
    private const int RollTheatreMs = 2800;
    /// <summary>Per earner: the client's bill pile (0.25s in, 0.6s hold, 0.5s to the bar, 0.5s breath).</summary>
    private const int EarningsTheatreMs = 1850;

    /// <summary>Seats already alerted for their current wait: one nudge per turn edge.</summary>
    private readonly HashSet<int> _alertedSeats = new();
    private bool _botPumpActive;
    private DateTime _rollTheatreUntil = DateTime.MinValue;

    /// <summary>
    /// The pause between bot actions at the room's speed; the server's own setting is the medium
    /// pace. A server set to 0 has instant bots at every speed (tests), which also skips the roll
    /// theatre hold.
    /// </summary>
    private int BotDelayMs
    {
        get
        {
            if (_botDelayMs <= 0)
            {
                return 0;
            }
            switch (BotSpeed)
            {
                case "slow":
                    return SlowBotDelayMs;
                case "fast":
                    return FastBotDelayMs;
                default:
                    return _botDelayMs;
            }
        }
    }

    /// <summary>For rehydrated rooms, where a bot may have been mid-turn when the server died.</summary>
    public void PumpBots() => RunDetached(EnsureBotPumpAsync(), "bot pump");

    public async Task HandleActionAsync(int seatIndex, JObject actionJson)
    {
        GameAction action;
        try
        {
            action = WireCodec.DecodeAction(actionJson);
        }
        catch (JsonSerializationException e)
        {
            await SendErrorAsync(seatIndex, $"Bad action: {e.Message}");
            return;
        }
        // Whatever the client claimed, a seat can only act as itself.
        action.PlayerId = seatIndex;

        QueuedBroadcast broadcast;
        lock (_sync)
        {
            if (_game == null)
            {
                _ = SendErrorAsync(seatIndex, "The game has not started.");
                return;
            }
            try
            {
                var events = _game.Apply(action);
                PersistAction(action);
                broadcast = QueueGameBroadcast(events, actorSeat: seatIndex);
            }
            catch (InvalidActionException e)
            {
                _ = SendErrorAsync(seatIndex, e.Message);
                return;
            }
        }

        // Neither is awaited: this is the player's own receive loop, and their next message
        // (a pass, a settled table) must not wait on other sockets or on a die being shown.
        RunDetached(FinishBroadcastAsync(broadcast), "broadcast");
        RunDetached(EnsureBotPumpAsync(), "bot pump");
    }

    private async Task BroadcastThenPumpAsync()
    {
        await BroadcastGameAsync();
        await EnsureBotPumpAsync();
    }

    /// <summary>Work nobody awaits still gets its failure written down, not lost with the task.</summary>
    private void RunDetached(Task work, string what)
    {
        _ = work.ContinueWith(
            failed => Console.Error.WriteLine($"[room {Code}] {what} failed: {failed.Exception}"),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
    }

    /// <summary>
    /// Paced bot turns: one action per bot delay with a broadcast after each, so humans watch
    /// bot turns unfold. At most one pump runs per room; human actions interleave through the lock.
    /// </summary>
    private async Task EnsureBotPumpAsync()
    {
        if (!TryClaimBotPump())
        {
            return;
        }

        try
        {
            for (int steps = 0; steps < MaxBotSteps; steps++)
            {
                TimeSpan theatreLeft = RollTheatreRemaining();
                if (theatreLeft > TimeSpan.Zero)
                {
                    await Task.Delay(theatreLeft);
                }

                if (!(TakeNextBotAction() is QueuedBroadcast broadcast))
                {
                    return;
                }
                await FinishBroadcastAsync(broadcast);
                int delayMs = BotDelayMs;
                if (delayMs > 0)
                {
                    await Task.Delay(delayMs);
                }
            }
        }
        finally
        {
            lock (_sync)
            {
                _botPumpActive = false;
            }
        }
    }

    private bool TryClaimBotPump()
    {
        lock (_sync)
        {
            if (_botPumpActive || _game == null)
            {
                return false;
            }
            _botPumpActive = true;
            return true;
        }
    }

    private TimeSpan RollTheatreRemaining()
    {
        lock (_sync)
        {
            return _rollTheatreUntil - DateTime.UtcNow;
        }
    }

    /// <summary>Null when no bot should act now: the game is over, or a human is being awaited.</summary>
    private QueuedBroadcast? TakeNextBotAction()
    {
        lock (_sync)
        {
            if (_game == null || _game.State.Stage == GameStage.Finished)
            {
                return null;
            }
            var acting = _game.ActingPlayers();
            // Humans answer first: bots hold back while any human is awaited, so the pause is unmistakable.
            if (acting.Any(a => !_bots.ContainsKey(a)))
            {
                return null;
            }
            int actor = acting.FirstOrDefault(a => _bots.ContainsKey(a), -1);
            if (actor < 0)
            {
                return null;
            }
            var action = _bots[actor].Choose(_game, actor);
            var events = _game.Apply(action);
            PersistAction(action);
            return QueueGameBroadcast(events);
        }
    }

    /// <summary>The table as it stands, to every seat, with nothing new having happened: a start, or a player back at their seat.</summary>
    private async Task BroadcastGameAsync()
    {
        QueuedBroadcast broadcast;
        lock (_sync)
        {
            if (_game == null)
            {
                return;
            }
            broadcast = QueueGameBroadcast(Array.Empty<GameEvent>());
        }
        await FinishBroadcastAsync(broadcast);
    }

    /// <summary>
    /// Run with _sync held, in the same hold as the Apply that raised <paramref name="events"/>.
    /// Each seat's update is then the state its own events lead to, and updates are queued to
    /// every socket in the order the game produced them: taken in a later hold, the snapshot
    /// could already show somebody else's action, and two broadcasts could swap places.
    /// </summary>
    /// <param name="actorSeat">The human whose action this broadcast reports, if any: their action timer starts over.</param>
    private QueuedBroadcast QueueGameBroadcast(IReadOnlyList<GameEvent> events, int actorSeat = NoActor)
    {
        HoldBotsForRollTheatre(events);
        var acting = _game!.ActingPlayers();
        var alerts = CollectTurnAlerts(acting);
        var outbox = BuildSeatUpdates(_game, events, acting);
        SyncActionClocks(acting, actorSeat, events, outbox);
        var delivery = Task.WhenAll(outbox.Select(entry => entry.Seat.SendAsync(entry.Message)));
        return new QueuedBroadcast(delivery, alerts);
    }

    /// <summary>The part of a broadcast that needs no lock: nudging away players, and starting the clocks it armed.</summary>
    private async Task FinishBroadcastAsync(QueuedBroadcast broadcast)
    {
        if (_turnNotifier != null)
        {
            foreach (var (playerId, code) in broadcast.Alerts)
            {
                _turnNotifier(playerId, code);
            }
        }
        await broadcast.Delivery;
        RunDetached(EnsureClockLoopAsync(), "clock loop");
    }

    // ---- QueueGameBroadcast steps, all run with _sync held

    private void HoldBotsForRollTheatre(IReadOnlyList<GameEvent> events)
    {
        if (BotDelayMs <= 0)
        {
            return;
        }
        // The client plays each die, then one bill pile per earner on it, one at a time. A burst can
        // hold more than one roll (the turn's sale, then a Trade Winds roll): each gets its own time,
        // or the next player's bot acts while the last die is still in the air.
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
            return;
        }
        piles += earnersOnThisDie.Count;
        _rollTheatreUntil = DateTime.UtcNow.AddMilliseconds(dice * RollTheatreMs + piles * EarningsTheatreMs);
    }

    /// <summary>
    /// Rising-edge: a human seat that is newly awaited AND away from the table gets one nudge.
    /// Sitting at the table, or ceasing to be awaited, re-arms the alert.
    /// </summary>
    private List<(string PlayerId, string Code)> CollectTurnAlerts(IReadOnlyList<int> acting)
    {
        var alerts = new List<(string, string)>();
        foreach (var seat in _seats.Where(s => !s.IsBot))
        {
            if (!acting.Contains(seat.Index) || seat.Connected)
            {
                _alertedSeats.Remove(seat.Index);
            }
            else if (seat.PlayerId != null && _alertedSeats.Add(seat.Index))
            {
                alerts.Add((seat.PlayerId, Code));
            }
        }
        return alerts;
    }

    private List<(Seat Seat, UpdateMessage Message)> BuildSeatUpdates(Game game,
        IReadOnlyList<GameEvent> events, IReadOnlyList<int> acting)
    {
        var outbox = new List<(Seat, UpdateMessage)>();
        foreach (var seat in _seats.Where(s => !s.IsBot))
        {
            var update = new UpdateMessage
            {
                Events = events.Select(e => WireCodec.EncodeEventFor(e, seat.Index)).ToList(),
                View = JObject.FromObject(game.ViewFor(seat.Index),
                    JsonSerializer.Create(WireCodec.Settings)),
            };
            if (acting.Contains(seat.Index))
            {
                update.Moves = game.LegalMovesFor(seat.Index)
                    .Select(m => new MoveOption
                    {
                        Label = MoveDescriber.Describe(game, m),
                        Action = WireCodec.EncodeAction(m),
                    })
                    .ToList();
            }
            outbox.Add((seat, update));
        }
        return outbox;
    }

    private void BroadcastRoom(List<Seat> seats)
    {
        bool started = Started;
        foreach (var seat in seats.Where(s => !s.IsBot))
        {
            var message = new RoomMessage
            {
                Code = Code,
                YourSeat = seat.Index,
                Token = seat.Token,
                Started = started,
                Speed = BotSpeed,
                ActionTimerSeconds = ActionTimerSeconds,
                FirstDibsMode = FirstDibsMode,
                Seats = seats.Select(s => new SeatInfo
                {
                    Seat = s.Index,
                    Name = s.Name,
                    IsBot = s.IsBot,
                    BotLevel = s.IsBot ? s.BotLevel : "",
                    Connected = s.IsBot || s.Connected,
                    Ready = s.Ready,
                    Voice = s.Voice,
                }).ToList(),
            };
            _ = seat.SendAsync(message);
        }
    }

    private Task SendErrorAsync(int seatIndex, string message)
    {
        Seat? seat;
        lock (_sync)
        {
            seat = _seats.FirstOrDefault(s => s.Index == seatIndex);
        }
        return seat?.SendAsync(new ErrorMessage { Message = message }) ?? Task.CompletedTask;
    }
}
