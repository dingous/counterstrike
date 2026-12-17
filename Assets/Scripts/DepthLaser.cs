using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class Arena
{
    bool laserEnabled = true;
    LineRenderer beam;
    Material laserMaterial;
    int laserDm;
    string rangeLabel;

    void UpdateLaser()
    {
        if (!laserEnabled || game == null || game.Over || !CanPlay || !view.Room.Fresh ||
            !weapon.gameObject.activeInHierarchy || game.Find(game.you)?.reload != 0)
        {
            if (beam) beam.enabled = false;
            return;
        }
        var cam = view.Cam;
        var ray = cam.ViewportPointToRay(new Vector3(.5f,.5f,0));
        var eye = cam.transform.position;
        float distance = view.Room.Range(eye + ray.direction * 3);
        var muzzle = (LeftShot ? offhand : weapon).GetChild(0).position;
        if (distance <= Vector3.Dot(muzzle - eye, ray.direction) + .025f)
        {
            if (beam) beam.enabled = false;
            return;
        }
        if (!beam)
        {
            var shader = Resources.Load<Shader>("DepthLaser");
            if (!shader || !shader.isSupported) return;
            laserMaterial = new Material(shader);
            beam = new GameObject("AR laser").AddComponent<LineRenderer>();
            beam.transform.SetParent(cam.transform, false);
            beam.sharedMaterial = laserMaterial;
            beam.shadowCastingMode = ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.startWidth = .004f;
        }
        beam.enabled = true;
        beam.endWidth = Mathf.Clamp(distance * .004f, .006f, .035f);
        beam.SetPosition(0, muzzle);
        beam.SetPosition(1, eye + ray.direction * (distance - .015f));
        int dm = Mathf.RoundToInt(distance * 10);
        if (laserDm == dm) return;
        laserDm = dm;
        rangeLabel = $"{dm/10},{dm%10} m";
    }

    void DrawLaser(float right, float top, float x, float y, float s)
    {
        var toggle = new Rect(right-174*s, top+74*s, 160*s, 46*s);
        if (Button(toggle, laserEnabled ? "LASER ON" : "LASER OFF", Dark, laserEnabled ? Red : Color.white, 17))
        {
            laserEnabled = !laserEnabled;
            view.Room.Enable(game.cover != null, laserEnabled);
            if (beam) beam.enabled = false;
        }
        if (!laserEnabled || !beam || !beam.enabled) return;
        Panel(new Rect(x-10*s,y-10*s,20*s,20*s),new Color(1,.025f,.04f,.32f),10);
        Panel(new Rect(x-5*s,y-5*s,10*s,10*s),new Color(1,.04f,.08f),5);
        if (game.cover != null && game.cover.BlockedUntil > Time.unscaledTime) return;
        var tag = new Rect(x-48*s,y-61*s,96*s,32*s);
        Panel(tag,Dark,8);
        Caption(tag,rangeLabel,18,Color.white);
    }
}
