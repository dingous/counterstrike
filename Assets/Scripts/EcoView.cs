using System.Collections.Generic;
using UnityEngine;

// A short, local trail of actual steps. Never project a marker through a wall.
public sealed class EcoView
{
    static readonly Color Ink = new Color32(9,20,31,236);
    static readonly Color Mint = new Color32(54,245,226,255);
    static readonly Color Amber = new Color32(255,207,110,255);
    static readonly Color Coral = new Color32(255,130,105,255);
    static readonly Color Slate = new Color32(68,89,103,255);
    const int Steps = 6;
    readonly Vector3[,] trail = new Vector3[3,Steps];
    readonly int[] count = new int[3];
    EcoMission current;
    int blocks, integrity, interruptions;
    float noticeUntil;
    string notice;
    GUIStyle label;
    public RoomDepth depth;
    public bool leftHand;
    float s;

    public void Clear()
    {
        if (current == null) return;
        current = null;
        System.Array.Clear(trail,0,trail.Length);
        System.Array.Clear(count,0,count.Length);
        depth = null;
    }

    void Fill(Rect r, Color color, float radius = 12)
    {
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius*s);
    }

    void Text(Rect r, string text, int size, Color tint)
    {
        label ??= new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        label.fontSize = Mathf.Max(1,Mathf.RoundToInt(size*s));
        label.normal.textColor = tint;
        GUI.Label(r,text,label);
    }

    bool Action(Rect r, string name, Color accent, float active, bool ready)
    {
        bool enabled = ready && active <= 0;
        bool pressed = enabled && GUIUtility.hotControl != 0 && r.Contains(Event.current.mousePosition);
        Fill(r,pressed ? Color.white : enabled ? accent : Ink,Menu.ButtonRadius);
        Text(r,active > 0 ? $"{name}\n{Mathf.CeilToInt(active)} s" : name,19,
            enabled ? Ink : active > 0 ? accent : Color.gray);
        return GUI.Button(r, GUIContent.none, GUIStyle.none) && enabled;
    }

    void Track(int index, Transform actor, bool reveal, Camera camera, Rect field)
    {
        if (!actor || !actor.gameObject.activeInHierarchy) { count[index] = 0; return; }
        Vector3 foot = actor.position - Vector3.up * Pilot.EyeHeight;
        float step = (foot-trail[index,0]).sqrMagnitude;
        if (step > .8f) count[index] = 0;
        if (count[index] == 0 || step > .055f)
        {
            count[index] = Mathf.Min(Steps,count[index]+1);
            for (int i=count[index]-1;i>0;i--) trail[index,i] = trail[index,i-1];
            trail[index,0] = foot;
        }
        if (!reveal) return;
        for (int i=0;i<count[index];i++)
        {
            var point = trail[index,i];
            if (depth != null && !depth.Clear(point + Vector3.up*.13f)) break;
            Vector3 screen = camera.WorldToScreenPoint(point);
            Vector2 p = new Vector2(screen.x,Screen.height-screen.y);
            if (screen.z <= 0 || !field.Contains(p)) continue;
            float x = p.x + (i%2 == 0 ? 4 : -4)*s;
            var color = Color.Lerp(Mint,Slate,i/(float)Steps);
            Fill(new Rect(x-5*s,p.y-8*s,10*s,16*s), Ink,5);
            Fill(new Rect(x-3*s,p.y-6*s,6*s,7*s), color,3);
            Fill(new Rect(x-2*s,p.y+2*s,4*s,4*s), color,2);
        }
    }

    void Beacon(Vector3 world, Camera camera, Rect field, bool guarded)
    {
        if (depth != null && !depth.Clear(world)) return;
        var at = camera.WorldToScreenPoint(world);
        var p = new Vector2(at.x,Screen.height-at.y);
        if (at.z <= 0 || !field.Contains(p)) return;
        var accent = guarded ? Amber : Mint;
        Rect Box(float x,float y,float w,float h) => new Rect(p.x+x*s,p.y+y*s,w*s,h*s);
        Fill(Box(-24,-46,48,48),Ink,24);
        Fill(Box(-21,-43,42,42),accent,21);
        Fill(Box(-18,-40,36,36),Ink,18);
        for (int i=-2;i<=2;i++)
        {
            float h = 24-Mathf.Abs(i)*8;
            Fill(Box(i*6-1.5f,-22-h/2,3,h),accent,1.5f);
        }
        Fill(Box(-12,3,24,4),accent,2);
    }

    public void Draw(EcoMission eco, Camera cam, Vector3 transmitter, Dictionary<int,Transform> actors, Rect safe)
    {
        if (current != eco)
        {
            current = eco;
            System.Array.Clear(count,0,count.Length);
            integrity = eco.integrity;
            blocks = eco.blocks;
            interruptions = eco.interruptions;
            noticeUntil = float.PositiveInfinity;
        }
        if (integrity != eco.integrity || blocks != eco.blocks || interruptions != eco.interruptions)
        {
            notice = integrity != eco.integrity ? "BASE ATINGIDA   −1" :
                blocks != eco.blocks ? "IMPACTO BLOQUEADO" : "ATAQUE INTERROMPIDO";
            noticeUntil = eco.remaining - 1.4f;
            integrity = eco.integrity;
            blocks = eco.blocks;
            interruptions = eco.interruptions;
        }
        var layout = new CombatLayout(new Rect(safe.x,Screen.height-safe.yMax,safe.width,safe.height),
            Screen.height,leftHand);
        s = layout.Scale;
        if (Event.current.type == EventType.Repaint)
        {
            var field = Rect.MinMaxRect(safe.xMin+26*s,layout.Laser.yMax+48*s,safe.xMax-26*s,
                Mathf.Min(layout.Pickup.yMin,layout.Fire.yMin)-10*s);
            Beacon(transmitter,cam,field,eco.shield > 0);
            for (int i=0;i<3;i++)
            {
                actors.TryGetValue(-i-1,out var actor);
                Track(i,actor,eco.pulse > 0,cam,field);
            }
        }
        var info = layout.Info;
        Fill(info,Ink);
        int seconds = Mathf.CeilToInt(eco.remaining);
        Text(new Rect(info.x,info.y,info.width,info.height*.6f),
            $"ECO    {seconds/60}:{seconds%60:00}    BASE  {eco.integrity}/3",19,Color.white);
        for (int i=0;i<3;i++)
            Fill(new Rect(info.x+info.width*(.05f+i*.31f),info.y+info.height*.71f,info.width*.28f,6*s),
                i<eco.integrity ? (eco.integrity==1 ? Coral : Mint) : Slate,3);
        var alert = layout.Score;
        Fill(alert,Ink);
        float warning = eco.attacker < 0 ? eco.Warning(eco.attacker) : 0;
        if (warning > 0)
        {
            Text(alert,$"ACERTE O BOT {-eco.attacker}   •   {warning:0.0} s",18,Coral);
            Fill(new Rect(alert.x+9*s,alert.yMax-8*s,(alert.width-18*s)*Mathf.Clamp01(warning/2),4*s),Coral,2);
        }
        else if (eco.remaining > noticeUntil)
            Text(alert,notice,18,Color.white);
        else
            Text(alert,eco.shield > 0 ? "ESCUDO ATIVO" : eco.pulse > 0 ? "PULSO ATIVO" :
                "PROTEJA A BASE",18,eco.shield > 0 ? Amber : Mint);
        var cell = layout.Health;
        Fill(cell,Ink);
        Text(new Rect(cell.x,cell.y,cell.width,cell.height*.50f),"ENERGIA",17,Color.white);
        for (int i=0;i<2;i++)
            Fill(new Rect(cell.x+cell.width*(.08f+i*.44f),cell.y+cell.height*.47f,cell.width*.40f,7*s),
                i<eco.energy ? Amber : Slate,3);
        Text(new Rect(cell.x,cell.center.y+6*s,cell.width,cell.height*.39f),
            eco.energy==2 ? "COMPLETA" : $"+1 EM {Mathf.CeilToInt(eco.rechargeIn)} s",15,Amber);
        var action = layout.Pickup;
        action.width = (action.width-10*s)*.5f;
        if (Action(action,"PULSO",Mint,eco.pulse,eco.energy>0)) eco.UsePulse();
        action.x += action.width+10*s;
        if (Action(action,"ESCUDO",Amber,eco.shield,eco.energy>0)) eco.UseShield();
    }
}
