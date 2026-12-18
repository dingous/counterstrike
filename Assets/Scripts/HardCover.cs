using UnityEngine;

// All navigation and cover checks use room coordinates. Only the Match API
// uses the old station frame, so nothing about the room goes on the wire.
public sealed class HardCover
{
    struct Patrol
    {
        public Vector3 eye, goal, waypoint;
        public float wait, exposed, deadline;
        public bool travelling, seekCover, placed, peek;
        public int taken;
    }
    readonly Patrol[] bots = new Patrol[3];
    readonly Transform[] muzzles = new Transform[3];
    Vector3 shotEye, shotMuzzle, shotDirection;
    public void BindMuzzle(int id, Transform muzzle) => muzzles[-id-1] = muzzle;
    readonly RoomDepth room;
    readonly HouseMap map;
    readonly Vector3 origin, home;
    readonly Quaternion heading, inverse;
    readonly Camera camera;
    float nextSpawn;
    int revision;
    public bool UsesDepth { get; }
    public int Capacity { get; private set; }
    public float ShotRange { get; private set; }
    public float BlockedUntil { get; private set; }
    float EyeY => room.EyeOffset(Vector3.zero);

    public HardCover(RoomDepth depth, Vector3 position, Quaternion rotation, Vector3 playerHome,
        bool useDepth = true, Camera cam = null)
    {
        room = depth;
        origin = position;
        heading = rotation;
        inverse = Quaternion.Inverse(rotation);
        home = playerHome;
        camera = cam;
        UsesDepth = useDepth;
        map = new HouseMap(depth, position, useDepth);
        revision = depth.MapVersion;
    }

    public Vector3 World(Vector3 pos) => origin + heading * (pos - home);
    Vector3 Local(Vector3 pos) => home + inverse * (pos - origin);
    static float GroundSq(Vector3 a, Vector3 b)
    {
        var d = a-b;
        return d.x*d.x + d.z*d.z;
    }
    bool Separate(int index, Vector3 p)
    {
        for (int i=0; i<bots.Length; i++)
            if (i != index && bots[i].placed && GroundSq(bots[i].eye,p) < .54f*.54f) return false;
        return true;
    }

    bool Clear(Vector3 p) => !UsesDepth || room.Clear(p) && !map.Hidden(room.CameraPosition,p);
    public bool Visible(Pilot bot) => Supported(bot) && Clear(World(bot.pos));
    public bool Peeking(Pilot bot) => bots[-bot.id-1].peek && bots[-bot.id-1].travelling;
    public bool Supported(Pilot bot) => bots[-bot.id-1].placed;

    // Even floor-only play must give the player a visible target to interrupt.
    public bool InSight(Pilot bot)
    {
        var eye = World(bot.pos);
        if (camera == null) return room.InView(eye);
        var at = camera.WorldToViewportPoint(eye);
        return at.z > 0 && at.x > .04f && at.x < .96f && at.y > .08f && at.y < .92f;
    }

    bool Spawn(int index, Camera cam)
    {
        var observer = room.CameraPosition;
        float best = float.NegativeInfinity;
        Vector3 choice = default;
        // Sample a bounded subset even in a large house. Prefer open floor
        // in front of the player. Looking at the floor need not show the head.
        int stride = Mathf.Max(1,map.Count/480);
        for (int i=Random.Range(0,stride); i<map.Count; i+=stride)
        {
            var p = map.Cell(i);
            float d = GroundSq(p,observer);
            if (d < 1.35f*1.35f || d > 24 || !Separate(index,p)) continue;
            var screen = cam.WorldToViewportPoint(p + Vector3.up*.65f);
            if (screen.z < .1f || screen.x < .04f || screen.x > .96f) continue;
            p.y = EyeY;
            float score = -Mathf.Abs(d-8) - Mathf.Abs(screen.x-.5f)*4;
            if (score <= best) continue;
            if (UsesDepth)
            {
                var chest = p - Vector3.up*.35f;
                var lower = p - Vector3.up*1.1f;
                if (map.Hidden(observer,p) || map.Hidden(observer,chest)) continue;
                if (room.InView(p) && !room.Clear(p) || room.InView(chest) && !room.Clear(chest)) continue;
                if (!room.InView(p) && !room.InView(chest) && !room.Clear(lower)) continue;
            }
            if (!room.Supports(p,.17f)) continue;
            best = score;
            choice = p;
        }
        if (float.IsNegativeInfinity(best)) return false;
        bots[index] = new Patrol { eye=choice, placed=true, wait=.2f+index*.35f, seekCover=true };
        return true;
    }

