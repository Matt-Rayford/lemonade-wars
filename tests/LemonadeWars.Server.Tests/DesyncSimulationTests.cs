using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Testing;
using Newtonsoft.Json.Linq;
using Xunit.Abstractions;

namespace LemonadeWars.Server.Tests;

/// <summary>
/// Whole games played by several headless humans at once against a real server, each checking
/// that what it is sent hangs together: updates arrive in the order the game happened, every
/// update's view is the state its own events lead to, and the server keeps answering a player
/// while a die is being shown.
/// </summary>
public class DesyncSimulationTests
{
    private readonly ITestOutputHelper _output;

    public DesyncSimulationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>Enough updates for hundreds of overlapping actions; a random four-human game can run ten times as long.</summary>
    private const int UpdatesAudited = 400;

    [Theory]
    [InlineData(4, 0, 11)]
    [InlineData(3, 1, 12)]
    [InlineData(2, 2, 13)]
    public async Task EveryUpdateCarriesTheStateItsOwnEventsLeadTo(int humans, int bots, int seed)
    {
        using var factory = StartServer(botDelayMs: 0, msPerTimerSecond: 4);
        var clients = new List<TestClient>();
        try
        {
            for (int i = 0; i < humans; i++)
            {
                clients.Add(await TestClient.ConnectAsync(factory));
            }
            await StartGameAsync(clients, bots, timerSeconds: 15);

            var faults = new ConcurrentQueue<string>();
            var players = clients.Select((client, seat) =>
                PlayAndAuditAsync(client, seat, new Random(seed * 100 + seat), faults)).ToList();
            await Task.WhenAll(players);

            foreach (string fault in faults.Take(25))
            {
                _output.WriteLine(fault);
            }
            Assert.True(faults.IsEmpty, $"{faults.Count} inconsistent updates; first: {faults.FirstOrDefault()}");
        }
        finally
        {
            foreach (var client in clients)
            {
                await client.DisposeAsync();
            }
        }
    }

    [Fact]
    public async Task ARollDoesNotHoldUpTheNextMessageFromWhoeverCausedIt()
    {
        using var factory = StartServer(botDelayMs: 1100, msPerTimerSecond: 1000);
        await using var host = await TestClient.ConnectAsync(factory);
        await using var guest = await TestClient.ConnectAsync(factory);
        await StartGameAsync(new List<TestClient> { host, guest }, bots: 0, timerSeconds: 0);

        var slowest = TimeSpan.Zero;
        string slowestAfter = "";
        int rollsSeen = 0;
        var random = new Random(5);
        var turns = new[] { host, guest }.Select(async client =>
        {
            while (Volatile.Read(ref rollsSeen) < 3)
            {
                JObject update;
                try
                {
                    update = await client.NextOfTypeAsync("update", timeoutSeconds: 6);
                }
                catch (OperationCanceledException)
                {
                    continue;
                }
                if (update["events"]!.Any(e => (string?)e["$type"] == "SaleRolled"))
                {
                    Interlocked.Increment(ref rollsSeen);
                }
                if (!(update["moves"] is JArray moves) || moves.Count == 0)
                {
                    continue;
                }
                JObject pick;
                lock (random)
                {
                    // End the turn whenever that is on offer: rolls are what is being measured.
                    pick = (JObject)(moves.FirstOrDefault(m => (string?)m["action"]!["$type"] == "EndTurn")
                        ?? moves[random.Next(moves.Count)]);
                }
                await client.SendAsync(new { type = "action", action = pick["action"] });
                // Refused at once by a server that is listening: how long the refusal takes is how
                // long this player's connection went unread behind their own action.
                var asked = Stopwatch.StartNew();
                await client.SendAsync(new { type = "set_action_timer", seconds = 15 });
                await client.NextAsyncKeepingOthers(m => (string?)m["type"] == "error");
                lock (random)
                {
                    if (asked.Elapsed > slowest)
                    {
                        slowest = asked.Elapsed;
                        slowestAfter = (string?)pick["action"]!["$type"] ?? "";
                    }
                }
            }
        }).ToList();
        await Task.WhenAll(turns);

        _output.WriteLine($"slowest answer: {slowest.TotalMilliseconds:0} ms, after {slowestAfter}");
        Assert.True(slowest < TimeSpan.FromMilliseconds(750),
            $"the server took {slowest.TotalMilliseconds:0} ms to read a player's next message after their {slowestAfter}");
    }

