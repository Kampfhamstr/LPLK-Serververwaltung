namespace LPLK_Welcome;

internal readonly record struct GreetingTicket(int Slot, ulong Session, ulong SteamId, long Sequence);

internal sealed class ConnectionGreetings
{
    private readonly Dictionary<int, Connection> connections = [];
    private long sequence;

    private readonly record struct Connection(ulong Session, long Pending, bool Delivered);

    internal void Observe(int slot, ulong session)
    {
        if (!connections.TryGetValue(slot, out var current) || current.Session != session)
            connections[slot] = new(session, 0, false);
    }

    internal bool TrySchedule(int slot, ulong session, ulong steamId, out GreetingTicket ticket)
    {
        ticket = default;
        if (steamId == 0 || !connections.TryGetValue(slot, out var current) ||
            current.Session != session || current.Delivered || current.Pending != 0)
            return false;

        ticket = new(slot, session, steamId, ++sequence);
        connections[slot] = current with { Pending = ticket.Sequence };
        return true;
    }

    internal bool Complete(GreetingTicket ticket, bool ready)
    {
        if (!connections.TryGetValue(ticket.Slot, out var current) ||
            current.Session != ticket.Session || current.Pending != ticket.Sequence || current.Delivered)
            return false;

        connections[ticket.Slot] = current with { Pending = 0, Delivered = ready };
        return ready;
    }

    internal void CancelPending(int slot)
    {
        if (connections.TryGetValue(slot, out var current) && !current.Delivered)
            connections.Remove(slot);
    }

    internal void Clear() => connections.Clear();
}
