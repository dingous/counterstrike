using UnityEngine;

// Solo only. Lane endpoints stay in the original tracked room, independent of the phone's yaw.
public sealed class HardCover
{
    struct Lane
    {
        public Vector3 hide, peek;
        public float timer, exposed;
        public bool movingOut, sheltered;
    }
    readonly Lane[] lanes = new Lane[3];
    readonly RoomDepth room;
    readonly Vector3 origin;
    readonly Quaternion heading;
    readonly Vector3 home;
    public int Shelters { get; private set; }
    public float ShotRange { get; private set; }
    public float BlockedUntil { get; private set; }

    public HardCover(RoomDepth depth, Vector3 position, Quaternion rotation, Vector3 playerHome)
    {
        room = depth;
        origin = position;
        heading = rotation;
        home = playerHome;
    }

    public Vector3 World(Vector3 pos) => origin + heading * (pos - home);

    // Search the three sectors for a visible shooting position next to a nearer surface.
    // A solid wall is a range limit, not a hiding place without a way back out.
    public bool Scan(Camera camera)
    {
        float y = room.EyeOffset(origin);
        Shelters = 0;
        float half = Mathf.Clamp(.88f / Mathf.Abs(camera.projectionMatrix.m00), .32f, 1.1f);
        for (int i = 0; i < lanes.Length; i++)
        {
            float center = (i == 0 ? 0 : i == 1 ? -1 : 1) * half * .67f;
            float best = -1;
            bool sheltered = false;
            for (int j = -5; j <= 5; j++)
            {
                float slope = center + j * half * .047f;
                for (float z = 4.5f; z >= 1.49f; z -= .25f)
                {
                    var peek = home + new Vector3(slope*z, y, z);
                    var eye = World(peek);
                    var chest = eye - Vector3.up * .35f;
                    var side = heading * Vector3.right;
                    if (!room.Clear(eye) || !room.Clear(chest) ||
                        !room.Clear(chest - side*.13f) || !room.Clear(chest + side*.13f)) continue;
                    float score = z - .14f * Mathf.Abs(j);
                    if (score > best)
                    {
                        best = score;
                        lanes[i].hide = lanes[i].peek = peek;
                    }
                    for (int sign = -1; sign <= 1; sign += 2)
                    for (int step = 1; step <= 6; step++)
                    {
                        float dx = sign * step * .16f;
                        if (Mathf.Abs(slope + dx/z - center) > half*.34f) break;
                        Vector3 hide = peek + Vector3.right * dx;
                        Vector3 head = World(hide);
                        float front = room.Range(head);
                        float body = room.Range(head - Vector3.up*.35f);
                        if (front < .45f || body < .45f) continue;
                        float gap = (head-origin).magnitude - front;
                        if (gap < .22f || (head-Vector3.up*.35f-origin).magnitude - body < .2f) continue;
                        // Prefer an edge wide enough to hide the shoulders as well as the face.
                        float margin = room.Clear(head - side*.14f) || room.Clear(head + side*.14f) ? 0 : 2;
                        float value = score + 10 + margin - Mathf.Abs(dx) - Mathf.Abs(gap-.5f);
                        if (value <= best) continue;
                        best = value;
                        lanes[i].hide = hide;
                        lanes[i].peek = peek;
                        sheltered = true;
                    }
                    break;
                }
            }
            if (best < 0) return false;
            lanes[i].sheltered = sheltered;
            if (sheltered) Shelters++;
            else
            {
                // An open lane still allows a short strafe, never a fabricated obstacle.
                var peek = lanes[i].peek;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var step = peek + Vector3.right * sign * .35f;
                    if (Mathf.Abs(step.x / (step.z-home.z) - center) > half*.32f ||
                        !room.Clear(World(step)) || !room.Clear(World(step)-Vector3.up*.35f)) continue;
                    lanes[i].hide = step;
                    break;
                }
            }
            lanes[i].timer = .55f + i*.55f;
        }
        return true;
    }

    public void Place(Pilot bot) => bot.pos = lanes[-bot.id-1].hide;

    public void AlignFloor(Pilot bot, float offset)
    {
        ref Lane lane = ref lanes[-bot.id-1];
        lane.hide.y = lane.peek.y = bot.pos.y = home.y + offset;
    }

    public void Capture(Vector3 eye, Vector3 aim)
    {
        ShotRange = room.Fresh ? Mathf.Max(0, room.Range(eye + aim * 3f) - .075f) : 0;
        BlockedUntil = 0;
    }

    public bool Blocks(float distance)
    {
        if (ShotRange >= distance) return false;
        BlockedUntil = Time.unscaledTime + .42f;
        return true;
    }

    public bool Visible(Pilot bot) => room.Clear(World(bot.pos));

    public bool MoveAndAim(Pilot bot, float dt)
    {
        ref Lane lane = ref lanes[-bot.id-1];
        var destination = lane.movingOut ? lane.peek : lane.hide;
        bot.pos = Vector3.MoveTowards(bot.pos, destination, dt * 1.05f);
        if (bot.pos == destination && (lane.timer -= dt) <= 0)
        {
            lane.movingOut = !lane.movingOut;
            lane.timer = lane.movingOut ? Random.Range(1.25f,2.1f) : Random.Range(.75f,1.6f);
        }
        var muzzle = World(bot.pos) - Vector3.up * .14f - heading * Vector3.right * .14f;
        bool clear = (!lane.sheltered || lane.movingOut) && Visible(bot) && room.Clear(muzzle);
        lane.exposed = clear ? lane.exposed + dt : 0;
        return lane.exposed >= .45f;
    }
}