    /// <summary>
    /// Plays a random offered move on every update, sometimes late enough for the action timer
    /// to play it instead, and checks each update against the one before: versions only climb,
    /// and the money in the view is the last view's money plus what this update's events paid.
    /// </summary>
    private static async Task PlayAndAuditAsync(TestClient client, int seat, Random random,
        ConcurrentQueue<string> faults)
    {
        int lastVersion = -1;
        int[]? money = null;
        while (true)
        {
            JObject update;
            try
            {
                update = await client.NextOfTypeAsync("update", timeoutSeconds: 30);
            }
            catch (OperationCanceledException)
            {
                faults.Enqueue($"seat {seat}: no update for 30s");
                return;
            }
            int version = (int)update["stateVersion"]!;
            if (version <= lastVersion)
            {
                faults.Enqueue($"seat {seat}: update {version} arrived after {lastVersion}");
            }
            lastVersion = version;

            var seen = ((JArray)update["view"]!["players"]!).Select(player => (int)player["money"]!).ToArray();
            if (money != null)
            {
                foreach (var gameEvent in (JArray)update["events"]!)
                {
                    ApplyMoneyEvent((JObject)gameEvent, money);
                }
                if (!money.SequenceEqual(seen))
                {
                    faults.Enqueue($"seat {seat}: update {version} events " +
                        $"[{string.Join(",", update["events"]!.Select(e => (string?)e["$type"]))}] lead to money " +
                        $"[{string.Join(",", money)}] but its view shows [{string.Join(",", seen)}]");
                }
            }
            money = seen;

            if ((string?)update["view"]!["stage"] == "finished" || version >= UpdatesAudited)
            {
                return;
            }
            if (update["moves"] is JArray moves && moves.Count > 0)
            {
                int thinkMs = random.Next(10) == 0 ? random.Next(150, 400) : random.Next(0, 25);
                var pick = (JObject)moves[random.Next(moves.Count)]!;
                _ = Task.Delay(thinkMs).ContinueWith(_ =>
                    client.SendAsync(new { type = "action", action = pick["action"] }));
            }
        }
    }

    private static void ApplyMoneyEvent(JObject gameEvent, int[] money)
    {
        int Number(string name) => (int)gameEvent.GetValue(name, StringComparison.OrdinalIgnoreCase)!;
        switch ((string?)gameEvent["$type"])
        {
            case "MoneyChanged":
                money[Number("playerId")] += Number("amount");
                break;
            case "StandSold":
                money[Number("playerId")] += Number("earnings");
                break;
            case "MoneyStolen":
                money[Number("fromPlayerId")] -= Number("amount");
                money[Number("toPlayerId")] += Number("amount");
                break;
        }
    }

    private static async Task StartGameAsync(List<TestClient> clients, int bots, int timerSeconds)
    {
        var host = clients[0];
        var room = await host.CreateRoomAsync("P0");
        for (int i = 1; i < clients.Count; i++)
        {
            await clients[i].JoinRoomAsync((string)room["code"]!, "P" + i);
            await clients[i].SendAsync(new { type = "ready", ready = true });
        }
        for (int i = 0; i < bots; i++)
        {
            await host.SendAsync(new { type = "add_bot", level = "easy" });
        }
        await host.SendAsync(new { type = "set_action_timer", seconds = timerSeconds });
        int seats = clients.Count + bots;
        await host.NextAsync(m => (string?)m["type"] == "room" &&
            ((JArray)m["seats"]!).Count == seats &&
            m["seats"]!.Skip(1).All(seat => (bool)seat["ready"]!) &&
            (int)m["actionTimerSeconds"]! == timerSeconds);
        await host.SendAsync(new { type = "start_game" });
    }

    private static WebApplicationFactory<Program> StartServer(int botDelayMs, int msPerTimerSecond)
    {
        string? previousDataDir = Environment.GetEnvironmentVariable("DATA_DIR");
        Environment.SetEnvironmentVariable("ACTION_TIMER_SECOND_MS", msPerTimerSecond.ToString());
        Environment.SetEnvironmentVariable("BOT_DELAY_MS", botDelayMs.ToString());
        Environment.SetEnvironmentVariable("RATE_LIMIT_PER_SEC", "0");
        Environment.SetEnvironmentVariable("DATA_DIR",
            Path.Combine(Path.GetTempPath(), "lw-desync-" + Guid.NewGuid().ToString("N")));
        try
        {
            var factory = new WebApplicationFactory<Program>();
            _ = factory.Server;
            return factory;
        }
        finally
        {
            Environment.SetEnvironmentVariable("ACTION_TIMER_SECOND_MS", null);
            Environment.SetEnvironmentVariable("BOT_DELAY_MS", "0");
            Environment.SetEnvironmentVariable("DATA_DIR", previousDataDir);
        }
    }
}
