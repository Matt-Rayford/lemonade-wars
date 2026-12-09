using System.Net.WebSockets;
using System.Text;
using LemonadeWars.Protocol;
using Newtonsoft.Json;

namespace LemonadeWars.Server;

/// <summary>
/// One client socket and its outgoing queue: rooms, session replies and turn alerts write from
/// different tasks, concurrent WebSocket sends throw, and a client must hear what happened in
/// the order it happened.
/// </summary>
public sealed class Connection
{
    private readonly WebSocket _socket;
    private readonly object _queueLock = new();
    private Task _lastQueued = Task.CompletedTask;

    public Connection(WebSocket socket)
    {
        _socket = socket;
    }

    public bool Open => _socket.State == WebSocketState.Open;

    /// <summary>
    /// Queues the message behind every one queued before it and returns at once; the task ends
    /// when this message has gone out. Callers that must not be overtaken call this while
    /// holding whatever lock ordered their messages.
    /// </summary>
    public Task SendAsync(object message)
    {
        if (!Open)
        {
            return Task.CompletedTask;
        }
        lock (_queueLock)
        {
            _lastQueued = SendAfterAsync(_lastQueued, message);
            return _lastQueued;
        }
    }

    private async Task SendAfterAsync(Task earlierSends, object message)
    {
        // Off the caller's thread first: the caller may be holding a room's lock.
        await Task.Yield();
        await earlierSends; // never faults: every send swallows its own failure below
        try
        {
            if (_socket.State != WebSocketState.Open)
            {
                return;
            }
            byte[] payload = Encoding.UTF8.GetBytes(
                JsonConvert.SerializeObject(message, WireCodec.Settings));
            await _socket.SendAsync(payload, WebSocketMessageType.Text, true,
                CancellationToken.None);
        }
        catch (WebSocketException)
        {
            // Connection died mid-send; the receive loop will clean up.
        }
        catch (ObjectDisposedException)
        {
            // Socket torn down under us — same story.
        }
        catch (JsonException e)
        {
            // One unsendable message must not silence the socket for good.
            Console.Error.WriteLine($"[connection] could not serialize a {message.GetType().Name}: {e.Message}");
        }
    }
}
