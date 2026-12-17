using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#endif

// A small CPU copy for gameplay. ARCameraBackground uses the full GPU depth texture.
public sealed class RoomDepth
{
    const int LongSide = 129, ShortSide = 73;
    int Width = LongSide, Height = ShortSide;
    readonly ushort[] depth = new ushort[LongSide * ShortSide];
    readonly Camera cam;
    float last = -10;
    public string Reading { get; private set; }
    Vector3 samplePosition;
    public Vector3 SamplePosition => samplePosition;
    public Vector3 CameraPosition => cam.transform.position;
    public int SampleVersion { get; private set; }
    public int MapVersion { get; private set; }
    Quaternion sampleRotation = Quaternion.identity;
    Matrix4x4 projection, unproject;
    Vector3 sampleForward;
    public bool Running { get; private set; }
    public bool HasFloor { get; private set; }
    float floorY = 0;
    public string FloorStatus => HasFloor && FloorReady ? "CHÃO DETECTADO" : "CHÃO • MOSTRE O PISO";
#if UNITY_ANDROID && !UNITY_EDITOR
    public bool FloorReady => trackingRoom && HasFloor && patches.Count > 0;
#else
    public bool FloorReady => true;
#endif
    bool sampling;
    public bool Fresh => sampling && Time.unscaledTime - last < .22f &&
        (cam.transform.position - samplePosition).sqrMagnitude < .01f &&
        Quaternion.Angle(cam.transform.rotation, sampleRotation) < 7f;
#if UNITY_ANDROID && !UNITY_EDITOR
    readonly AROcclusionManager occlusion;
    readonly ARPlaneManager planes;
    public ARPlaneManager Planes => planes;
    readonly System.Collections.Generic.List<Patch> patches = new System.Collections.Generic.List<Patch>(16);
    bool trackingRoom;
    float lastTracked = -1;
    Vector3 previousPosition, previousForward;
    float nextFloor, candidateY;
    int confirmations;
    float next;
    int decimetres;
    Matrix4x4 uv;
    bool mapped;
    double previous = -1;
    int displayWidth, displayHeight;
    ScreenOrientation orientation;

    void CheckDisplay()
    {
        if (displayWidth == Screen.width && displayHeight == Screen.height &&
            orientation == Screen.orientation) return;
        displayWidth = Screen.width;
        displayHeight = Screen.height;
        orientation = Screen.orientation;
        Width = displayWidth < displayHeight ? ShortSide : LongSide;
        Height = displayWidth < displayHeight ? LongSide : ShortSide;
        // The old depth grid and UV transform belong to the previous viewport.
        mapped = false;
        last = -10;
        next = 0;
        decimetres = -1;
        Reading = null;
    }

    void Frame(ARCameraFrameEventArgs frame)
    {
        if (!sampling || !frame.displayMatrix.HasValue) return;
        CheckDisplay();
        // Same row-vector transform as ARCoreBackground.shader.
        uv = frame.displayMatrix.Value.transpose;
        mapped = true;
    }
#endif

    public RoomDepth(Camera camera, GameObject rig)
    {
        cam = camera;
#if UNITY_ANDROID && !UNITY_EDITOR
        planes = rig.AddComponent<ARPlaneManager>();
        planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
        occlusion = cam.gameObject.AddComponent<AROcclusionManager>();
        occlusion.requestedEnvironmentDepthMode = EnvironmentDepthMode.Disabled;
        occlusion.enabled = false;
        cam.GetComponent<ARCameraManager>().frameReceived += Frame;
#endif
    }

    public void Enable(bool on, bool laser = false)
    {
        if (Running == on && sampling == (on || laser)) return;
        Running = on;
        sampling = on || laser;
        last = -10;
        Reading = null;
#if UNITY_ANDROID && !UNITY_EDITOR
        next = 0;
        decimetres = -1;
        mapped = false;
        previous = -1;
        // A rangefinder must never hide a network opponent behind a local wall.
        occlusion.requestedOcclusionPreferenceMode = on ? OcclusionPreferenceMode.PreferEnvironmentOcclusion :
            OcclusionPreferenceMode.NoOcclusion;
        occlusion.requestedEnvironmentDepthMode = sampling ? EnvironmentDepthMode.Fastest : EnvironmentDepthMode.Disabled;
        occlusion.enabled = sampling;
        // No further occlusion frames arrive to clear ARCore's material keyword after stopping.
        if (!on) cam.GetComponent<ARCameraBackground>().material?.DisableKeyword("ARCORE_ENVIRONMENT_DEPTH_ENABLED");
#endif
    }

