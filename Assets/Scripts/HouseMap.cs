using System;
using UnityEngine;

// A local, single-storey map. The grid never rotates with the phone. Cells,
// links and work queues fit in ushort and are reused for the whole session.
public sealed class HouseMap
{
    const int Side = 192, Size = Side * Side;
    const float Pitch = .18f, Radius = 6f;
    const int Reach = 33, Span = Reach * 2 + 1;
    readonly RoomDepth room;
    readonly bool useDepth;
    bool firstScan;
    Vector3 corner;
    float floor;
    int revision, sample = -1, cursor;

    // Each occupied bit is a 22 cm vertical slice. A tabletop blocks travel
    // without concealing a standing head. No camera image is retained.
    readonly byte[] occupied = new byte[Size], missed = new byte[Size];
    readonly byte[] hit = new byte[Size], free = new byte[Size];
    readonly byte[] clearance = new byte[Size];
    readonly bool[] supported = new bool[Size];
    readonly ushort[] cells = new ushort[Size], slots = new ushort[Size];
    readonly ushort[] queue = new ushort[Size], parent = new ushort[Size];
    readonly ushort[] visited = new ushort[Size];
    ushort search;
    int touched;
    public int Count { get; private set; }
    public int WindowVersion { get; private set; }

    public HouseMap(RoomDepth room, Vector3 origin, bool useDepth = true)
    {
        this.room = room;
        this.useDepth = useDepth;
        Reset(origin);
    }

    void Reset(Vector3 origin)
    {
        WindowVersion++;
        corner = origin - new Vector3(Side * Pitch * .5f, 0, Side * Pitch * .5f);
        floor = room.EyeOffset(Vector3.zero) - Pilot.EyeHeight;
        revision = room.MapVersion;
        sample = -1;
        firstScan = true;
        cursor = Count = 0;
        Array.Clear(supported, 0, Size);
        Array.Clear(occupied, 0, Size);
        Array.Clear(missed, 0, Size);
        Array.Clear(clearance, 0, Size);
        Array.Clear(slots, 0, Size);
    }

    // Translate storage by whole cells. Copy rows in the direction that
    // preserves unread data. Array.Copy supports overlap within each row.
    static void Slide(Array data, int dx, int dz)
    {
        int left = Mathf.Max(0,-dx), width = Side - Mathf.Abs(dx);
        for (int i=0;i<Side;i++)
        {
            int z = dz < 0 ? Side-1-i : i;
            int start = z*Side;
            if ((uint)(z+dz) >= Side) { Array.Clear(data,start,Side); continue; }
            Array.Copy(data,start+dz*Side+left+dx,data,start+left,width);
            if (dx < 0) Array.Clear(data,start,left);
            if (dx > 0) Array.Clear(data,start+width,dx);
        }
    }

    static int Shift(float metres)
    {
        const int block = 32;
        int offset = Mathf.FloorToInt(metres / Pitch) - Side/2;
        return Mathf.Abs(offset) < Side/2-Reach-3 ? 0 : Mathf.RoundToInt(offset/(float)block)*block;
    }

    void Follow(Vector3 eye)
    {
        int dx = Shift(eye.x-corner.x), dz = Shift(eye.z-corner.z);
        if (dx == 0 && dz == 0) return;
        if (Mathf.Abs(dx)>=Side || Mathf.Abs(dz)>=Side) { Reset(eye); return; }
        Slide(supported,dx,dz);
        Slide(occupied,dx,dz);
        Slide(missed,dx,dz);
        corner += new Vector3(dx*Pitch,0,dz*Pitch);
        WindowVersion++;
        Count = 0;
        Array.Clear(slots,0,Size);
        Array.Clear(clearance,0,Size);
        Array.Clear(visited,0,Size);
        // Rebuild margins so a discarded wall never leaves a phantom edge.
        for (int id=0;id<Size;id++)
        {
            if (occupied[id]!=0) Pad(id,1);
            if (supported[id]) UpdateSlot(id);
        }
    }

    int Index(Vector3 p)
    {
        int x = Mathf.FloorToInt((p.x - corner.x) / Pitch);
        int z = Mathf.FloorToInt((p.z - corner.z) / Pitch);
        return (uint)x < Side && (uint)z < Side ? z * Side + x : -1;
    }

    Vector3 Center(int id) => new Vector3(corner.x + (id % Side + .5f) * Pitch,
        floor, corner.z + (id / Side + .5f) * Pitch);

