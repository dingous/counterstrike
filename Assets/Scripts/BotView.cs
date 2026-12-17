using UnityEngine;
using UnityEngine.Rendering;

// Local presentation only. Identity, motion, damage and shot counters come from the host.
public sealed class BotView : MonoBehaviour
{
    static readonly int Tint = Shader.PropertyToID("_Tint");
    static Material uniform;
    Animation motion;
    Transform pistol;
    GameObject flash;
    int shots;
    float kick;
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
            bot.motion.AddClip(clip,clip.name);
        bot.motion.playAutomatically = false;
        bot.motion.cullingType = AnimationCullingType.BasedOnRenderers;
        // Both strafe clips share the same aiming upper body in model space.
        bot.pistol = Actors.Sidearm(model);
        bot.flash = bot.pistol.GetChild(0).gameObject;
        bot.UpdateWeapon();
        return bot;
    }

    void OnDisable() { playing = null; kick = 0; }

    public void Display(Pilot p, Vector3 observer, bool hard = false)
    {
        Vector3 delta = Vector3.ProjectOnPlane(observer-transform.position,Vector3.up);
        if (delta.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(delta);
        if (!isActiveAndEnabled) { previous = p.pos; shots = p.shots; return; }
        var side = p.Facing * Vector3.right;
        float step = Vector3.Dot(p.pos - previous,side);
        // Remote snapshots arrive at a lower frequency than rendering.
        if (playing == null || step != 0 || hard)
        {
            string clip = Mathf.Abs(step)<.001f ? "Aim" : step>0 ? "Right" : "Left";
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
        UpdateWeapon();
    }

    void UpdateWeapon()
    {
        pistol.localPosition = new Vector3(.145f,1.585f,.285f-.025f*kick);
        pistol.localRotation = Quaternion.Euler(-2-8*kick,-4,0);
        flash.SetActive(kick>.7f);
    }
}
