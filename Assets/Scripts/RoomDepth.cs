using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#endif

// A small CPU copy for gameplay. ARCameraBackground uses the full GPU depth texture.
public sealed class RoomDepth
{
    const int Width = 129, Height = 73;
    readonly ushort[] depth = new ushort[Width * Height];
    readonly Camera cam;
    float last = -10;
    public string Reading { get; private set; }
    Vector3 samplePosition;
    Quaternion sampleRotation = Quaternion.identity;
    Matrix4x4 projection;
    public bool Running { get; private set; }
    public bool Fresh => Running && Time.unscaledTime - last < .22f &&
        (cam.transform.position - samplePosition).sqrMagnitude < .01f &&
        Quaternion.Angle(cam.transform.rotation, sampleRotation) < 7f;
#if UNITY_ANDROID && !UNITY_EDITOR
    readonly AROcclusionManager occlusion;
    readonly ARPlaneManager planes;
    float next;
    int decimetres;
    Matrix4x4 uv;
    bool mapped;
    double previous = -1;

    void Frame(ARCameraFrameEventArgs frame)
    {
        if (!Running || !frame.displayMatrix.HasValue) return;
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
        planes.enabled = false;
        occlusion = cam.gameObject.AddComponent<AROcclusionManager>();
        occlusion.requestedEnvironmentDepthMode = EnvironmentDepthMode.Disabled;
        occlusion.enabled = false;
        cam.GetComponent<ARCameraManager>().frameReceived += Frame;
#endif
    }

    public void Enable(bool on)
    {
        if (Running == on) return;
        Running = on;
        last = -10;
        Reading = null;
#if UNITY_ANDROID && !UNITY_EDITOR
        next = 0;
        decimetres = -1;
        mapped = false;
        previous = -1;
        planes.enabled = on;
        occlusion.requestedEnvironmentDepthMode = on ? EnvironmentDepthMode.Fastest : EnvironmentDepthMode.Disabled;
        occlusion.enabled = on;
        // No further occlusion frames arrive to clear ARCore's material keyword after stopping.
        if (!on) cam.GetComponent<ARCameraBackground>().material?.DisableKeyword("ARCORE_ENVIRONMENT_DEPTH_ENABLED");
#endif
    }

    public void Refresh(bool tracking)
    {
        if (!Running) return;
        if (!tracking) { last = -10; return; }
#if UNITY_ANDROID && !UNITY_EDITOR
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

    // Only trust large horizontal surfaces below the phone, never a tabletop near eye level.
    public float EyeOffset(Vector3 origin)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        float height = 0;
        foreach (var plane in planes.trackables)
        {
            if (plane.trackingState != TrackingState.Tracking || plane.alignment != PlaneAlignment.HorizontalUp ||
                plane.size.x * plane.size.y < .8f || plane.subsumedBy != null) continue;
            float h = origin.y - plane.transform.position.y;
            if (h > 1.05f && h < 2.05f) height = Mathf.Max(height, h);
        }
        if (height > 0) return 1.64f - height;
#endif
        return 0;
    }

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
