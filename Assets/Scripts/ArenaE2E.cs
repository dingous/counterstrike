#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Run with -batchmode -noaudio -disableAudio -executeMethod Arena.RunE2E (without -quit).
// Use the shipping controller entry points. No debug command is included in the player.
public sealed partial class Arena
{
    const string TestKey = "FirstShoot.E2E";
    static string failure;
    static int checks;
    static double deadline;
    static Arena peer;

    public static void RunE2E()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch mode only");
        EditorSceneManager.OpenScene("Assets/Arena.unity");
        SessionState.SetBool(TestKey,true);
        SessionState.SetInt(TestKey+".exit",1);
        EditorApplication.update += StartPlay;
    }

    static void StartPlay()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        EditorApplication.update -= StartPlay;
        Debug.Log("[E2E] Starting Play Mode");
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void OnSceneReady()
    {
        if (!Application.isBatchMode || !SessionState.GetBool(TestKey,false)) return;
        Debug.Log("[E2E] Scene loaded");
        deadline = EditorApplication.timeSinceStartup + 200;
        EditorApplication.update += GuardTime;
        EditorApplication.update += StartDriver;
    }

    static void StartDriver()
    {
        if (!EditorApplication.isPlaying || Time.frameCount < 2) return;
        EditorApplication.update -= StartDriver;
        Application.logMessageReceived += CaptureError;
        var arena = FindAnyObjectByType<Arena>();
        if (!arena) Finish("Arena did not start");
        else arena.StartCoroutine(arena.Drive());
    }

    [InitializeOnLoadMethod]
    static void WatchPlayMode()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (!SessionState.GetBool(TestKey,false)) return;
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool(TestKey,false);
                EditorApplication.Exit(SessionState.GetInt(TestKey+".exit",1));
            }
        };
    }

    static void CaptureError(string text, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            failure ??= text + " " + stack;
    }

    static void GuardTime()
    {
        if (EditorApplication.timeSinceStartup > deadline) Finish("Timeout in Play Mode");
    }

    static void Finish(string reason)
    {
        EditorApplication.update -= GuardTime;
        Application.logMessageReceived -= CaptureError;
        SessionState.SetInt(TestKey+".exit", reason == null ? 0 : 1);
        Debug.Log("[E2E] " + (reason == null ? "PASS" : "FAIL " + reason) + " checks=" + checks);
        EditorApplication.ExitPlaymode();
    }

    IEnumerator Drive()
    {
        AudioListener.pause = true;
        music = false;
        var steps = Scenarios();
        while (failure == null)
        {
            bool more;
            try { more = steps.MoveNext(); }
            catch (Exception e) { failure = e.ToString(); break; }
            if (!more) break;
            yield return steps.Current;
        }
        if (peer) peer.Leave();
        Leave();
        Finish(failure);
    }

    static void Check(bool success, string label)
    {
        if (!success) throw new InvalidOperationException(label);
        checks++;
        Debug.Log("[E2E] OK " + label);
    }

    void CheckFirstPersonGrip()
    {
        var hand = weapon.Find("FiringHand");
        var support = weapon.Find("SupportHand");
        var magazine = weapon.Find("SpareMagazine");
        Check(weapon.GetChild(0).name == "Flash" && hand && support && magazine,
            "first-person rig preserves muzzle");
        foreach (var part in new[] { hand, support, magazine })
        {
            var material = part.GetComponent<MeshRenderer>().sharedMaterial;
            Check(part.GetComponent<MeshFilter>().sharedMesh.vertexCount > 0 &&
                  material && material.mainTexture && material.shader.isSupported,
                part.name + " mesh and fabric loaded");
        }
        Actors.AnimateWeapon(weapon, 0, .45f, view.Cam);
        Check(magazine.gameObject.activeInHierarchy && support.localPosition.y < -.1f,
            "support follows magazine during exchange");
        Actors.AnimateWeapon(weapon, 0, 0, view.Cam, dual: true);
        Check(!support.gameObject.activeSelf && !magazine.gameObject.activeSelf,
            "dual grip cancels exchange and hides support");
        Actors.AnimateWeapon(weapon, 0, 0, view.Cam, reduced: reduceMotion);
        Check(support.gameObject.activeInHierarchy && support.localPosition.sqrMagnitude < 1e-8f &&
              Quaternion.Angle(support.localRotation, Quaternion.identity) < .01f,
            "single grip restores support pose");
    }

    void CaptureBots()
    {
        Check(SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null,"graphics device available");
        var rt = RenderTexture.GetTemporary(960,540,24);
        var old = RenderTexture.active;
        var image = new Texture2D(960,540,TextureFormat.RGB24,false);
        try
        {
            view.Cam.targetTexture = rt;
            view.Cam.Render();
            RenderTexture.active = rt;
            var rect = new Rect(0,0,960,540);
            void Save(string name)
            {
                image.ReadPixels(rect,0,0);
                image.Apply();
                File.WriteAllBytes("Logs/"+name+".png",image.EncodeToPNG());
            }
            Save("Bots");
            var corner = image.GetPixel(32,32);
            var muzzle = image.GetPixel(543,205);
            GL.PushMatrix();
            try
            {
                GL.LoadPixelMatrix(0,960,540,0);
                ImpactFX.Render(rect,0,1,1);
                Save("Impact");
                Check(image.GetPixel(32,32).r > corner.r+.1f,"red damage edge");
                Check(image.GetPixel(543,205).r > muzzle.r+.04f,"shot flash");
                GL.Clear(true,true,new Color(.1f,.3f,.5f));
                ImpactFX.Render(rect,.38f,0,0);
                Save("Defeat");
                Check(image.GetPixel(480,500).b < image.GetPixel(480,30).b,"defeat descends from top");
                ImpactFX.Render(rect,.95f,0,0);
                Save("DefeatEnd");
                var bottom = image.GetPixel(480,30);
                Check(bottom.r > bottom.b,"defeat reaches bottom");
            }
            finally { GL.PopMatrix(); }
        }
        finally
        {
            view.Cam.targetTexture = null;
            RenderTexture.active = old;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(image);
        }
    }

    IEnumerable PrivateOnline(int mode)
    {
        Begin(mode,null);
        float limit = Time.unscaledTime+12;
        while (game==null && online!=null && Time.unscaledTime<limit) yield return null;
        Check(game!=null && online.Connected && online.Code.Length==6, "online private host " + mode);
        peer.Begin(mode==17 ? 18 : 9,online.Code);
        limit = Time.unscaledTime+12;
        while ((peer.game==null || peer.game.you<=0) && peer.online!=null && Time.unscaledTime<limit)
            yield return null;
        bool hasBots=mode==8 || mode==17;
        Check(peer.game!=null && peer.game.you>0 && game.players.Count==(hasBots?4:2) &&
            peer.game.duel==(mode==13) && peer.bots.Count==(hasBots?2:0), "online two clients " + mode);
        if (mode==17)
        {
            while (peer.game.coop?.waiting==true && Time.unscaledTime<limit) yield return null;
            Check(game.coop!=null && peer.game.coop!=null && !peer.game.coop.waiting,"Coop shared team ready");
            var ally=game.Find(peer.game.you);
            view.Cam.transform.LookAt(actors[ally.id].position);
            Fire();
            yield return new WaitForSeconds(.32f);
            Check(ally.hp==100 && game.Find(0).hits==0,"Coop no friendly fire");
            for (int round=0;round<3;round++)
            {
                foreach (int bot in new[]{-1,-2})
                {
                    for (int hit=0;hit<3;hit++)
                    {
                        if (game.Find(0).reload>0) yield return new WaitForSeconds(1.5f);
                        view.Cam.transform.LookAt(actors[bot].position-Vector3.up*.35f);
                        Fire();
                        yield return new WaitForSeconds(.33f);
                    }
                    Check(game.Find(bot).hp==0,"Coop bot eliminated");
                }
                if (round<2) yield return new WaitForSeconds(Pilot.ReturnDelay+.35f);
            }
            limit=Time.unscaledTime+5;
            while (!peer.game.Over && Time.unscaledTime<limit) yield return null;
            Check(game.winner==0 && peer.game.winner==0 && peer.game.coop.kills==6,"Coop shared victory after three waves");
            view.Cam.transform.rotation=Quaternion.identity;
        }
        if (mode==13)
        {
            var extra = new GameObject("P3").AddComponent<Arena>();
            extra.view.Cam.enabled=false;
            extra.view.Cam.GetComponent<AudioListener>().enabled=false;
            extra.Begin(9,online.Code);
            limit=Time.unscaledTime+8;
            while (extra.online!=null && Time.unscaledTime<limit) yield return null;
            bool refused=extra.error!=null && extra.error.Contains("lotado") && game.players.Count==2;
            extra.Leave();
            Destroy(extra.gameObject);
            Check(refused,"online duel refuses third player");
            peer.Fire();
            limit=Time.unscaledTime+4;
            while (peer.game.Find(0).hp==100 && Time.unscaledTime<limit) yield return null;
            Check(hp==66 && peer.game.Find(0).hp==66,"online duel client hits host");
            Fire();
            limit=Time.unscaledTime+4;
            while (peer.hp==100 && Time.unscaledTime<limit) yield return null;
            Check(peer.hp==66 && game.Find(peer.game.you).hp==66,"online duel host hits client");
            game.Find(0).score=5;
            game.winner=0;
            game.dirty=true;
            limit=Time.unscaledTime+6;
            while (!peer.game.Over && Time.unscaledTime<limit) yield return null;
            Check(peer.game.winner==0,"online X1 final result");
            foreach (var step in ReplayScenario("online")) yield return step;
        }
        peer.Leave();
        Leave();
        yield return new WaitForSeconds(.3f);
    }

    IEnumerable Duel()
    {
        Begin(12,null);
        peer.Begin(2,"127.0.0.1");
        yield return new WaitForSeconds(.55f);
        Check(game.players.Count==2 && peer.game.players.Count==2 && peer.game.you==1 &&
              game.Find(0)!=null && game.Find(1)!=null && bots.Count==0 && peer.bots.Count==0 &&
              actors.Count==1 && peer.actors.Count==1, "X1 two human slots over UDP, no bots");
        using (var extra = new Lan("127.0.0.1"))
        {
            extra.Send(new Command { seq=1 });
            yield return new WaitForSeconds(.3f);
            Check(game.Find(2)==null && peer.game.players.Count==2 && game.Join(2)==null,
                "X1 rejects third player before match ends");
        }
        Fire();
        yield return new WaitForSeconds(.35f);
        Check(game.Find(1).hp==66 && peer.hp==66 && hitText.Contains("P2") &&
            peer.damageText.Contains("P1"), "X1 host shot confirmed by both HUDs");
        // Reverse the winner from the free PvP scenario. The remote player
        // must be able to score all five eliminations through actual packets.
        for (int round=1; round<=5; round++)
        {
            for (int shot=1; shot<=3; shot++)
            {
                peer.Fire();
                yield return new WaitForSeconds(.33f);
                int expected = Math.Max(0,100-shot*34);
                Check(hp==expected && game.Find(0).hp==expected && peer.game.Find(0).hp==expected &&
                    game.Find(1).shots==3*(round-1)+shot && peer.game.Find(1).shots==game.Find(1).shots,
                    $"X1 client round {round} shot {shot}, synchronized HP {expected}");
            }
            Check(!weapon.gameObject.activeSelf && game.Find(1).score==round &&
                peer.game.Find(1).score==round && game.Find(0).loss==32 && peer.game.Find(1).dealt==32 &&
                damageText.Contains("P2") && peer.hitText.Contains("P1"),
                $"X1 host eliminated, client score {round} mirrored");
            if (round==5) break;
            yield return new WaitForSeconds(Pilot.ReturnDelay+.1f);
            Check(hp==100 && peer.game.Find(0).hp==100 && game.Find(0).life==round &&
                peer.game.Find(0).life==round && weapon.gameObject.activeSelf && game.Find(0).ammo==17,
                $"X1 host respawn {round} mirrored");
        }
        Check(game.winner==1 && peer.game.winner==1 && !peer.weapon.gameObject.activeSelf &&
            game.Find(1).ammo==2 && peer.game.Find(1).ammo==2, "X1 remote victory and ammo mirrored");
        int finalTrigger = peer.input.trigger;
        peer.Fire();
        Check(peer.input.trigger==finalTrigger,"X1 winner cannot shoot after the match");
        Check(exchangeCount>0 && peer.exchangeCount>0,"both clients retain confirmed events");
        foreach (var step in ReplayScenario("LAN")) yield return step;
        game.Find(0).score=4;
        game.Find(1).score=2;
        peer.enabled=false;
        yield return new WaitForSeconds(1.8f);
        Check(DuelWaiting && !CanPlay,"LAN pauses when peer stops sending");
        using (var stranger=new Lan("127.0.0.1"))
        {
            stranger.Send(new Command{seq=1});
            yield return new WaitForSeconds(.15f);
            Check(DuelWaiting && game.players.Count==2,"third client cannot claim reserved seat");
        }
        peer.enabled=true;
        yield return new WaitForSeconds(.6f);
        Check(!DuelWaiting && !peer.DuelWaiting && peer.game.Find(0).score==4 && peer.game.Find(1).score==2,
            "paired LAN session restores 4-2");
        peer.Leave();
        yield return new WaitForSeconds(.3f);
        Check(game.Over && game.abandoned && game.Join(2)==null && game.Find(0).score==4,
            "explicit departure closes a 4-2 duel");
        Leave();
        yield return null;
        Check(game==null && peer.game==null && actors.Count==0 && peer.actors.Count==0,
            "X1 arena and client cleaned up");
    }

    IEnumerable ReplayScenario(string network)
    {
        RequestReplay();
        yield return new WaitForSeconds(.45f);
        Check(game.Over && peer.game.Over,network+" replay waits for both players");
        peer.RequestReplay();
        float end = Time.unscaledTime+16;
        while (Time.unscaledTime<end && (game==null || peer.game==null || game.Over ||
            peer.game.Over || game.players.Count!=2 || peer.game.you<=0 || peer.game.players.Count!=2))
            yield return null;
        Check(game!=null && peer.game!=null && !game.Over && !peer.game.Over &&
            game.players.Count==2 && peer.game.players.Count==2 && game.Find(0).station==4 &&
            game.Find(0).hp==100 && peer.game.Find(0).score==0 && game.Find(peer.game.you).shots==0,
            network+" replay swaps sides and resets scores, damage and shots");
        peer.Fire();
        end=Time.unscaledTime+4;
        while (Time.unscaledTime<end && peer.game.Find(0).hp==100) yield return null;
        Check(game.Find(0).hp==66 && peer.game.Find(0).hp==66,network+" replay damage mirrored");
    }

    IEnumerable EcoScenario()
    {
        Begin(14,null);
        yield return null;
        var eco=game.eco;
        Fire();
        Check(eco.paused && eco.remaining==90 && !CanCollect && input.trigger==0,"Eco waits for readiness");
        StartEco();
        yield return new WaitForSeconds(3.3f);
        Check(eco.attacker<0 && eco.Warning(eco.attacker)>0,"Eco warns before damage");
        view.Cam.transform.LookAt(actors[eco.attacker].position-Vector3.up*.35f);
        Fire();
        yield return new WaitForSeconds(.35f);
        Check(eco.interruptions==1 && eco.integrity==3,"Eco shot interrupts attack");
        game.Advance(12,null);
        Check(eco.energy==1 && eco.UseShield() && !eco.UsePulse(),"Eco spends one energy only");
        game.Advance(2,null);
        Check(eco.blocks==1 && eco.integrity==3 && eco.shield==0,"Eco shield absorbs once");
        for(int i=0;i<3;i++){ game.Advance(5,null); game.Advance(2,null); }
        yield return null;
        Check(eco.done && !eco.won && game.Over && eco.integrity==0,"Eco transmitter defeated");
        view.Cam.transform.rotation=Quaternion.identity;
        ReplayEco();
        yield return null;
        Check(game.eco.paused && game.eco.integrity==3 && game.eco.blocks==0,"Eco restart clears previous run");
        StartEco();
        eco=game.eco;
        for (int i=0;i<90;i++)
        {
            game.Advance(1,null);
            if (eco.attacker!=0) eco.Interrupt(eco.attacker);
            if (i==30) Check(eco.energy==2 && eco.UsePulse() && !eco.UsePulse(),"Eco pulse and energy cap");
        }
        yield return null;
        Check(game.Over && game.winner==0 && eco.won && eco.remaining==0,"Eco survives 90 simulated seconds");
        Leave();
        yield return null;
    }

    void RegisterFloor(Vector3 offset, Quaternion yaw, float z)
    {
        var cam=view.Cam.transform;
        cam.position=offset+yaw*new Vector3(0,1.5f,z);
        foreach (float mark in new[]{1.25f,2.75f})
        {
            var point=offset+yaw*new Vector3(0,0,mark);
            cam.LookAt(point);
            float d=Vector3.Distance(cam.position,point);
            for (int n=0;n<5;n++)
            {
                view.Room.SimulateRoom(offset.y,(u,v)=>d);
                frame.Refresh(true);
            }
            Check(frame.CanMark,"Spatial stable floor mark");
            frame.Mark();
        }
        frame.Refresh(true);
        frame.Mark();
        Check(frame.Valid && Mathf.Abs(frame.Baseline-1.5f)<.01f &&
            Quaternion.Angle(frame.Heading,yaw)<.1f,"Spatial registration in independent world frame");
        cam.LookAt(offset+yaw*new Vector3(z==0 ? .82f : -.82f,1.62f,4-z));
    }

    IEnumerable SpatialScenario()
    {
        var wire=new Packet();
        var cmd=new Command{seq=1,baseline=1.5f,lean=new Vector3(0,1.5f,2)};
        int size=wire.Write(cmd,false,123456);
        Check(!wire.Read(size,new Command()) && !wire.Read(size,new Command(),false,123457),
            "Spatial rejects classic protocol and wrong PIN");
        Begin(15,null);
        peer.Begin(16,"127.0.0.1");
        Check(peer.game==null && peer.pairingIp!=null,"Spatial pairing before sharing poses");
        peer.spatialPin=spatialPin;
        peer.BeginSpatial(16,peer.pairingIp);
        RegisterFloor(Vector3.zero,Quaternion.identity,0);
        peer.RegisterFloor(new Vector3(3,1,-2),Quaternion.Euler(0,85,0),4);
        for(int phase=0;phase<3;phase++)
        {
            float end=Time.unscaledTime+.65f;
            while(Time.unscaledTime<end)
            {
                view.Room.SimulateRoom(0,(u,v)=>phase==1?1:7);
                peer.view.Room.SimulateRoom(1,(u,v)=>7);
                yield return null;
            }
            if (phase==0)
            {
                Check(SpatialReady && peer.SpatialReady && game.players.Count==2 &&
                    peer.actors[0].gameObject.activeSelf,"Spatial Wi-Fi duel aligned");
            }
            else if (phase==1)
            {
                Check(!actors[peer.game.you].gameObject.activeSelf,"Spatial cover hides drone");
                Fire();
            }
            else
            {
                Check(peer.hp==100 && game.Find(0).shots==1,"Spatial cover prevents damage");
                peer.Fire();
            }
        }
        float deadline=Time.unscaledTime+.5f;
        while (Time.unscaledTime<deadline)
        {
            view.Room.SimulateRoom(0,(u,v)=>7);
            peer.view.Room.SimulateRoom(1,(u,v)=>7);
            yield return null;
        }
        Check(hp==66 && peer.game.Find(0).hp==66,"Spatial remote hit synchronized");
        yield return new WaitForSeconds(.4f);
        Check(!CanPlay && !peer.CanPlay,"Spatial depth loss pauses duel");
        Leave(); peer.Leave();
        view.Cam.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        peer.view.Cam.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        yield return null;
    }

    IEnumerable ExploreAndMap()
    {
        Begin(11,null);
        yield return null;
        Check(exploring && CanCollect && game==null && !weapon.gameObject.activeSelf,
            "exploration accepts pickup search without starting a match");
        Leave();
        Check(!exploring && !CanCollect && selected==null, "exit exploration");

        // Use the editor depth source, never a physical camera or a network
        // room. Exercise the automatic entry path without a manual map action.
        var randomState = UnityEngine.Random.state;
        UnityEngine.Random.InitState(417);
        Begin(4,null);
        yield return null;
        Check(view.Room.Running && game==null, "AR HARD waits for depth");
        float end = Time.unscaledTime + 2;
        while (game==null && Time.unscaledTime<end)
        {
            view.Room.SimulateRoom(-1.35f, (u,v) => 5f);
            yield return null;
        }
        Check(game?.cover!=null && game.cover.UsesDepth && bots.Count>0 && bots.Count<=3,
            "AR HARD automatic placement from simulated floor and depth");
        var first = actors[-1];
        var start = first.position;
        bool walked = false;
        // Allow a route blocked by another patrol to be replanned.
        end = Time.unscaledTime + 5;
        while (!walked && Time.unscaledTime<end)
        {
            view.Room.SimulateRoom(-1.35f, (u,v) => 5f);
            yield return null;
            walked = Vector3.Distance(first.position,start)>.10f &&
                first.GetComponentInChildren<Animation>().IsPlaying("Forward");
        }
        UnityEngine.Random.state = randomState;
        Debug.Log($"Patrol displacement={Vector3.Distance(first.position,start):F3} walking={walked} root={first.GetChild(0).position.y:F3}");
        Check(walked && Mathf.Abs(first.GetChild(0).position.y+1.35f)<.01f,
            "AR HARD patrol uses forward animation at floor height");
        yield return new WaitForSeconds(.35f);
        Check(!CanPlay && !weapon.gameObject.activeSelf, "AR HARD stale depth pauses play");
        int trigger = input.trigger;
        Fire();
        Check(input.trigger==trigger, "AR HARD no firing without tracking");
        view.Room.SimulateRoom(-1.35f, (u,v) => 5f);
        yield return null;
        Check(CanPlay && weapon.gameObject.activeSelf && first.gameObject.activeSelf,
            "AR HARD depth recovery resumes the match");
        Leave();
        Check(!view.Room.Running && game==null && bots.Count==0, "AR HARD returns to menu");
    }

    void CheckDuelRules()
    {
        var m = new Match { duel = true };
        var a = m.Join(0);
        var b = m.Join(1);
        a.score=4;
        b.score=2;
        b.seen=Time.time-2;
        m.CheckGuest(Time.time,false);
        Check(m.duelPaused && m.Join(2)==null,"lost connection reserves duel seat");
        m.Apply(1,new Command { seq=1,trigger=1,aim=Vector3.forward });
        Check(b.shots==0 && a.hp==100,"no damage while reconnecting");
        m.CheckGuest(Time.time,false);
        Check(!m.duelPaused && b.score==2 && a.score==4,"same guest resumes score");
        m.CheckGuest(Time.time+7,false);
        Check(m.Over && m.abandoned && m.Join(2)==null,"expired seat cannot inherit score");
        var packet=new Packet();
        m.Record();
        int n=packet.Write(m);
        packet.Recipient(1);
        var copy=new Match();
        Check(packet.Read(n,copy,0) && copy.abandoned && copy.winner==0,"abandonment mirrored");
        var fresh=new Match {duel=true};
        Check(fresh.Join(0).score==0 && fresh.Join(2).score==0,"new duel resets both scores");
    }

    IEnumerator Scenarios()
    {
        yield return null;
        Check(game == null && view.Ready && !weapon.gameObject.activeSelf &&
              Resources.Load<Texture2D>("FirstShootAR"),"scene boot and menu");
        Check(defeat.clip && Mathf.Abs(defeat.clip.length-2.25f)<.01f &&
              Resources.Load<Shader>("Impact"),"death assets loaded, listener paused");
        CheckHouseMap05();
        CheckDuelRules();
        CheckOrderedActions();
        Begin(0,null);
        yield return new WaitForSeconds(.3f);
        Check(game.players.Count==4 && bots.Count==3 && weapon.gameObject.activeSelf,"training spawns three bots and Glock");
        int scouts = 0;
        foreach (var bot in bots.Values)
        {
            var skin = bot.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin.sharedMesh.name == "Scout") scouts++;
            var motion = bot.GetComponentInChildren<Animation>();
            Check(skin.bones.Length==78 && motion.isPlaying && skin.sharedMaterial,
                bot.name+" rig and animation "+skin.sharedMesh.name);
            var mount = skin.transform.Find("Sidearm");
            Check(mount && Vector3.Distance(mount.TransformPoint(new Vector3(.015f,-.082f,-.139f)),
                  skin.bones[40].position)<.003f,bot.name+" pistol pivots at wrist");
            Check(Vector3.Distance(mount.TransformPoint(new Vector3(-.051f,-.110f,-.111f)),
                  skin.bones[11].position)<.025f,bot.name+" second hand supports pistol");
        }
        Check(scouts==1,"two distinct soldier meshes");
        CheckFirstPersonGrip();
        CaptureBots();
        EquipSecondPistol();
        Check(Dual && offhand.gameObject.activeInHierarchy &&
              !weapon.Find("SupportHand").gameObject.activeSelf,"second Glock hides support");
        CloseLoot();
        yield return null;
        Check(!Dual && !offhand.gameObject.activeSelf && weapon.Find("SupportHand").gameObject.activeSelf,
            "leaving dual restores grip");

        var cam = view.Cam.transform;
        cam.rotation = Quaternion.Euler(-60,0,0);
        Fire(); Fire();
        yield return new WaitForSeconds(.28f);
        Check(game.Find(0).ammo==16 && game.Find(0).hits==0,"miss and rapid duplicate input");
        Reload();
        yield return new WaitForSeconds(.1f);
        Fire();
        Check(game.Find(0).reload>0 && game.Find(0).ammo==16,"reload blocks shots");
        yield return new WaitForSeconds(1.5f);
        Check(game.Find(0).ammo==17,"reload completes");
        for (int i=0;i<3;i++)
        {
            cam.LookAt(actors[-1].position - Vector3.up*.4f);
            Fire();
            yield return new WaitForSeconds(.3f);
        }
        Check(game.Find(0).score==1 && game.Find(-1).hp==0 && !actors[-1].gameObject.activeSelf,
            "moving bot eliminated by three hits");
        yield return new WaitForSeconds(2.7f);
        Check(game.Find(-1).life==1 && actors[-1].gameObject.activeSelf && game.Find(-1).shots>0,
            "bot attack and respawn");
        Leave();
        cam.rotation = Quaternion.identity;
        yield return null;
        Check(actors.Count==0 && game==null && !weapon.gameObject.activeSelf,"training closes");
        foreach (var step in EcoScenario()) yield return step;
        Begin(2,"bad-ip");
        Check(game==null && !string.IsNullOrEmpty(error),"invalid host rejected");

        peer = new GameObject("Local P2").AddComponent<Arena>();
        peer.music = false;
        peer.view.Cam.enabled = false;
        peer.view.Cam.GetComponent<AudioListener>().enabled = false;
        Begin(3,null);
        peer.Begin(2,"127.0.0.1");
        yield return new WaitForSeconds(.55f);
        Check(game.players.Count==4 && peer.game.you==1 && bots.Count==2 && peer.bots.Count==2,
            "mixed room via UDP loopback");
        cam.LookAt(actors[-1].position-Vector3.up*.4f);
        Fire();
        yield return new WaitForSeconds(.3f);
        Check(game.Find(-1).hp==66 && peer.game.Find(-1).hp==66 &&
            game.Find(0).hits==1 && peer.game.Find(0).hits==1,"mixed room bot damage mirrored");
        cam.rotation = Quaternion.identity;
        peer.Leave(); Leave();
        yield return null;
        foreach (var step in Duel()) yield return step;
        Begin(1,null);
        peer.Begin(2,"127.0.0.1");
        yield return new WaitForSeconds(.45f);
        Check(game.players.Count==2 && peer.game.players.Count==2 && peer.game.you==1 &&
              actors.Count==1 && peer.actors.Count==1,"PvP rebind and both avatars");
        peer.Fire();
        yield return new WaitForSeconds(.3f);
        Check(hp==66 && peer.game.Find(0).hp==66 && peer.hitText.Contains("P1") && damageText.Contains("P2"),
            "client hit, host damage, both HUD messages");
        for (int round=1; round<=5; round++)
        {
            for (int i=1;i<=3;i++)
            {
                Fire();
                yield return new WaitForSeconds(.3f);
                int expected = Math.Max(0,100-i*34);
                Check(game.Find(1).hp==expected && peer.hp==expected && peer.game.Find(1).hp==expected,
                    $"kill {round} shot {i} host/client HP {expected}");
            }
            Check(peer.damageText.Contains("P1") && hitText.Contains("P2") && game.Find(0).dealt==32 &&
                peer.game.Find(1).loss==32 && !peer.weapon.gameObject.activeSelf &&
                game.Find(0).score==round && peer.game.Find(0).score==round &&
                Time.unscaledTime-peer.deathStart<1,"death and score confirmed on both sides");
            int trigger = peer.input.trigger;
            peer.Fire();
            Check(peer.input.trigger==trigger,"dead player cannot fire");
            if (round==5) break;
            yield return new WaitForSeconds(2.55f);
            Check(peer.hp==100 && peer.game.Find(1).life==round && peer.game.Find(1).ammo==17 &&
                  peer.weapon.gameObject.activeSelf,"client respawn and ammo");
        }
        Check(game.winner==0 && peer.game.winner==0,"five kills and same winner");
        using (var late = new Lan("127.0.0.1"))
        {
            late.Send(new Command {seq=1});
            yield return new WaitForSeconds(.3f);
            Check(game.players.Count==2,"no new entrants after final score");
        }
        Leave();
        yield return new WaitForSeconds(7.3f);
        Check(peer.game!=null && peer.game.winner==0,"client keeps result after host leaves");
        peer.Leave();
        Check(peer.game==null && peer.actors.Count==0 && game==null,"both sessions close");
        peer.Begin(2,"127.0.0.1");
        yield return new WaitForSeconds(7.4f);
        Check(peer.game==null && peer.error.Contains("Sem resposta"),"unreachable host returns to menu");
        if (Environment.GetEnvironmentVariable("FSAR_PRIVATE_ONLINE")=="1")
            foreach (int mode in new[]{13,7,8,17})
                foreach (var step in PrivateOnline(mode)) yield return step;
        foreach (var step in ExploreAndMap()) yield return step;
        foreach (var step in SpatialScenario()) yield return step;
    }
}
#endif
