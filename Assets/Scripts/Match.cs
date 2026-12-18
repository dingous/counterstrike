using System;
using System.Collections.Generic;
using UnityEngine;

// Each station faces the centre. The device's initial horizontal heading maps
// to that direction, so players never have to aim at one another in real life.
[Serializable]
public class Pilot
{
    [NonSerialized] public float baseline;
    [NonSerialized] public int sight;
    public const float EyeHeight = 1.64f;
    public int id, station, hp = 100, ammo = 17, score, hits, shots;
    public int taken, attacker, loss, victim, dealt, remaining, life;
    // The host increments life on respawn. Include the current death immediately.
    public int Deaths => life + (hp <= 0 ? 1 : 0);
    public float reload, respawn;
    public Vector3 pos;
    [NonSerialized] public float seen, cooldown;
    [NonSerialized] public int seq, trigger, magazine;
    public Quaternion Facing => Quaternion.Euler(0, station * 45, 0);
    public Vector3 Home => Facing * (Vector3.back * 2.6f);
    public static string Label(int id) => id < 0 ? "BOT " + (-id) : "P" + (id + 1);
    public string Name => Label(id);
    public const float ReturnDelay = 2.5f;
}

[Serializable]
public partial class Command
{
    public bool paused;
    public float baseline, shotRange;
    public int sight;
    public int seq, trigger, magazine;
    public Vector3 lean, shotLean, aim;
    public int shotTick, life, shotLife;
}

[Serializable]
public partial class Match
{
    public int tick, you, winner = int.MinValue;
    public List<Pilot> players = new List<Pilot>();
    public bool Over => winner != int.MinValue;
    public bool duel;
    public bool spatial;
    [NonSerialized] public Coop coop;
    [NonSerialized] public bool dirty;
    [NonSerialized] public HardCover cover;
    [NonSerialized] public EcoMission eco;
    // Ring of recently transmitted positions. Never let a hit cross a respawn.
    struct Pose
    {
        public int tick, id, life;
        public float time;
        public Vector3 position;
    }
    readonly Pose[,] history = new Pose[8,8];
    public void Record()
    {
        tick++;
        foreach (var p in players)
            history[tick & 7,p.station] = new Pose { tick = tick, id = p.id,
                life = p.hp > 0 ? p.life : -1, position = p.pos, time = Time.unscaledTime };
        dirty = false;
    }
    public Pilot Find(int id)
    {
        foreach (var p in players) if (p.id == id) return p;
        return null;
    }

    static readonly int[] order = {0,4,3,5,2,6,1,7};
    public Pilot Join(int id)
    {
        if (spatial && (id<0 || players.Count>=2)) return null;
        if (duel && (Over || id < 0 || players.Count >= 2)) return null;
        if (coop != null && !Coop.CanJoin(this,id)) return null;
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
        if (Over || eco?.paused == true || cmd == null || cmd.seq <= 0) return;
        if (spatial) { ApplySpatial(id,cmd); return; }
        if (!(cmd.lean.sqrMagnitude <= 1)) return;
        var p = Find(id) ?? Join(id);
        if (p == null || cmd.seq <= p.seq) return;
        p.seen = coop!=null && cmd.paused ? float.NegativeInfinity : Time.time;
        p.seq = cmd.seq;
        bool fire = cmd.trigger > p.trigger, load = cmd.magazine > p.magazine;
        if (fire) p.trigger = cmd.trigger;
        if (load) p.magazine = cmd.magazine;
        if (duelPaused) return;
        if (p.hp <= 0 || cmd.life != p.life || coop!=null && cmd.paused) return;
        p.pos = p.Home + p.Facing * Vector3.ClampMagnitude(cmd.lean, .42f);
        if (p.reload > 0 || coop?.waiting == true) return;
        // A local frame or legacy sender can coalesce both actions. Resolve
        // the single captured ray before the reload. Never infer missing rays.
        if (fire && cmd.shotLife == p.life && p.cooldown <= 0 && p.ammo > 0 &&
            cmd.shotLean.sqrMagnitude <= (cover != null && id == 0 ? float.MaxValue : .177f) && Mathf.Abs(cmd.aim.sqrMagnitude - 1) < .01f)
        {
            dirty = true;
            p.shots++;
            p.cooldown = .21f;
            if (--p.ammo == 0) p.reload = 1.4f;
            var direction = p.Facing * cmd.aim.normalized;
            var origin = p.Home + p.Facing * cmd.shotLean;
            Pilot victim = null;
            float nearest = 10;
            foreach (var other in players)
            {
                if (other == p || other.hp <= 0 || cover != null && !cover.Supported(other)) continue;
                if (coop != null && other.id >= 0) continue;
                var position = other.pos;
                if (id > 0 && cmd.shotTick > 0)
                {
                    var sample = history[cmd.shotTick & 7,other.station];
                    if (sample.tick == cmd.shotTick && Time.unscaledTime - sample.time <= .15f)
                    {
                        if (sample.id != other.id || sample.life != other.life) continue;
                        position = sample.position;
                    }
                }
                Vector3 delta = position - origin;
                if (other.id < 0)
                {
                    if (HitBot(delta, direction, nearest, out float distance))
                    {
                        nearest = distance;
                        victim = other;
                    }
                    continue;
                }
                float depth = Vector3.Dot(delta, direction);
                if (depth <= 0 || depth >= nearest) continue;
                // Drones face the camera. Their wings are wider than their body is tall.
                Vector3 miss = delta - depth * direction;
                float vertical = Vector3.Dot(miss, Vector3.Cross(direction,
                    Vector3.Cross(Vector3.up,direction).normalized));
                float horizontalSq = Mathf.Max(0, miss.sqrMagnitude - vertical * vertical);
                if (horizontalSq / (.28f * .28f) + vertical * vertical / (.155f * .155f) > 1) continue;
                nearest = depth;
                victim = other;
            }
            if (victim != null && (cover == null || !cover.Blocks(nearest))) Damage(p, victim, 34);
        }
        if (load && p.ammo < 17 && p.reload <= 0) { p.reload = 1.4f; dirty = true; }
    }