    public void Refresh(bool tracking)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        // Plane tracking also runs in LAN rooms and on phones without Depth.
        float now = Time.unscaledTime;
        // Freeze immediately on tracking loss. Retain the map across a brief
        // interruption, never across relocalization into a different frame.
        bool poseJump = tracking && ((CameraPosition - previousPosition).sqrMagnitude > .75f * .75f ||
            (now - lastTracked < .15f && Vector3.Dot(cam.transform.forward, previousForward) < -.5f));
        if (lastTracked >= 0 && (now - lastTracked > 1.5f || poseJump))
        {
            ResetMap();
            lastTracked = -1;
        }
        trackingRoom = tracking;
        if (!tracking) confirmations = 0;
        else
        {
            previousPosition = CameraPosition;
            previousForward = cam.transform.forward;
            lastTracked = now;
            if (now >= nextFloor)
            {
                nextFloor = now + .1f;
                RefreshFloor();
            }
        }
#endif
        if (!sampling) return;
        if (!tracking) { last = -10; return; }
#if UNITY_ANDROID && !UNITY_EDITOR
        CheckDisplay();
        if (!mapped || Time.unscaledTime < next) return;
        next = Time.unscaledTime + .075f;
        if (!occlusion.TryAcquireEnvironmentDepthCpuImage(out var image)) return;
        using (image)
        {
            if (image.format != XRCpuImage.Format.DepthUint16 || image.timestamp == previous) return;
            var plane = image.GetPlane(0);
            var bytes = plane.data;
            int count = 0;
            for (int y = 0; y < Height; y++)
            {
                Vector4 row = uv * new Vector4(0, y / (Height - 1f), 1, 0);
                for (int x = 0; x < Width; x++)
                {
                    float u = x / (Width - 1f);
                    int col = (int)((row.x + uv.m00 * u) * image.width);
                    int line = (int)((row.y + uv.m10 * u) * image.height);
                    int index = line * plane.rowStride + col * plane.pixelStride;
                    int mm = (uint)col < image.width && (uint)line < image.height && index >= 0 && index+1 < bytes.Length
                        ? bytes[index] | (bytes[index+1] << 8) : 0;
                    depth[y*Width+x] = (ushort)mm;
                    if (mm > 0) count++;
                }
            }
            previous = image.timestamp;
            CapturePose();
            last = count > depth.Length / 5 ? Time.unscaledTime : -10;
            int distance = (depth[(Height/2)*Width + Width/2] + 50) / 100;
            if (distance != decimetres)
            {
                decimetres = distance;
                Reading = distance > 0 ? $"{distance/10f:0.0} m" : "SEM LEITURA";
            }
        }
#endif
    }

    public float EyeOffset(Vector3 origin) => HasFloor ? floorY + Pilot.EyeHeight - origin.y : 0;

    void CapturePose()
    {
        samplePosition = cam.transform.position;
        sampleRotation = cam.transform.rotation;
        sampleForward = sampleRotation * Vector3.forward;
        projection = cam.projectionMatrix * cam.worldToCameraMatrix;
        unproject = projection.inverse;
        SampleVersion++;
    }

    public bool InView(Vector3 world)
    {
        if (last < 0) return false;
        Vector4 clip = projection * new Vector4(world.x, world.y, world.z, 1);
        return clip.w > 0 && Mathf.Abs(clip.x) <= clip.w && Mathf.Abs(clip.y) <= clip.w &&
               Mathf.Abs(clip.z) <= clip.w;
    }

    // Normalized viewport UVs (lower left origin). Unproject the same grid pixel
    // read from the image. Depth measures optical Z, not distance along the ray.
    public Vector3 SamplePoint(float u, float v, out bool valid)
    {
        valid = false;
        if (last < 0 || !(u >= 0 && u <= 1 && v >= 0 && v <= 1)) return Vector3.zero;
        int x = Mathf.RoundToInt(u * (Width - 1)), y = Mathf.RoundToInt(v * (Height - 1));
        int mm = depth[y * Width + x];
        if (mm == 0) return Vector3.zero;
        var ray = unproject.MultiplyPoint(new Vector3(2f*x/(Width-1) - 1, 2f*y/(Height-1) - 1, 0)) - samplePosition;
        float z = Vector3.Dot(ray, sampleForward);
        if (!(z > .00001f)) return Vector3.zero;
        valid = true;
        return samplePosition + ray * (mm * .001f / z);
    }

#if UNITY_EDITOR
    public void SimulateRoom(float floor, System.Func<float,float,float> metres)
    {
        HasFloor = true;
        floorY = floor;
        sampling = true;
        CapturePose();
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
            depth[y * Width + x] = (ushort)Mathf.RoundToInt(1000 * metres(x/(Width-1f), y/(Height-1f)));
        last = Time.unscaledTime;
    }
