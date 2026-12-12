namespace LPLK_Maps;

/// <summary>One transition, using monotonic time; a late tick still leaves a full alert window.</summary>
public sealed class MapChangeCountdown
{
    public string? MapId { get; private set; }
    public long Deadline { get; private set; }
    public bool Running => MapId is not null && Deadline > 0;
    public bool AlertSent { get; private set; }
    public int DelaySeconds { get; private set; }
    private int lastSecond = -1;

    public void Prepare(string mapId, int seconds)
    {
        Reset(); MapId = mapId; DelaySeconds = Math.Clamp(seconds, 3, 60);
    }
    public void Start(long now)
    {
        if (MapId is null) return;
        Deadline = now + DelaySeconds * 1000L; AlertSent = false; lastSecond = -1;
    }
    public void Pause()
    {
        Deadline = 0; AlertSent = false; lastSecond = -1;
    }
    public (int? Seconds, bool Alert) Tick(long now)
    {
        if (!Running) return (null, false);
        bool alert = !AlertSent && Deadline - now <= 3000;
        if (alert)
        {
            // Never execute immediately if a stalled game thread skipped the warning boundary.
            Deadline = Math.Max(Deadline, now + 3000); AlertSent = true;
        }
        int seconds = (int)Math.Max(0, (Deadline - now + 999) / 1000);
        if (seconds == lastSecond) return (null, alert);
        lastSecond = seconds;
        return (seconds > 0 ? seconds : null, alert);
    }
    public void Reset()
    {
        MapId = null; Deadline = 0; AlertSent = false; DelaySeconds = 0; lastSecond = -1;
    }
}
