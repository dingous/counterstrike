using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Camera-local sidearm and world-space avatars. All dimensions in meters.</summary>
public static class Actors
{
    const int Ink = 0x101622, Steel = 0x35475A, Edge = 0x8FA9B7;
    const int Ice = 0x36F5E2, Flare = 0xFFF3AC;
    static readonly Dictionary<int, Material> paints = new();
    static Mesh cube;

    static Transform Node(string name, Transform parent = null)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static Material Paint(int rgb)
    {
        if (paints.TryGetValue(rgb, out var mat) && mat) return mat;
        mat = new Material(Shader.Find("Unlit/Color"))
        {
            name = $"Alloy {rgb:X6}",
            color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255)
        };
        paints[rgb] = mat;
        return mat;
    }

    // Batch rigid details by color once. Every avatar shares the same geometry.
    sealed class Parts
    {
        readonly Dictionary<int, List<CombineInstance>> groups = new();
        readonly Dictionary<int, Mesh> batches = new();

        public void Box(int color, float x, float y, float z,
                        float w, float h, float d, float roll = 0, float pitch = 0)
        {
            if (!cube)
            {
                var source = GameObject.CreatePrimitive(PrimitiveType.Cube);
                source.SetActive(false);
                cube = source.GetComponent<MeshFilter>().sharedMesh;
                Object.Destroy(source);
            }
            if (!groups.TryGetValue(color, out var list))
                groups[color] = list = new List<CombineInstance>();
            list.Add(new CombineInstance
            {
                mesh = cube,
                transform = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(pitch, 0, roll),
                    new Vector3(w, h, d))
            });
        }

        public void Attach(Transform parent, int accent = Ice)
        {
            foreach (var group in groups)
            {
                if (!batches.TryGetValue(group.Key, out var mesh) || !mesh)
                {
                    mesh = new Mesh { name = $"{parent.name} {group.Key:X6}" };
                    mesh.CombineMeshes(group.Value.ToArray());
                    mesh.UploadMeshData(true);
                    batches[group.Key] = mesh;
                }
                var piece = Node(mesh.name, parent).gameObject;
                piece.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = piece.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Paint(group.Key == Ice ? accent : group.Key);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }
    }

    static Parts hull, flash;

    public static Transform Drone()
    {
        var root = Node("Pilot");
        if (hull == null)
        {
            hull = new Parts();
            hull.Box(Ink, 0, 0, 0, .206f, .206f, .202f, 45);
            hull.Box(Steel, 0, .018f, 0, .216f, .145f, .216f);
            hull.Box(Edge, 0, .096f, .015f, .142f, .019f, .17f);
            hull.Box(Ink, 0, .013f, .111f, .178f, .083f, .03f);
            hull.Box(Ice, 0, .013f, .132f, .053f, .053f, .014f, 45);
            hull.Box(Ice, 0, .015f, -.111f, .116f, .023f, .012f);
            hull.Box(Ice, 0, -.133f, 0, .046f, .024f, .092f);
            for (int s = -1; s <= 1; s += 2)
            {
                hull.Box(Ice, s * .055f, .018f, .13f, .052f, .013f, .01f, s * 12);
                hull.Box(Ink, s * .146f, .026f, 0, .118f, .046f, .097f, s * 16);
                hull.Box(Steel, s * .21f, .022f, -.025f, .084f, .19f, .178f, -s * 13);
                hull.Box(Edge, s * .23f, .11f, -.025f, .081f, .02f, .183f, -s * 13);
                hull.Box(Ink, s * .204f, -.007f, -.026f, .09f, .083f, .187f, -s * 13);
                hull.Box(Ice, s * .204f, -.007f, -.026f, .096f, .031f, .194f, -s * 13);
                hull.Box(Ice, s * .189f, -.085f, -.025f, .051f, .036f, .111f, -s * 13);
            }
        }
        hull.Attach(root);
        return root;
    }

    public static Transform Weapon(Camera cam, bool left = false)
    {
        var root = Sidearm(cam.transform);
        root.gameObject.AddComponent<FirstPersonGrip>().Equip(left);
        return root;
    }

    public static Transform Sidearm(Transform parent)
    {
        var root = Node("Sidearm", parent);
        var muzzle = Node("Flash", root);
        var mount = Node("Glock 17", root);
        FitModel(mount);
        muzzle.localPosition = new Vector3(0, .001f, .124f);
        if (flash == null)
        {
            flash = new Parts();
            flash.Box(Flare, 0, 0, .042f, .024f, .024f, .084f, 45);
            flash.Box(Flare, 0, 0, .032f, .093f, .009f, .017f, 33);
            flash.Box(Flare, 0, 0, .032f, .009f, .081f, .017f, 33);
        }
        flash.Attach(muzzle);
        AnimateWeapon(root, 0, 0);
        return root;
    }

    static void FitModel(Transform mount)
    {
        var model = Object.Instantiate(Resources.Load<GameObject>("Pistol"));
        var surface = Resources.Load<Material>("Glock/Glock");
        var renderer = model.GetComponentInChildren<MeshRenderer>();
        renderer.sharedMaterial = surface;
        renderer.shadowCastingMode = ShadowCastingMode.Off;

        // Meshy source: muzzle -X, top +Z, internal rotation -90 degrees X.
        // Preserve the imported FBX transforms. Find the grip in Unity space so
        // the muzzle still faces forward if the importer mirrors the X axis.
        var bounds = renderer.bounds;
        var filter = renderer.GetComponent<MeshFilter>();
        Vector3 axis = bounds.size.x > bounds.size.z ? Vector3.right : Vector3.forward;
        float length = Vector3.Dot(bounds.size, axis);
        float grip = 0;
        foreach (var vertex in filter.sharedMesh.vertices)
        {
            var point = filter.transform.TransformPoint(vertex) - bounds.center;
            if (point.y < -.25f * bounds.size.y) grip += Vector3.Dot(point, axis);
        }
        Vector3 forward = grip > 0 ? -axis : axis;
        float scale = .24f / length;
        model.transform.SetParent(mount, false);
        mount.localRotation = Quaternion.Inverse(Quaternion.LookRotation(forward, Vector3.up));
        mount.localScale = Vector3.one * scale;
        mount.localPosition = Vector3.up * (.030f - bounds.extents.y * scale)
                              - mount.localRotation * (bounds.center * scale);
    }

    public static void AnimateWeapon(Transform weapon, float kick, float reload, Camera camera = null,
                                     bool dual = false, bool reduced = false)
    {
        float dip = Mathf.Sin(Mathf.PI * Mathf.Clamp01(reload));
        kick = Mathf.Clamp01(kick);
        var position = new Vector3(.073f - .041f * dip,
            -.085f - .042f * dip, .348f - .022f * kick);
        float pitch = -4 - 11 * kick - 22 * dip, yaw = -5 - 16 * dip, roll = -32 * dip;
        if (camera && weapon.TryGetComponent<FirstPersonGrip>(out var grip))
        {
            // Reserve space for the wrist on narrow vertical fields of view.
            var projection = camera.projectionMatrix;
            float vertical = Mathf.Clamp(Mathf.Abs(projection.m11), .85f, 3f);
            float width = Mathf.Clamp(1.45f / Mathf.Max(.01f, Mathf.Abs(projection.m00)), .56f, 1f);
            float breath = reduced ? 0 : .0016f * Mathf.Sin(Time.time * 2.2f) * (1-dip);
            float tilt = dip * (reduced ? .24f : 1f);
            // Raise and extend during the exchange so the magazine stays in frame.
            position.z = .295f + .119f * vertical - .018f * kick + .058f * tilt;
            position.y = -.105f / vertical + breath + .054f * tilt;
            position.x = dual ? .115f * width + .018f * tilt : .084f * width + .012f * tilt;
            pitch = -4 - 10 * kick - 12 * tilt;
            yaw = -6 - (dual ? 3 : 12) * tilt;
            roll = (dual ? 12 : -29) * tilt;
            grip.Pose(reload, dual, reduced);
        }
        weapon.localPosition = position;
        weapon.localRotation = Quaternion.Euler(pitch, yaw, roll);
        var flashObject = weapon.GetChild(0).gameObject;
        if (flashObject.activeSelf != (kick > .72f)) flashObject.SetActive(kick > .72f);
    }
}