    public bool Scan(Camera cam)
    {
        if (!room.FloorReady || UsesDepth && !room.Fresh) return false;
        map.Refresh();
        Capacity = 0;
        System.Array.Clear(bots,0,bots.Length);
        while (Capacity < bots.Length && Spawn(Capacity,cam)) Capacity++;
        return Capacity > 0;
    }

    public void Refresh(Match match)
    {
        int window = map.WindowVersion;
        map.Refresh();
        if (revision != room.MapVersion)
        {
            revision = room.MapVersion;
            System.Array.Clear(bots,0,bots.Length);
        }
        if (!room.FloorReady || UsesDepth && !room.Fresh) return;
        for (int i=0;i<Capacity;i++)
        {
            ref var b = ref bots[i];
            if (!b.placed) continue;
            if (window != map.WindowVersion)
            {
                b.travelling = false;
                b.wait = .08f*i;
                b.exposed = 0;
            }
            b.eye.y = EyeY;
            if (!map.Walkable(b.eye) || !room.Supports(b.eye,.15f))
            {
                b.placed = false;
                continue;
            }
            match.Find(-i-1).pos = Local(b.eye);
        }
        if (camera == null || Time.unscaledTime < nextSpawn) return;
        nextSpawn = Time.unscaledTime + .65f;
        for (int i=0; i<bots.Length; i++)
        {
            if (bots[i].placed) continue;
            if (Spawn(i,camera))
            {
                var p = match.Find(-i-1) ?? match.Join(-i-1);
                Capacity = Mathf.Max(i+1,Capacity);
                Place(p);
            }
            break;
        }
    }

    public void Place(Pilot bot)
    {
        ref var b = ref bots[-bot.id-1];
        b.travelling = false;
        b.taken = bot.taken;
        b.exposed = 0;
        if (b.placed) bot.pos = Local(b.eye);
    }

    public void Capture(Vector3 eye, Vector3 aim, Vector3? muzzle = null)
    {
        if (!UsesDepth) return;
        shotEye = eye;
        shotMuzzle = muzzle ?? eye;
        shotDirection = aim;
        ShotRange = room.Fresh ? Mathf.Max(0, room.Range(eye + aim * 3f) - .075f) : 0;
        BlockedUntil = 0;
    }

    public bool Blocks(float distance)
    {
        if (!UsesDepth) return false;
        var target = shotEye + shotDirection * distance;
        if (ShotRange >= distance && !map.Hidden(shotEye,target) &&
            !map.Hidden(shotEye,shotMuzzle) && !map.Hidden(shotMuzzle,target)) return false;
        BlockedUntil = Time.unscaledTime + .42f;
        return true;
    }

    bool Concealed(Vector3 p)
    {
        var observer = room.CameraPosition;
        var chest = p - Vector3.up*.35f;
        var side = Vector3.Cross(Vector3.up,p-observer).normalized*.22f;
        return map.Hidden(observer,p) && map.Hidden(observer,chest) &&
            map.Hidden(observer,chest-side) && map.Hidden(observer,chest+side);
    }

