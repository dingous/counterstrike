using UnityEngine;
using UnityEngine.Rendering;

// Local presentation only. Identity, motion, damage and shot counters come from the host.
public sealed class BotView : MonoBehaviour
{
    static readonly int Tint = Shader.PropertyToID("_Tint");
    static Material uniform;
    Animation motion;
    Transform pistol, hand, support;
    GameObject flash;
    int shots;
    float kick, lastStep;
    Vector3 previous;
    string playing;

    public static BotView Create(Pilot p)
    {
        var bot = new GameObject(p.Name).AddComponent<BotView>();
        bot.shots = p.shots;
        bot.previous = p.pos;
        var model = new GameObject("Soldier").transform;
        model.SetParent(bot.transform,false);
        model.localPosition = Vector3.down * Pilot.EyeHeight;
        bool scout = p.id == -2;
        model.localScale = Vector3.one * (scout ? .92f : .907f);
        var mesh = Resources.Load<Mesh>("Operators");
        if (scout)
            foreach (var candidate in Resources.LoadAll<Mesh>("Operators"))
                if (candidate.name == "Scout") mesh = candidate;
        var skin = model.gameObject.AddComponent<SkinnedMeshRenderer>();
        var poses = mesh.bindposes;
        var bones = new Transform[poses.Length];
        for (int i=0; i<bones.Length; i++)
        {
            bones[i] = new GameObject("Bone"+i).transform;
            bones[i].SetParent(model,false);
            bones[i].localPosition = poses[i].inverse.GetColumn(3);
        }
        skin.sharedMesh = mesh;
        skin.bones = bones;
        skin.rootBone = model;
        skin.localBounds = new Bounds(Vector3.up,new Vector3(1.8f,2.35f,1.9f));
        skin.shadowCastingMode = ShadowCastingMode.Off;
        skin.receiveShadows = false;
        if (!uniform) uniform = new Material(Resources.Load<Shader>("Uniform"));
        skin.sharedMaterial = uniform;
        var palette = new MaterialPropertyBlock();
        palette.SetColor(Tint,p.id == -3 ? new Color(1.65f,1.04f,.68f) : Color.white);
        skin.SetPropertyBlock(palette);

        bot.motion = model.gameObject.AddComponent<Animation>();
        foreach (var clip in Resources.LoadAll<AnimationClip>("Operators"))
        {
            bool scoutClip = clip.name.StartsWith("Scout", System.StringComparison.Ordinal);
            if (scoutClip == scout)
                bot.motion.AddClip(clip, scout ? clip.name.Substring(5) : clip.name);
        }
        bot.motion.playAutomatically = false;
        // The pistol is a separate renderer. With render-based animation
        // culling its attachment can still read the T-pose on camera entry.
        bot.motion.cullingType = AnimationCullingType.AlwaysAnimate;
        bot.support = bones[11];
        bot.hand = bones[40]; // RightHand in the shared soldier skeleton.
        bot.pistol = Actors.Sidearm(model);
        bot.flash = bot.pistol.GetChild(0).gameObject;
        bot.UpdateWeapon();
        return bot;
    }

    void OnDisable() { playing = null; kick = 0; }

    public void Display(Pilot p, Vector3 observer, Quaternion arenaToWorld, bool patrol, bool peek=false)
    {
        Vector3 delta = Vector3.ProjectOnPlane(observer-transform.position,Vector3.up);
        Vector3 travel = Vector3.ProjectOnPlane(arenaToWorld * (p.pos - previous),Vector3.up);
        bool walking = patrol && travel.sqrMagnitude > .000001f && travel.sqrMagnitude < .1f;
        if (delta.sqrMagnitude > .001f)
        {
            var facing = Quaternion.LookRotation(walking && !peek ? travel : delta);
            transform.rotation = patrol && playing != null ?
                Quaternion.RotateTowards(transform.rotation, facing, 480 * Time.deltaTime) : facing;
        }
        if (!isActiveAndEnabled) { previous = p.pos; shots = p.shots; return; }
        float step = Vector3.Dot(travel, transform.right);
        // Hold across network snapshots, then return to aim at rest.
        bool moving = walking || !patrol && Mathf.Abs(step) > .0001f;
        if (moving) lastStep = Time.unscaledTime;
        if (playing == null || moving || Time.unscaledTime - lastStep > .12f)
        {
            string clip = !moving ? "Aim" : walking && !peek ? "Forward" : step>0 ? "Right" : "Left";
            if (clip != playing)
            {
                if (playing == null) motion.Play(clip);
                else motion.CrossFade(clip,.13f);
                playing = clip;
            }
        }
        previous = p.pos;
        kick = p.shots > shots ? 1 : Mathf.Max(0,kick-Time.deltaTime*6);
        shots = p.shots;
    }

    void LateUpdate() => UpdateWeapon();

    void UpdateWeapon()
    {
        // The same grip anchor as Tools/pack_bots.py. Recoil pivots around
        // the wrist instead of translating the gun out of the hand.
        var span = support.localPosition-hand.localPosition;
        float roll = Mathf.Atan2(-span.y,-span.x)*Mathf.Rad2Deg - Mathf.Atan2(.028f,.066f)*Mathf.Rad2Deg;
        var rotation = Quaternion.AngleAxis(Mathf.Clamp(roll,-8,8),Vector3.forward) * Quaternion.Euler(-8*kick,0,0);
        var anchor = new Vector3(.015f,-.082f,-.139f);
        pistol.SetLocalPositionAndRotation(hand.localPosition - rotation*anchor, rotation);
        flash.SetActive(kick>.7f);
    }
}
