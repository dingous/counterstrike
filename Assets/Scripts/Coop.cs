using UnityEngine;

// The host owns the team counters. Summing current players' scores would
// silently lose progress whenever a teammate disconnects.
public sealed class Coop
{
    public const int Waves = 3, Goal = Waves * 2, MaxLosses = 4;
    public const int Flag = 1 << 29;
    public int kills { get; private set; }
    public int losses { get; private set; }
    public int wave => Mathf.Min(Waves, 1 + kills / 2);
    public bool waiting { get; private set; } = true;

    internal static bool CanJoin(Match match, int id)
    {
        if (match.Over || id < -2 || match.Find(id) != null) return false;
        if (id < 0) return true;
        int humans = 0;
        foreach (var p in match.players)
            if (p.id >= 0) humans++;
        return humans < 6;
    }

    // A reconnect reservation at the relay is not an active teammate.
    internal static bool Active(Pilot pilot) => Time.time - pilot.seen <= 3f;

    internal void CheckTeam(Match match)
    {
        int humans = 0;
        foreach (var p in match.players)
            if (p.id >= 0 && Active(p)) humans++;
        bool hold = humans < 2 || match.Find(-1) == null || match.Find(-2) == null;
        if (hold == waiting) return;
        waiting = hold;
        match.dirty = true;
        if (!hold)
            foreach (var p in match.players)
                if (p.id < 0) p.cooldown = Mathf.Max(p.cooldown, 1.8f);
    }

    internal void Eliminated(Match match, Pilot victim)
    {
        // AFS2 requires the winner to be a current player. The host and the
        // first bot are permanent representatives of their respective teams.
        if (victim.id < 0)
        {
            if (++kills == Goal) match.winner = 0;
        }
        else if (++losses == MaxLosses) match.winner = -1;
    }

    // Only for the host's otherwise unused trigger field in AFS2 snapshots.
    // Bits 0..2 = kills, 3..5 = losses, 6 = waiting. No new relay payload.
    public int Encode() => Flag | kills | (losses << 3) | (waiting ? 64 : 0);

    public static Coop Decode(int value, Coop reuse = null)
    {
        int wins = value & 7, deaths = (value >> 3) & 7;
        if ((value & ~127) != Flag || wins > Goal || deaths > MaxLosses ||
            (wins == Goal || deaths == MaxLosses) && ((value & 64) != 0 || wins == Goal && deaths == MaxLosses))
            return null;
        var state = reuse ?? new Coop();
        state.kills = wins;
        state.losses = deaths;
        state.waiting = (value & 64) != 0;
        return state;
    }
}