    public Vector3 Cell(int index) => Center(cells[index]);
    public bool Observed(Vector3 point)
    {
        int id = Index(point);
        return id >= 0 && supported[id];
    }

    public bool Walkable(Vector3 point)
    {
        int id = Index(point);
        return id >= 0 && slots[id] != 0;
    }

    // Keep a dense list for bot destination selection. Slot zero means absent.
    void UpdateSlot(int id)
    {
        if (supported[id] && clearance[id] == 0)
        {
            if (slots[id] != 0) return;
            cells[Count++] = (ushort)id;
            slots[id] = (ushort)Count;
        }
        else if (slots[id] != 0)
        {
            int index = slots[id] - 1;
            ushort last = cells[--Count];
            cells[index] = last;
            slots[last] = slots[id];
            slots[id] = 0;
        }
    }

    public void Refresh()
    {
        if (revision != room.MapVersion) Reset(room.CameraPosition);
        if (!room.FloorReady) return;
        float height = room.EyeOffset(Vector3.zero) - Pilot.EyeHeight;
        if (Mathf.Abs(floor - height) > .2f) Reset(room.CameraPosition);
        floor = height;
        Follow(room.CameraPosition);
        if (useDepth && sample != room.SampleVersion && room.Fresh)
        {
            sample = room.SampleVersion;
            ObserveDepth();
        }

        // Seed all potential spawn positions immediately. Thereafter spread
        // footprint checks across frames. RoomDepth retains offscreen patches.
        int anchor = Index(room.CameraPosition);
        if (anchor < 0) return;
        int budget = firstScan || Application.isEditor ? Span * Span : 160;
        firstScan = false;
        for (int i = 0; i < budget; i++)
        {
            cursor = (cursor + 137) % (Span * Span);
            int dx = cursor % Span - Reach, dz = cursor / Span - Reach;
            if (dx * dx + dz * dz > Reach * Reach) continue;
            int x = anchor % Side + dx, z = anchor / Side + dz;
            if ((uint)x >= Side || (uint)z >= Side) continue;
            int id = z * Side + x;
            bool known = room.Supports(Center(id), .17f);
            if (supported[id] == known) continue;
            supported[id] = known;
            UpdateSlot(id);
        }
    }

    int Band(float y)
    {
        int band = Mathf.FloorToInt((y - floor - .12f) / .22f);
        return (uint)band < 8 ? 1 << band : 0;
    }

    void Mark(Vector3 point, bool surface)
    {
        int id = Index(point), band = Band(point.y);
        if (id < 0 || band == 0) return;
        if ((hit[id] | free[id]) == 0) queue[touched++] = (ushort)id;
        if (surface) hit[id] |= (byte)band;
        else free[id] |= (byte)band;
    }

    void ObserveDepth()
    {
        Vector3 eye = room.SamplePosition;
        touched = 0;
        for (int v = 1; v < 24; v++)
        for (int u = 1; u < 32; u++)
        {
            var end = room.SamplePoint(u / 32f, v / 24f, out bool valid);
            if (!valid) continue;
            Vector3 ray = end - eye;
            float length = ray.magnitude;
            if (!(length > .12f)) continue;
            if (length <= Radius) Mark(end, true);
            Vector3 direction = ray / length;
            float limit = Mathf.Min(Radius, length - Pitch);
            for (float d = .12f; d < limit; d += Pitch * .65f)
                Mark(eye + direction * d, false);
        }

        for (int k = 0; k < touched; k++)
        {
            int id = queue[k];
            int before = occupied[id];
            // Only two independent observations THROUGH a surface can
            // remove it. Missing readings and occluded rooms do not count.
            int empty = free[id] & ~hit[id];
            occupied[id] = (byte)((before | hit[id]) & ~(empty & missed[id]));
            missed[id] = (byte)((missed[id] | empty) & occupied[id] & ~hit[id]);
            free[id] = hit[id] = 0;
            if ((before == 0) == (occupied[id] == 0)) continue;
            // Pad the surface by a cell for the shoulders. Use a count so
            // removing one obstacle never clears its neighbour's margin.
            Pad(id,before == 0 ? 1 : -1);
        }
    }

    void Pad(int id, int delta)
    {
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int x = id % Side + dx, z = id / Side + dz;
            if ((uint)x >= Side || (uint)z >= Side) continue;
            int near = z * Side + x;
            clearance[near] = (byte)(clearance[near] + delta);
            UpdateSlot(near);
        }
    }

