namespace LemonadeWars.Server;

/// <summary>One game update already queued to every seat's socket, and what is left to do about it outside the room's lock.</summary>
internal readonly struct QueuedBroadcast
{
    public QueuedBroadcast(Task delivery, List<(string PlayerId, string Code)> alerts)
    {
        Delivery = delivery;
        Alerts = alerts;
    }

    /// <summary>Ends once every seat has been sent the update.</summary>
    public Task Delivery { get; }

    /// <summary>Away players this update newly waits on.</summary>
    public List<(string PlayerId, string Code)> Alerts { get; }
}
