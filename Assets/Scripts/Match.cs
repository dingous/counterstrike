using System;
using System.Collections.Generic;
using UnityEngine;

// Each station faces the centre. The device's initial horizontal heading maps
// to that direction, so players never have to aim at one another in real life.
[Serializable]
public class Pilot
{
    public int id, station, hp = 100, ammo = 17, score, hits, shots;
    public float reload, respawn;
    public Vector3 pos;
    [NonSerialized] public float seen, cooldown;
    [NonSerialized] public int seq, trigger, magazine;
    public Quaternion Facing => Quaternion.Euler(0, station * 45, 0);
    public Vector3 Home => Facing * (Vector3.back * 2.6f);
    public string Name => id < 0 ? "BOT " + (-id) : "P" + (id + 1);
}

[Serializable]
public class Command
{
    public int seq, trigger, magazine;
    public Vector3 lean, aim;
}

[Serializable]
public class Match
{
    public int tick, you, winner = int.MinValue;
    public List<Pilot> players = new List<Pilot>();
    public bool Over => winner != int.MinValue;
    public Pilot Find(int id)
    {
        foreach (var p in players) if (p.id == id) return p;
        return null;
    }

    static readonly int[] order = {0,4,3,5,2,6,1,7};
    public Pilot Join(int id)
    {
        foreach (var slot in order)
        {
            if (players.Exists(p => p.station == slot)) continue;
            var pilot = new Pilot { id = id, station = slot, seen = Time.time, cooldown = id < 0 ? 2f : 0 };
            pilot.pos = pilot.Home;
            players.Add(pilot);
            return pilot;
        }
        return null;
    }

    public void Apply(int id, Command cmd)
    {
        if (cmd == null || cmd.seq <= 0 || !(cmd.lean.sqrMagnitude <= 1) ||
            !(Mathf.Abs(cmd.aim.sqrMagnitude - 1) < .01f)) return;
        var p = Find(id) ?? Join(id);
        if (p == null || cmd.seq <= p.seq) return;
        p.seen = Time.time;
        p.seq = cmd.seq;
        bool fire = cmd.trigger > p.trigger, load = cmd.magazine > p.magazine;
        p.trigger = cmd.trigger;
        p.magazine = cmd.magazine;
        if (Over || p.hp <= 0) return;
        p.pos = p.Home + p.Facing * Vector3.ClampMagnitude(cmd.lean, .42f);
        if (p.reload > 0) return;
        if (load && p.ammo < 17) p.reload = 1.4f;
        else if (fire && p.cooldown <= 0 && p.ammo > 0)
        {
            p.shots++;
            p.cooldown = .21f;
            if (--p.ammo == 0) p.reload = 1.4f;
            var direction = p.Facing * cmd.aim.normalized;
            Pilot victim = null;
            float nearest = 10;
            foreach (var other in players)
            {
                if (other == p || other.hp <= 0) continue;
                Vector3 delta = other.pos - p.pos;
                float depth = Vector3.Dot(delta, direction);
                if (depth <= 0 || depth >= nearest || (delta - depth * direction).sqrMagnitude > .0841f) continue;
                nearest = depth;
                victim = other;
            }
            if (victim != null) Damage(p, victim, 34);
        }
    }

    void Damage(Pilot attacker, Pilot target, int amount)
    {
        attacker.hits++;
        target.hp = Mathf.Max(0, target.hp - amount);
        if (target.hp > 0) return;
        target.respawn = 2.5f;
        if (++attacker.score >= 5) winner = attacker.id;
    }

    public void Advance(float dt, Lan lan)
    {
        if (Over) return;
        for (int i = players.Count - 1; i >= 0; i--)
        {
            var p = players[i];
            if (p.id > 0 && Time.time - p.seen > 6)
            {
                players.RemoveAt(i);
                lan?.Forget(p.id);
                continue;
            }
            p.cooldown -= dt;
            if (p.hp <= 0)
            {
                p.respawn -= dt;
                if (p.respawn <= 0)
                {
                    p.hp = 100;
                    p.ammo = 17;
                    p.reload = 0;
                    p.cooldown = p.id < 0 ? 1.8f : 0;
                }
                continue;
            }
            if (p.reload > 0 && (p.reload -= dt) <= 0) p.ammo = 17;
            if (p.id >= 0) continue;
            float phase = Time.time * 1.25f + p.station;
            p.pos = p.Home + p.Facing * new Vector3(.55f * Mathf.Sin(phase), .24f * Mathf.Cos(phase * 1.5f), 0);
            if (p.cooldown > 0) continue;
            p.cooldown = UnityEngine.Random.Range(1.3f, 2.5f);
            Pilot target = null;
            int count = 0;
            foreach (var candidate in players)
                if (candidate.id >= 0 && candidate.hp > 0 && UnityEngine.Random.Range(0, ++count) == 0)
                    target = candidate;
            if (target != null && UnityEngine.Random.value < .58f) Damage(p, target, 14);
            if (Over) return;
        }
    }
}