    bool Plan(int index, ref Patrol b)
    {
        b.peek = false;
        if (UsesDepth && !b.seekCover && Concealed(b.eye))
        {
            // Before a long patrol, try a short supported step around either edge.
            var lateral = Vector3.Cross(Vector3.up,room.CameraPosition-b.eye).normalized;
            for (int n=2;n<=5;n++)
            for (int side=-1;side<=1;side+=2)
            {
                var edge = b.eye + lateral*(side*n*.18f);
                if (GroundSq(edge,room.CameraPosition)<1.2f || !Separate(index,edge) ||
                    !map.CanWalk(b.eye,edge) || !room.Supports(edge,.17f) || !Clear(edge)) continue;
                b.goal = b.waypoint = edge;
                b.deadline = 2;
                b.peek = b.seekCover = true;
                return true;
            }
        }
        int candidates = map.ReachableFrom(b.eye);
        if (candidates < 2) return false;
        var observer = room.CameraPosition;
        float best = float.NegativeInfinity;
        int start = Random.Range(0,candidates);
        int stride = Mathf.Max(1,(candidates+95)/96);
        for (int n=0; n<candidates; n+=stride)
        {
            var p = map.ReachableCell((n+start)%candidates);
            p.y = EyeY;
            float distance = GroundSq(p,b.eye);
            float player = GroundSq(p,observer);
            if (distance < .16f || player < 1.2f || !Separate(index,p)) continue;
            // Prefer cover on retreat, then a firing position. Unseen areas
            // stay in the patrol pool, including previously scanned rooms.
            float score = Random.value * 2 - Mathf.Abs(Mathf.Sqrt(distance)-3)*.35f;
            if (UsesDepth && b.seekCover && Concealed(p)) score += 8;
            else if (!b.seekCover && Clear(p)) score += 6;
            if (player > 64) score -= Mathf.Sqrt(player)*.3f;
            if (score <= best) continue;
            best = score;
            b.goal = p;
        }
        if (float.IsNegativeInfinity(best) || !map.NextStep(b.eye,b.goal,out b.waypoint)) return false;
        b.deadline = 14;
        b.seekCover = !b.seekCover;
        return true;
    }

    public bool MoveAndAim(Pilot bot, float dt, bool holdAim = false)
    {
        int index = -bot.id-1;
        ref var b = ref bots[index];
        if (!b.placed || !room.FloorReady || (UsesDepth && !room.Fresh))
        {
            b.exposed = 0;
            return false;
        }
        if (b.taken != bot.taken)
        {
            b.taken = bot.taken;
            b.travelling = false;
            b.seekCover = true;
            b.wait = 0;
        }
        if (!holdAim && !b.travelling && (b.wait -= dt) <= 0)
        {
            b.travelling = Plan(index,ref b);
            b.wait = .35f;
        }
        if (b.travelling)
        {
            b.exposed = 0;
            b.waypoint.y = b.eye.y;
            var next = Vector3.MoveTowards(b.eye,b.waypoint,.92f*Mathf.Min(dt,.1f));
            if ((b.deadline -= dt) <= 0 || !Separate(index,next) ||
                GroundSq(next,room.CameraPosition) < .72f && GroundSq(next,room.CameraPosition) < GroundSq(b.eye,room.CameraPosition) ||
                !map.CanWalk(b.eye,next) || !room.Supports(next,.15f))
            {
                b.travelling = false;
                return false;
            }
            b.eye = next;
            bot.pos = Local(next);
            if (next == b.waypoint)
            {
                if (GroundSq(next,b.goal) < .01f || !map.NextStep(next,b.goal,out b.waypoint))
                {
                    b.travelling = false;
                    b.wait = Random.Range(1f,2.1f);
                }
            }
            return false;
        }
        var muzzle = muzzles[index];
        bool clear = Clear(b.eye);
        if (UsesDepth && clear)
        {
            // Never infer muzzle visibility from the bot's head alone.
            // Flash itself is inactive between shots. Check the weapon root.
            clear = muzzle && muzzle.parent && muzzle.parent.gameObject.activeInHierarchy &&
                Clear(muzzle.position) && !map.Hidden(b.eye,muzzle.position);
        }
        b.exposed = clear ? b.exposed + dt : 0;
        return b.exposed >= .45f;
    }
}
