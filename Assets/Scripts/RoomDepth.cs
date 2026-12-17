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
    Quaternion sampleRotation = Quaternion.identity;
    Matrix4x4 projection;
    public bool Running { get; private set; }
    public bool HasFloor { get; private set; }
    float floorY = 0, floorSeen = -10;
    public string FloorStatus => !HasFloor ? "CHÃO • MOSTRE O PISO" :
        Time.unscaledTime - floorSeen > 1f ? "CHÃO • ÚLTIMA ALTURA" : "CHÃO DETECTADO";
    bool sampling;
    public bool Fresh => sampling && Time.unscaledTime - last < .22f &&
        (cam.transform.position - samplePosition).sqrMagnitude < .01f &&
        Quaternion.Angle(cam.transform.rotation, sampleRotation) < 7f;
#if UNITY_ANDROID && !UNITY_EDITOR
    readonly AROcclusionManager occlusion;
    readonly ARPlaneManager planes;
    public ARPlaneManager Planes => planes;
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
        if (!tracking) confirmations = 0;
        else if (Time.unscaledTime >= nextFloor)
        {
            nextFloor = Time.unscaledTime + .1f;
            RefreshFloor();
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
            samplePosition = cam.transform.position;
            sampleRotation = cam.transform.rotation;
            projection = cam.projectionMatrix * cam.worldToCameraMatrix;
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

#if UNITY_ANDROID && !UNITY_EDITOR
    void RefreshFloor()
    {
        var phone = cam.transform.position;
        float lowest = float.PositiveInfinity;
        foreach (var plane in planes.trackables)
        {
            if (plane.trackingState != TrackingState.Tracking || plane.alignment != PlaneAlignment.HorizontalUp ||
                plane.subsumedBy != null || plane.normal.y < .98f) continue;
            float y = plane.center.y;
            float h = phone.y - y;
            if (h < 1.05f || h > 2.05f || y >= lowest) continue;
            // Reject distant surfaces and small polygons with a large bounding box.
            var local = plane.transform.InverseTransformPoint(phone);
            if (Mathf.Abs(local.x - plane.centerInPlaneSpace.x) > plane.extents.x + 1.5f ||
                Mathf.Abs(local.z - plane.centerInPlaneSpace.y) > plane.extents.y + 1.5f) continue;
            var polygon = plane.boundary;
            if (!polygon.IsCreated || polygon.Length < 3) continue;
            float twiceArea = 0;
            var a = polygon[polygon.Length - 1];
            foreach (var b in polygon)
            {
                twiceArea += a.x * b.y - a.y * b.x;
                a = b;
            }
            if (Mathf.Abs(twiceArea) >= 1.6f) lowest = y;
        }
        if (float.IsInfinity(lowest)) { confirmations = 0; return; }
        if (confirmations == 0 || Mathf.Abs(lowest - candidateY) > .05f)
        {
            candidateY = lowest;
            confirmations = 1;
            return;
        }
        candidateY = Mathf.Lerp(candidateY, lowest, .35f);
        bool largeChange = HasFloor && Mathf.Abs(candidateY - floorY) > .18f;
        if (++confirmations < (largeChange ? 12 : 3)) return;
        if (!HasFloor || Mathf.Abs(floorY - candidateY) > .008f) floorY = candidateY;
        HasFloor = true;
        floorSeen = Time.unscaledTime;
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
