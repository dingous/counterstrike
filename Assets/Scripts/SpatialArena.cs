using UnityEngine;

// This coordinate frame exists only inside a paired Wi-Fi session.
// The phone is never the target. The drone sits to the side of its owner.
public partial class Match
{
    public static Vector3 DronePoint(Vector3 observer,Vector3 owner)
    {
        var right = Vector3.Cross(Vector3.up,owner-observer).normalized;
        return owner + right*.82f + Vector3.up*.12f;
    }

    public bool Aligned
    {
        get
        {
            if (players.Count!=2) return false;
            var a=players[0]; var b=players[1];
            float d=Vector3.ProjectOnPlane(b.pos-a.pos,Vector3.up).sqrMagnitude;
            return a.baseline>=1 && b.baseline>=1 && Mathf.Abs(a.baseline-b.baseline)<=.1f &&
                d>=2.25f && d<=49 && a.pos.y>=.55f && b.pos.y>=.55f && a.pos.y<=2.3f && b.pos.y<=2.3f;
        }
    }

    void ApplySpatial(int id,Command c)
    {
        var p=Find(id) ?? Join(id);
        if (p==null || c.seq<=p.seq) return;
        p.seen=Time.time;
        p.seq=c.seq;
        p.baseline=c.baseline;
        p.pos=c.lean;
        p.sight=c.sight;
        bool shot=c.trigger>p.trigger, reload=c.magazine>p.magazine;
        if (shot) p.trigger=c.trigger;
        if (reload) p.magazine=c.magazine;
        if (!Aligned || p.hp<=0 || p.life!=c.life || p.reload>0) return;
        var target=players[0]==p ? players[1] : players[0];
        if (Time.time-target.seen>.45f) return;
        if (reload && p.ammo<17) { p.reload=1.4f; dirty=true; }
        if (!shot || p.cooldown>0 || p.ammo<=0 || p.life!=c.shotLife ||
            Mathf.Abs(c.aim.sqrMagnitude-1)>.01f || (c.shotLean-c.lean).sqrMagnitude>.09f) return;
        p.shots++; p.cooldown=.21f; dirty=true;
        if (--p.ammo==0 || reload) p.reload=1.4f;
        if (target.hp<=0 || c.shotRange<=0 || c.sight!=1) return;
        var owner=target.pos;
        if (id!=0)
        {
            if (c.shotTick<=0 || c.shotTick>tick) return;
            var past=history[c.shotTick & 7,target.station];
            if (past.tick!=c.shotTick || past.id!=target.id || past.life!=target.life ||
                Time.unscaledTime-past.time>.28f) return;
            owner=past.position;
        }
        var delta=DronePoint(c.shotLean,owner)-c.shotLean;
        var direction=c.aim.normalized;
        float distance=Vector3.Dot(delta,direction);
        if (distance<1 || distance>c.shotRange) return;
        var miss=delta-direction*distance;
        var side=Vector3.Cross(Vector3.up,direction).normalized;
        float x=Vector3.Dot(miss,side)/.28f, y=Vector3.Dot(miss,Vector3.Cross(direction,side))/.155f;
        if (x*x+y*y<=1) Damage(p,target,34);
    }
}

public sealed partial class Arena
{
    SpatialFrame frame;
    string pairingIp, pairingCode="";
    int spatialPin;
    float spatialBlockedUntil;
    bool SpatialReady => frame!=null && frame.Valid && game.Aligned && input.baseline>0 &&
        (client ? Time.time-lastUpdate<.45f : Time.time-game.players[1].seen<.45f);

    void BeginSpatial(int mode,string ip)
    {
        if (mode==16 && spatialPin==0)
        {
            if (string.IsNullOrWhiteSpace(ip)) { error="Escolha a sala presencial."; return; }
            pairingIp=ip;
            pairingCode="";
            return;
        }
        if (mode==15) { spatialPin=Random.Range(100000,1000000); ip=null; }
        pairingIp=null;
        discovery?.Dispose();
        discovery=null;
        try { lan=new Lan(ip,spatialPin); }
        catch (System.Exception e) when (e is System.Net.Sockets.SocketException || e is System.ArgumentException)
        {
            Leave("Confira a rede Wi-Fi privada e o endereço do anfitrião.");
            return;
        }
        error=null;
        origin=Vector3.zero;
        heading=Quaternion.identity;
        frame=new SpatialFrame(view.Room,view.Cam);
        StartMatch(mode,ip,false);
    }

    Vector3 SpatialTarget(Pilot other) =>
        origin+heading*Match.DronePoint(input.lean,other.pos);

    int SpatialSight(Vector3 point)
    {
        if (!view.Room.Fresh || !view.Room.InView(point)) return 0;
        return view.Room.Clear(point) ? 1 : 2;
    }

    void RefreshSpatial()
    {
        frame.Refresh(view.Ready);
        input.baseline=0;
        input.lean=Vector3.zero;
        input.sight=0;
        if (!frame.Valid) { input.shotRange=0; return; }
        origin=frame.Origin; heading=frame.Heading;
        var local=Quaternion.Inverse(heading)*(view.Cam.transform.position-origin);
        if (local.sqrMagnitude>100 || local.y<.55f || local.y>2.3f) return;
        input.baseline=frame.Baseline;
        input.lean=local;
        foreach (var other in game.players)
            if (other.id!=game.you && other.baseline>0)
                input.sight=SpatialSight(SpatialTarget(other));
    }