#if UNITY_EDITOR
    // A full-width partition crossing the scanned disk, with a 90 cm door.
    internal void SimulateDoor(bool open)
    {
        int row = Index(Vector3.forward * 2f) / Side;
        for (int x=0;x<Side;x++)
        {
            int id = row*Side+x;
            bool wall = !open || Mathf.Abs(x-Side/2)>2;
            if ((occupied[id]!=0)==wall) continue;
            occupied[id] = wall ? byte.MaxValue : (byte)0;
            Pad(id,wall ? 1 : -1);
        }
    }
#endif

    public bool Hidden(Vector3 observer, Vector3 target)
    {
        Vector3 ray = target - observer;
        int n = Mathf.CeilToInt(ray.magnitude / (Pitch * .45f));
        for (int i = 1; i < n; i++)
        {
            Vector3 p = observer + ray * (i / (float)n);
            int id = Index(p);
            if (id >= 0 && (occupied[id] & Band(p.y)) != 0) return true;
        }
        return false;
    }

    // Traverse every cell crossed by the segment. At exact diagonal corners
    // both side cells must also be passable. Y is deliberately ignored.
    public bool CanWalk(Vector3 start, Vector3 end)
    {
        int id = Index(start), goal = Index(end);
        if (id < 0 || goal < 0 || slots[id] == 0 || slots[goal] == 0) return false;
        int x = id % Side, z = id / Side;
        int gx = goal % Side, gz = goal / Side;
        int sx = gx > x ? 1 : -1, sz = gz > z ? 1 : -1;
        float dx = Mathf.Abs(end.x - start.x), dz = Mathf.Abs(end.z - start.z);
        float tx = Mathf.Abs(corner.x + (x + (sx > 0 ? 1 : 0)) * Pitch - start.x) * dz;
        float tz = Mathf.Abs(corner.z + (z + (sz > 0 ? 1 : 0)) * Pitch - start.z) * dx;
        while (x != gx || z != gz)
        {
            bool stepX = x != gx && (z == gz || tx <= tz);
            bool stepZ = z != gz && (x == gx || tz <= tx);
            if (stepX && stepZ && (slots[id + sx] == 0 || slots[id + sz * Side] == 0)) return false;
            if (stepX) { x += sx; tx += Pitch * dz; }
            if (stepZ) { z += sz; tz += Pitch * dx; }
            id = z * Side + x;
            if (slots[id] == 0) return false;
        }
        return true;
    }

    void Visit(int from, int to, ref int tail)
    {
        if (visited[to] == search || slots[to] == 0) return;
        visited[to] = search;
        parent[to] = (ushort)from;
        queue[tail++] = (ushort)to;
    }

    // Sample only cells connected to the bot. Bound work even when a large
    // portion of the rolling window has already been mapped.
    public int ReachableFrom(Vector3 start)
    {
        int first = Index(start);
        if (first < 0 || slots[first]==0) return 0;
        return Flood(first,-1,4096);
    }
    public Vector3 ReachableCell(int index) => Center(queue[index]);

    public bool NextStep(Vector3 start, Vector3 goal, out Vector3 step)
    {
        step = start;
        if (!Walkable(start) || !Walkable(goal)) return false;
        goal.y = floor;
        if (CanWalk(start, goal)) { step = goal; return true; }

        // Flood backwards from the goal. Cardinal edges avoid cutting
        // through door frames. Smooth only the visible prefix of the path.
        int first = Index(start), last = Index(goal);
        Flood(last,first,Size);
        if (visited[first] != search) return false;
        int next = first;
        for (int k = 0; next != last && k < 16; k++)
        {
            next = parent[next];
            var p = Center(next);
            if (!CanWalk(start, p)) break;
            step = p;
        }
        return true;
    }

    int Flood(int seed, int stop, int budget)
    {
        if (search == ushort.MaxValue) { Array.Clear(visited, 0, Size); search = 0; }
        search++;
        int tail = 1;
        visited[seed] = search;
        queue[0] = (ushort)seed;
        for (int k=0;k<tail && k<budget && (stop<0 || visited[stop]!=search);k++)
        {
            int id = queue[k];
            if (id % Side != 0) Visit(id, id - 1, ref tail);
            if (id % Side != Side - 1) Visit(id, id + 1, ref tail);
            if (id >= Side) Visit(id, id - Side, ref tail);
            if (id < Size - Side) Visit(id, id + Side, ref tail);
        }
        return tail;
    }
}
