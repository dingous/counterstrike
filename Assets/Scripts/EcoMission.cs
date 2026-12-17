using UnityEngine;

// Local objective. All timers use playable simulation time, including the
// warning and the one-use shield, so they freeze together on tracking loss.
public sealed class EcoMission
{
    public const float Duration = 90f;
    public const float WarningDuration = 2f;
    const float Recharge = 15f;
    public float remaining { get; private set; } = Duration;
    public int integrity { get; private set; } = 3;
    public int energy { get; private set; }
    public float pulse { get; private set; } = 3f;
    public float shield { get; private set; }
    public int blocks { get; private set; }
    public int interruptions { get; private set; }
    public int attacker { get; private set; }
    public bool done => integrity == 0 || remaining <= 0;
    public bool won => done && integrity > 0;
    public bool paused;
    public System.Func<Pilot,bool> inView;
    public float rechargeIn { get; private set; } = Recharge;
    float warning, rest = 3f;

    public float Warning(int botId) => botId == attacker ? warning : 0;

    public bool UsePulse()
    {
        if (paused || done || energy < 1 || pulse > 0) return false;
        energy--;
        pulse = 3f;
        return true;
    }

    public bool UseShield()
    {
        if (paused || done || energy < 1 || shield > 0) return false;
        energy--;
        shield = 5f;
        return true;
    }

    void Release(float delay)
    {
        warning = 0;
        attacker = 0;
        rest = delay;
    }

    internal void Interrupt(int id)
    {
        if (attacker == 0 || id != attacker) return;
        interruptions++;
        Release(remaining > 15 ? 3f : 1.5f);
    }

    internal void Tick(float dt)
    {
        remaining = Mathf.Max(0, remaining - dt);
        pulse = Mathf.Max(0, pulse - dt);
        shield = Mathf.Max(0, shield - dt);
        rest = Mathf.Max(0, rest - dt);
        if (done) { Release(0); return; }
        rechargeIn -= dt;
        while (rechargeIn <= 0)
        {
            rechargeIn += Recharge;
            energy = Mathf.Min(2, energy + 1);
        }
    }

    // One threat at a time. Only count down a warning that was already
    // visible on the preceding frame. A broken sightline resets it in full.
    internal bool Attack(Pilot bot, bool ready, float dt)
    {
        if (rest > 0 || attacker != 0 && attacker != bot.id) return false;
        if (!ready || (inView != null && !inView(bot)))
        {
            if (attacker == bot.id) Release(.5f);
            return false;
        }
        if (attacker == 0)
        {
            if (remaining <= WarningDuration) return false;
            attacker = bot.id;
            warning = WarningDuration;
            return false;
        }
        warning -= dt;
        if (warning > 0) return false;
        Release(remaining > 45 ? 5f : remaining > 15 ? 3f : 1.5f);
        if (shield > 0)
        {
            shield = 0;
            blocks++;
        }
        else integrity--;
        return true;
    }
}