    void CaptureSpatial(Vector3 ray)
    {
        input.shotRange=0;
        if (!SpatialReady) return;
        var eye=view.Cam.transform.position;
        input.shotLean=Quaternion.Inverse(heading)*(eye-origin);
        float range=Mathf.Clamp(view.Room.Range(eye+ray*3)-.08f,0,10);
        foreach (var other in game.players)
        {
            if (other.id==game.you) continue;
            var target=SpatialTarget(other);
            input.sight=SpatialSight(target);
            if (input.sight==1) input.shotRange=range;
            if (input.sight==2 || range<Vector3.Distance(target,eye))
                spatialBlockedUntil=Time.unscaledTime+.45f;
        }
    }

    bool DrawSpatial(CombatLayout l)
    {
        if (pairingIp!=null)
        {
            Panel(l.Center(510,476),Dark);
            Caption(l.Center(480,46,-197),"PIN DO ANFITRIÃO",22,Cyan);
            Caption(l.Center(480,50,-143),pairingCode.PadRight(6,'–'),29,Color.white);
            for(int i=0;i<10;i++)
            {
                int digit=(i+1)%10;
                bool allowed=pairingCode.Length<6 && (digit!=0 || pairingCode.Length>0);
                if(Button(new Rect(l.Safe.center.x+((i%5)*92-226)*scale,
                    l.Safe.center.y+(i/5*88-101)*scale,84*scale,78*scale),digit.ToString(),allowed ? Color.white : Color.gray,Dark,24)
                    && allowed) pairingCode+=digit;
            }
            if (Button(l.Center(446,52,103),"APAGAR",Dark,Color.white) && pairingCode.Length>0)
                pairingCode=pairingCode.Substring(0,pairingCode.Length-1);
            var back=l.Center(214,66,175); back.x-=116*scale;
            var enter=back; enter.x+=232*scale;
            if(Button(back,"VOLTAR",Red,Dark)) Leave();
            else if(Button(enter,"ENTRAR",pairingCode.Length==6 ? Cyan : Color.gray,Dark) &&
                pairingCode.Length==6 && int.TryParse(pairingCode,out int code) && code>=100000)
            {
                spatialPin=code;
                BeginSpatial(16,pairingIp);
            }
            return true;
        }
        if (game?.spatial!=true || game.Over) return false;
        if (SpatialReady)
        {
            // Use the spare strip below the score, away from the reticle and laser.
            var reset=new Rect(l.Safe.xMin+14*scale,l.Score.yMax+8*scale,205*scale,49*scale);
            if (Button(reset,"REALINHAR",Dark,Color.white,16)) frame.Reset();
            return false;
        }
        if (Button(l.Exit,"SAIR",Dark,Color.white)) { Leave(); return true; }
        string hint=frame.Hint;
        if (frame.Valid) hint=input.baseline==0 ? "Fique perto das marcas, com o celular acima do chão." :
            game.players.Count<2 ? (client ? "Conectando ao anfitrião…" : "Aguardando o segundo celular.") :
            game.players[0].baseline==0 || game.players[1].baseline==0 ? "Aguardando a calibração do parceiro." :
            Mathf.Abs(game.players[0].baseline-game.players[1].baseline)>.1f ? "Distâncias diferentes. Refaçam A e B na mesma ordem." :
            game.Aligned ? "Pausa. Verifique a conexão dos dois celulares." :
            "Confiram A e B e mantenham de 1,5 a 7 m entre celulares.";
        var top=l.Center(446,92,-151);
        Panel(top,Dark);
        Caption(top,client ? "PRESENCIAL   •   VISITANTE\nMarquem A e B na mesma ordem." :
            $"PIN   {spatialPin}     •     {address}\nMostre o PIN somente ao parceiro.",18,Cyan);
        float x=Screen.width/2f,y=Screen.height/2f;
        if (frame.Baseline>0)
        {
            void MarkPoint(Vector3 world,string label)
            {
                var point=view.Cam.WorldToScreenPoint(world);
                float py=Screen.height-point.y;
                if (point.z<=0 || point.x<l.Safe.xMin+20*scale || point.x>l.Safe.xMax-20*scale ||
                    py<top.yMax+21*scale || py>y+24*scale) return;
                var tag=new Rect(point.x-20*scale,py-20*scale,40*scale,40*scale);
                Panel(tag,Cyan,20);
                Caption(tag,label,20,Dark);
            }
            MarkPoint(frame.Origin,"A");
            MarkPoint(frame.Origin+frame.Heading*Vector3.forward*frame.Baseline,"B");
        }
        if (frame.Baseline==0)
        {
            Panel(new Rect(x-16*scale,y-2*scale,32*scale,4*scale),Cyan);
            Panel(new Rect(x-2*scale,y-16*scale,4*scale,32*scale),Cyan);
        }
        Panel(l.Center(506,92,94),Dark);
        Caption(l.Center(478,80,94),hint,19,Color.white);
        var redo=l.Center(176,68,192); redo.x-=160*scale;
        var mark=l.Center(306,68,192); mark.x+=94*scale;
        if(Button(redo,"REFAZER",Dark,Color.white,18)) frame.Reset();
        if(!frame.Calibrated && Button(mark,frame.ActionLabel,frame.CanMark ? Cyan : Color.gray,Dark,18))
            frame.Mark();
        return true;
    }
}
