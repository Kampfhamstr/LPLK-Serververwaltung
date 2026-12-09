namespace LPLK_Weapons;

internal sealed class PistolVote
{
    internal const int Seconds = 30;
    private readonly HashSet<ulong> electorate = [];
    private readonly Dictionary<ulong, bool> ballots = [];

    internal bool WarmupOffered { get; private set; }
    internal bool FirstRoundOffered { get; private set; }
    internal bool Accepted { get; private set; }
    internal bool Active { get; private set; }
    internal bool Warmup { get; private set; }
    internal long Deadline { get; private set; }
    internal int Serial { get; private set; }
    internal int Yes { get; private set; }
    internal int No { get; private set; }

    internal static bool MayOffer(bool warmup,int completedRounds)=>!warmup&&completedRounds==0;
    internal static bool EligibleTeam(int team) => team is 1 or 2 or 3;

    internal bool Start(bool warmup, IEnumerable<ulong> players, long now)
    {
        if (Accepted || Active || (warmup ? WarmupOffered || FirstRoundOffered : FirstRoundOffered))
            return false;

        electorate.Clear();
        electorate.UnionWith(players.Where(id => id != 0));
        if (electorate.Count == 0) return false;

        if (warmup) WarmupOffered = true;
        else FirstRoundOffered = true;
        Warmup = warmup;
        Active = true;
        Deadline = now + Seconds * 1000L;
        ballots.Clear();
        Yes = No = 0;
        Serial++;
        return true;
    }

    internal bool MayVote(ulong id) => Active && electorate.Contains(id) && !ballots.ContainsKey(id);

    internal void Admit(ulong id)
    {
        if (Active && id != 0) electorate.Add(id);
    }

    internal bool Cast(ulong id, bool yes, long now, int serial)
    {
        if (serial != Serial || now >= Deadline || !MayVote(id)) return false;
        ballots.Add(id, yes);
        return true;
    }

    internal bool Finish(IEnumerable<ulong> players, long now, bool force)
    {
        if (!Active || (!force && now < Deadline)) return false;
        var present = players.ToHashSet();
        Yes = ballots.Count(vote => vote.Value && present.Contains(vote.Key));
        No = ballots.Count(vote => !vote.Value && present.Contains(vote.Key));
        Accepted = Yes > No;
        Cancel();
        return true;
    }

    internal void Cancel()
    {
        Active = false;
        Deadline = 0;
        electorate.Clear();
        ballots.Clear();
        Serial++;
    }

    internal void Restore(bool warmupOffered, bool firstRoundOffered, bool accepted)
    {
        Cancel();
        WarmupOffered = warmupOffered;
        FirstRoundOffered = firstRoundOffered;
        Accepted = accepted;
        Yes = No = 0;
    }

    internal void SetByAdmin(bool enabled)
    {
        // An explicit admin choice replaces any pending vote and consumes both
        // automatic offers for this map. Stale vote callbacks cannot undo it.
        Restore(true, true, enabled);
    }
}