    // The 1.80 m avatar turns only in yaw. Its origin is at eye level,
    // so intersect its upright plane even when the shooter tilts the phone.
    static bool HitBot(Vector3 delta, Vector3 direction, float nearest, out float distance)
    {
        distance = 0;
        Vector3 normal = Vector3.ProjectOnPlane(delta, Vector3.up).normalized;
        float facing = Vector3.Dot(direction, normal);
        if (facing <= .0001f) return false;
        distance = Vector3.Dot(delta, normal) / facing;
        if (distance <= 0 || distance >= nearest) return false;

        Vector3 offset = direction * distance - delta;
        if (offset.sqrMagnitude <= .16f * .16f) return true;
        if (offset.y > -.12f || offset.y < -Pilot.EyeHeight) return false;
        float halfWidth = offset.y >= -.88f ? .26f : .19f;
        return offset.x * offset.x + offset.z * offset.z <= halfWidth * halfWidth;
    }

    void Damage(Pilot attacker, Pilot target, int amount)
    {
        dirty = true;
        attacker.hits++;
        target.taken++;
        attacker.victim = target.id;
        target.attacker = attacker.id;
        attacker.dealt = target.loss = Mathf.Min(target.hp, amount);
        target.hp -= target.loss;
        attacker.remaining = target.hp;
        eco?.Interrupt(target.id);
        if (target.hp > 0) return;
        target.respawn = Pilot.ReturnDelay;
        attacker.score++;
        if (coop != null) coop.Eliminated(this, target);
        else if (attacker.score >= 5 && eco == null) winner = attacker.id;
    }

    public void Advance(float dt, Lan lan, bool online = false)
    {
        if (Over || eco?.paused == true) return;
        if (coop != null) coop.CheckTeam(this);
        if (eco != null)
        {
            eco.Tick(dt);
            if (eco.won) { winner = 0; dirty = true; return; }
        }
        for (int i = players.Count - 1; i >= 0; i--)
        {
            var p = players[i];
            if (!online && !duel && p.id > 0 && Time.time - p.seen > 6)
            {
                players.RemoveAt(i);
                lan?.Forget(p.id);
                continue;
            }
            if (coop?.waiting == true) continue;
            p.cooldown -= dt;
            if (p.hp <= 0)
            {
                // Only start the shared respawn timer after both enemies fall.
                if (coop != null && p.id < 0 && (coop.kills & 1) != 0) continue;
                p.respawn -= dt;
                if (p.respawn <= 0)
                {
                    p.hp = 100;
                    if (p.id < 0) cover?.Place(p);
                    p.life++;
                    dirty = true;
                    p.ammo = 17;
                    p.reload = 0;
                    p.cooldown = p.id < 0 ? 1.8f : 0;
                }
                continue;
            }
            if (p.reload > 0 && (p.reload -= dt) <= 0) p.ammo = 17;
            if (p.id >= 0) continue;
            bool ready = true;
            bool aiming = eco?.attacker == p.id;
            if (cover != null)
            {
                ready = cover.MoveAndAim(p, dt, aiming);
                if (eco != null && ready) ready = cover.InSight(p);
            }
            else if (!aiming)
            {
                float phase = (eco == null ? Time.time : EcoMission.Duration - eco.remaining) * 1.25f + p.station;
                var goal = p.Home + p.Facing * new Vector3(.55f * Mathf.Sin(phase), 0, 0);
                // Ease back into the side step after holding a two-second warning.
                p.pos = eco == null ? goal : Vector3.MoveTowards(p.pos, goal, .92f * dt);
            }
            if (eco != null)
            {
                if (!eco.Attack(p, ready && p.cooldown <= 0, dt)) continue;
                p.shots++;
                dirty = true;
                if (eco.done) { winner = p.id; return; }
                continue;
            }
            if (!ready || p.cooldown > 0) continue;
            p.cooldown = UnityEngine.Random.Range(1.3f, 2.5f) - .2f * ((coop?.wave ?? 1) - 1);
            Pilot target = null;
            int count = 0;
            foreach (var candidate in players)
                if (candidate.id >= 0 && candidate.hp > 0 && (coop == null || Coop.Active(candidate)) &&
                    UnityEngine.Random.Range(0, ++count) == 0)
                    target = candidate;
            if (target == null) continue;
            p.shots++;
            dirty = true;
            if (UnityEngine.Random.value < .58f) Damage(p, target, 14);
            if (Over) return;
        }
    }
}