#endif

    // A footprint may straddle adjacent floor polygons. Only their union
    // counts, never a convex hull spanning an unmapped gap between rooms.
    public bool Supports(Vector3 world, float radius = .16f)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!FloorReady) return false;
        Vector2 p = new Vector2(world.x, world.z);
        bool center = false;
        int neighbours = 0;
        foreach (var patch in patches)
        {
            if (!patch.Near(p, radius)) continue;
            neighbours++;
            float margin = patch.Margin(p);
            if (margin >= radius) return true;
            if (margin >= 0) center = true;
        }
        if (!center || neighbours < 2) return false;
        // A disk whose center is supported is safe if no exposed edge cuts
        // through it. Internal seams are covered by neighbouring polygons.
        foreach (var patch in patches)
            if (patch.Near(p, radius) && patch.Exposed(p, radius, patches)) return false;
        return true;
#else
        return true;
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    // Snapshot world-space boundaries once at plane refresh. Never retain an
    // ARFoundation NativeArray past the frame it came from.
    sealed class Patch
    {
        public ARPlane source;
        public float height;
        Vector2 min, max;
        Vector2[] points, inward;
        int count;

        public bool Near(Vector2 p, float r) => p.x >= min.x-r && p.x <= max.x+r &&
            p.y >= min.y-r && p.y <= max.y+r;

        public void Read(ARPlane plane)
        {
            source = plane;
            height = plane.center.y;
            var ring = plane.boundary;
            count = ring.Length;
            if (points == null || points.Length < count)
            {
                int capacity = Mathf.NextPowerOfTwo(count);
                points = new Vector2[capacity];
                inward = new Vector2[capacity];
            }
            var matrix = plane.transform.localToWorldMatrix;
            Vector2 center = Vector2.zero;
            for (int i = 0; i < count; i++)
            {
                var pt = matrix.MultiplyPoint3x4(new Vector3(ring[i].x, 0, ring[i].y));
                var p = new Vector2(pt.x, pt.z);
                points[i] = p;
                min = i == 0 ? p : Vector2.Min(min, p);
                max = i == 0 ? p : Vector2.Max(max, p);
                center += p;
            }
            center /= count;
            for (int i = 0; i < count; i++)
            {
                var edge = points[(i+1)%count] - points[i];
                var n = new Vector2(-edge.y, edge.x).normalized;
                inward[i] = Vector2.Dot(n, center - points[i]) < 0 ? -n : n;
            }
        }

        public float Margin(Vector2 p)
        {
            float margin = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (inward[i] == Vector2.zero) continue;
                margin = Mathf.Min(margin, Vector2.Dot(inward[i], p - points[i]));
                if (margin < 0) break;
            }
            return float.IsInfinity(margin) ? float.NegativeInfinity : margin;
        }

        // Clip a line segment to this convex polygon's inward half-planes.
        bool Clip(Vector2 origin, Vector2 delta, ref float lo, ref float hi)
        {
            for (int i = 0; i < count; i++)
            {
                float d = Vector2.Dot(inward[i], origin - points[i]);
                float slope = Vector2.Dot(inward[i], delta);
                if (slope > .000001f) lo = Mathf.Max(lo, -d/slope);
                else if (slope < -.000001f) hi = Mathf.Min(hi, -d/slope);
                else if (d < 0) return false;
                if (lo >= hi) return false;
            }
            return true;
        }

        public bool Exposed(Vector2 p, float r, System.Collections.Generic.List<Patch> all)
        {
            for (int i = 0; i < count; i++)
            {
                var a = points[i];
                var edge = points[(i+1)%count] - a;
                float d = Vector2.Dot(inward[i], p - a);
                if (Mathf.Abs(d) >= r || edge.sqrMagnitude < .000001f) continue;
                float t = Vector2.Dot(edge, p - a) / edge.sqrMagnitude;
                float half = Mathf.Sqrt((r*r - d*d) / edge.sqrMagnitude);
                float start = Mathf.Max(0, t-half), end = Mathf.Min(1, t+half);
                // Probe just outside the edge so duplicate polygons cannot
                // erroneously hide the outer boundary of the floor.
                a -= inward[i] * .0001f;
                while (start < end)
                {
                    float covered = start;
                    foreach (var other in all)
                    {
                        if (other == this || !other.Near(p, r)) continue;
                        float lo = start, hi = end;
                        if (other.Clip(a, edge, ref lo, ref hi) && lo <= start + .000001f)
                            covered = Mathf.Max(covered, hi);
                    }
                    if (covered <= start) return true;
                    start = covered;
                }
            }
            return false;
        }
    }

    void ResetMap()
    {
        patches.Clear();
        HasFloor = false;
        confirmations = 0;
        last = -10;
        MapVersion++;
    }

    static bool TrackedSurface(ARPlane plane) => plane &&
        plane.trackingState == TrackingState.Tracking && plane.alignment == PlaneAlignment.HorizontalUp &&
        plane.subsumedBy == null && plane.normal.y >= .999f &&
        (plane.classifications & (PlaneClassifications.Table | PlaneClassifications.SeatOfAnyType |
            PlaneClassifications.Ceiling)) == 0;

    void RefreshFloor()
    {
        var phone = cam.transform.position;
        float lowest = float.PositiveInfinity;
        bool identified = false;
        foreach (var plane in planes.trackables)
        {
            if (!TrackedSurface(plane)) continue;
            float y = plane.center.y;
            float h = phone.y - y;
            bool classified = (plane.classifications & PlaneClassifications.Floor) != 0;
            bool sameLevel = HasFloor && Mathf.Abs(y - floorY) <= .05f;
            if (h < (classified || sameLevel ? .55f : 1.05f) || h > 2.2f) continue;
            // An elevated unlabelled surface cannot replace the confirmed
            // floor just because the phone is now pointing at furniture.
            if (HasFloor && !classified && y > floorY + .08f) continue;
            if ((identified && !classified) || (classified == identified && y >= lowest)) continue;
            // Reject distant surfaces and small polygons with a large bounding box.
            var local = plane.transform.InverseTransformPoint(phone);
            if (Mathf.Abs(local.x - plane.centerInPlaneSpace.x) > plane.extents.x + 2.5f ||
                Mathf.Abs(local.z - plane.centerInPlaneSpace.y) > plane.extents.y + 2.5f) continue;
            var polygon = plane.boundary;
            if (!polygon.IsCreated || polygon.Length < 3) continue;
            float twiceArea = 0;
            var a = polygon[polygon.Length - 1];
            foreach (var b in polygon)
            {
                twiceArea += a.x * b.y - a.y * b.x;
                a = b;
            }
            if (Mathf.Abs(twiceArea) < .8f) continue; // 0.40 m²
            lowest = y;
            identified = classified;
        }
        if (float.IsInfinity(lowest)) confirmations = 0;
        else if (confirmations == 0 || Mathf.Abs(lowest - candidateY) > .05f)
        {
            candidateY = lowest;
            confirmations = 1;
        }
        else
        {
            candidateY = Mathf.Lerp(candidateY, lowest, .35f);
            bool newLevel = HasFloor && Mathf.Abs(candidateY - floorY) > .10f;
            if (++confirmations >= (newLevel ? 12 : 3))
            {
                if (newLevel) ResetMap();
                if (!HasFloor || Mathf.Abs(floorY - candidateY) > .008f) floorY = candidateY;
                HasFloor = true;
            }
        }
        if (!HasFloor) return;
        // Limited tracking is normal outside the camera view. Retain those
        // boundaries but honour removals, explicit merges and corrections.
        for (int i = patches.Count-1; i >= 0; i--)
        {
            var old = patches[i];
            var source = old.source;
            if (!source || source.subsumedBy || Mathf.Abs(old.height - floorY) > .05f ||
                source.trackingState == TrackingState.None ||
                source.trackingState == TrackingState.Tracking &&
                (!TrackedSurface(source) || Mathf.Abs(source.center.y - floorY) > .05f))
                patches.RemoveAt(i);
        }
        foreach (var plane in planes.trackables)
        {
            if (!TrackedSurface(plane) || Mathf.Abs(plane.center.y - floorY) > .05f) continue;
            var polygon = plane.boundary;
            if (!polygon.IsCreated || polygon.Length < 3) continue;
            Patch found = null;
            foreach (var patch in patches)
                if (patch.source == plane) { found = patch; break; }
            if (found == null)
            {
                found = new Patch();
                patches.Add(found);
            }
            found.Read(plane);
        }
    }
#endif

    // Return distance along the firing ray, not optical-axis depth.
    public float Range(Vector3 point)
    {
        Vector4 clip = projection * new Vector4(point.x, point.y, point.z, 1);
        if (clip.w <= 0) return 0;
        int x = Mathf.RoundToInt((clip.x / clip.w + 1) * .5f * (Width-1));
        int y = Mathf.RoundToInt((clip.y / clip.w + 1) * .5f * (Height-1));
        if (x < 1 || y < 1 || x >= Width-1 || y >= Height-1) return 0;
        int i = y * Width + x;
        int value = depth[i];
        if (value == 0) return 0;
        // Use a conservative edge at depth discontinuities to avoid shots through a corner.
        value = Mathf.Min(value, Mathf.Min(depth[i-1], depth[i+1]));
        value = Mathf.Min(value, Mathf.Min(depth[i-Width], depth[i+Width]));
        return value * .001f * (point - samplePosition).magnitude / clip.w;
    }

    public bool Clear(Vector3 point) => Fresh && Range(point) > (point - samplePosition).magnitude + .075f;
}
