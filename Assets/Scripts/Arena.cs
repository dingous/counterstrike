using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

public sealed partial class Arena : MonoBehaviour
{
    ArView view;
    Transform weapon;
    Lan lan;
    Lan.Discovery discovery;
    OnlineRoom online;
    bool exploring, quick;
    bool WaitingOnline => online != null && (!online.Connected || client && Time.time - lastUpdate > 2);
    Match game;
    Command input;
    readonly Dictionary<int, Transform> actors = new Dictionary<int, Transform>();
    readonly Dictionary<int, BotView> bots = new Dictionary<int, BotView>();
    readonly List<int> gone = new List<int>();
    Vector3 origin;
    Quaternion heading;
    bool client;
    float lastUpdate, nextSync, kick, marker, hurt;
    int hits, taken, hp;
    float deathStart, nextFire;
    string hitText, damageText;
    AudioSource defeat;
    CombatAudio effects;
    bool music;
    string error, address;
    float scanStarted, floorOffset;
    bool basicScan, sawDepth;
    float nextScan;
    HardCover mapping;
    bool ecoRequested, leftHand, reduceMotion, blood;
    Vector3 ecoTransmitter;
    void ReplayEco() { Leave(); Begin(14,null); }
    void StartEco()
    {
        if (game?.eco == null || !CanPlay || !game.eco.paused) return;
        game.eco.paused = false;
        effects.EcoCue(0);
    }
    bool EcoVisible(Pilot p)
    {
        if (!actors.TryGetValue(p.id,out var actor) || !actor.gameObject.activeInHierarchy) return false;
        var point = view.Cam.WorldToViewportPoint(actor.position - Vector3.up*.28f);
        return point.z > 0 && point.x > .08f && point.x < .92f && point.y > .12f && point.y < .88f;
    }

    void DrawOptions()
    {
        var layout = new CombatLayout(Screen.safeArea,Screen.height);
        scale = layout.Scale;
        if (scale<=0) return;
        Panel(layout.Safe,Dark);
        Caption(layout.Center(500,58,-188),"AJUSTES DE COMBATE",26,Cyan);
        void Toggle(string label, string key, ref bool enabled, float y)
        {
            if (!Button(layout.Center(480,70,y),label + (enabled ? "   •   SIM" : "   •   NÃO"),
                enabled ? Cyan : Color.white,Dark)) return;
            enabled = !enabled;
            PlayerPrefs.SetInt(key,enabled ? 1 : 0);
        }
        Toggle("TIRO À ESQUERDA","LeftFire",ref leftHand,-98);
        Toggle("REDUZIR MOVIMENTO","ReduceMotion",ref reduceMotion,-12);
        Toggle("EXIBIR SANGUE","ShowBlood",ref blood,74);
        if (Button(layout.Center(480,68,177),"VOLTAR",Red,Dark)) Menu.Options = false;
    }
    bool FloorOnly => basicScan && !sawDepth && Time.unscaledTime - scanStarted >= 6f;
    bool NeedsFloor => game?.Find(-1) != null && !view.Room.FloorReady;
    // The online protocol limits eye displacement to 42 cm. Never silently
    // shift the ground to compensate for a phone outside that range.
    bool OutOfHeight => game?.cover == null && game?.Find(-1) != null &&
        view.Room.HasFloor && Mathf.Abs(view.Room.EyeOffset(view.Cam.transform.position)) > .42f;
    bool CanPlay => !suspended && !DuelWaiting && !WaitingOnline && view.Ready && !NeedsFloor && !OutOfHeight &&
        (game?.spatial!=true || SpatialReady) &&
        (game?.cover == null || !game.cover.UsesDepth || view.Room.Fresh);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!FindAnyObjectByType<Arena>()) new GameObject("First Shoot AR").AddComponent<Arena>();
    }

    void Awake()
    {
        Application.targetFrameRate = 60;
        leftHand = PlayerPrefs.GetInt("LeftFire",0)!=0;
        reduceMotion = PlayerPrefs.GetInt("ReduceMotion",0)!=0;
        blood = PlayerPrefs.GetInt("ShowBlood",1)!=0;
        view = gameObject.AddComponent<ArView>();
        view.Cam.gameObject.AddComponent<AudioListener>();
        defeat = gameObject.AddComponent<AudioSource>();
        defeat.playOnAwake = false;
        defeat.spatialBlend = 0;
        defeat.volume = .55f;
        defeat.clip = Resources.Load<AudioClip>("Defeat");
        effects = new CombatAudio(gameObject);
        music = PlayerPrefs.GetInt("DefeatMusic", 1) != 0;
        var key = new GameObject("Key").AddComponent<Light>();
        key.type = LightType.Directional;
        key.intensity = 1.2f;
        key.transform.rotation = Quaternion.Euler(45,-35,0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.55f,.58f,.62f);
        weapon = Actors.Weapon(view.Cam);
        weapon.gameObject.SetActive(false);
    }

    static string LocalIP()
    {
        try
        {
            foreach (var net in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (net.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                foreach (var ip in net.GetIPProperties().UnicastAddresses)
                {
                    var a = ip.Address;
                    if (a.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a)) continue;
                    var b = a.GetAddressBytes();
                    if (b[0] == 192 && b[1] == 168 || b[0] == 10 || b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                        return a.ToString();
                }
            }
        }
        catch (Exception) { }
        return "Veja o IP no Wi-Fi";
    }

    void Begin(int mode, string ip)
    {
        if (mode==15 || mode==16) { BeginSpatial(mode,ip); return; }
        ecoRequested = mode == 14;
        if (ecoRequested) mode = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
        if (mode == 0 || mode == 4)
        {
            basicScan = mode == 0;
            sawDepth = false;
            mode = 4;
        }
#endif
        if (mode == 11) { exploring = true; error = null; return; }
        if (mode == 4)
        {
            error = null;
            mapping = null;
            scanStarted = nextScan = Time.unscaledTime;
            origin = view.Cam.transform.position;
            heading = Quaternion.identity;
            view.Room.Enable(true);
            return;
        }
        if (mode == 6) { Leave(); return; }
        var cam = view.Cam.transform;
        var forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (forward.sqrMagnitude < .65f) { error = "Mantenha o celular na altura dos olhos e mire à frente."; return; }
        try
        {
            if (mode >= 7 && mode != 12)
            {
                quick = mode == 10;
                online = new OnlineRoom(mode, ip);
            }
            else if (mode != 0) lan = new Lan(ip);
        }
        catch (Exception e) when (e is SocketException || e is ArgumentException)
        {
            error = "Falha na rede. Confira o IPv4, a conexão Wi-Fi e a porta UDP 38471.";
            return;
        }
        error = null;
        heading = Quaternion.LookRotation(forward);
        origin = cam.position;
        floorOffset = view.Room.EyeOffset(origin);
        if (online == null) StartMatch(mode, ip, false);
    }

    void StartMatch(int mode, string ip, bool hard)
    {

        bool useDepth = hard && !FloorOnly || mode==15 || mode==16;
        view.Room.Enable(useDepth, laserEnabled);
        client = mode == 2 || mode==16;
        address = online != null ? (quick ? "RÁPIDA" : "SALA " + online.Code) :
            client ? ip : mode == 0 ? "TREINO" : LocalIP();
        ResetDuelLog();
        game = new Match { duel = mode == 12 || mode == 13, spatial = mode==15 || mode==16 };
        if (mode==17) game.coop = new Coop();
        input = new Command();
        kick = marker = hurt = nextSync = nextFire = hits = taken = 0;
        ClearDamageNumbers();
        deathStart = -100;
        hitText = damageText = null;
        hp = 100;
        lastUpdate = Time.time;
        if (client) return;
        game.Join(0);
        if (!hard && (mode == 0 || mode == 3 || mode==17))
        {
            game.Join(-1);
            game.Join(-2);
            if (mode == 0) game.Join(-3);
        }
        if (hard)
        {
            var cover = game.cover = mapping;
            mapping = null;
            address = useDepth ? "AR • PATRULHA" : "TREINO • SÓ PISO";
            for (int n = 1; n <= cover.Capacity; n++) cover.Place(game.Join(-n));
        }
        if (ecoRequested)
        {
            game.eco = new EcoMission { paused = true, inView = EcoVisible };
            ecoTransmitter = view.Cam.transform.position + view.Cam.transform.forward * .6f - Vector3.up*.12f;
            address = "OPERAÇÃO ECO";
        }
    }

    void Leave(string reason = null)
    {
        ResetDuelLog();
        CloseReplay();
        frame = null;
        pairingIp = null;
        pairingCode = "";
        spatialPin = 0;
        spatialBlockedUntil = 0;
        ecoRequested = basicScan = false;
        if (beam) beam.enabled = false;
        CloseLoot();
        exploring = false;
        online?.Dispose();
        online = null;
        mapping = null;
        view.Room.Enable(false);
        error = reason;
        defeat.Stop();
        effects.Stop();
        lan?.Dispose();
        lan = null;
        game = null;
        weapon.gameObject.SetActive(false);
        foreach (var actor in actors.Values) Destroy(actor.gameObject);
        actors.Clear();
        bots.Clear();
    }

    void OnDestroy()
    {
        CloseReplay();
        if (laserMaterial) Destroy(laserMaterial);
        CloseLoot();
        discovery?.Dispose();
        online?.Dispose();
        lan?.Dispose();
    }

    Vector3 PlayerDisplacement(Vector3 displacement)
    {
        const float radius = .42f;
        if (game.cover != null || !view.Room.HasFloor)
            return Vector3.ClampMagnitude(displacement, radius);

        // Keep the same displacement for rendering, the host and the captured shot.
        // Reserve vertical space first within the existing network movement limit.
        float y = Mathf.Clamp(displacement.y - floorOffset, -radius, radius);
        displacement.y = 0;
        displacement = Vector3.ClampMagnitude(displacement, Mathf.Sqrt(Mathf.Max(0, radius*radius - y*y)));
        displacement.y = y;
        return displacement;
    }

    bool suspended;
    void OnApplicationPause(bool pause)
    {
        suspended = pause;
        if (!pause) return;
        if (beam) beam.enabled = false;
        if (game?.spatial == true)
        {
            frame?.Reset();
            input.baseline = 0;
            var local = game.Find(game.you);
            if (local != null) local.baseline = 0;
        }
        effects?.Stop();
        if (defeat) defeat.Stop();
    }

    void Update()
    {
        if (suspended) return;
        if (Menu.Options && Input.GetKeyDown(KeyCode.Escape)) Menu.Options = false;
        view.Room.Refresh(view.Ready);
        if (pairingIp!=null)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Leave();
            return;
        }
        if (game?.spatial==true && !game.Over)
        {
            RefreshSpatial();
            // A remote shot can arrive in Poll before this frame's local
            // command. Revoke the host pose immediately on tracking loss.
            if (!client && input.baseline==0) game.Find(0).baseline=0;
        }
        if (game == null && view.Room.Running && view.Room.Fresh) sawDepth = true;
        if (game == null && online == null && !exploring && !view.Room.Running && Menu.SearchingLan)
            (discovery ??= new Lan.Discovery()).Poll();
        else if (discovery != null) { discovery.Dispose(); discovery = null; }
        if (exploring)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Leave();
            else UpdateLoot();
            return;
        }
        if (online != null && (game?.Over != true || game.duel))
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { Leave(); return; }
            if (game == null && online.Connected)
                StartMatch(online.Id != 0 ? 2 : online.Cooperative ? 17 : online.DuelHost ? 13 : online.Mixed ? 3 : 1, null, false);
            if (game != null) online.Poll(ref game, ref lastUpdate);
            if (online.Error != null && game?.Over != true) { Leave(online.Error); return; }
        }
        if (view.Room.Running && game == null)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { Leave(); return; }
            if (!view.Ready || !view.Room.FloorReady || (!view.Room.Fresh && !FloorOnly)) return;
            if (mapping == null || mapping.UsesDepth == FloorOnly)
                mapping = new HardCover(view.Room, origin, heading, Vector3.back*2.6f, !FloorOnly, view.Cam);
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + .3f;
            if (!mapping.Scan(view.Cam)) return;
            StartMatch(0, null, true);
        }
        if (game == null) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { Leave(); return; }
        if (lan != null && (!game.Over || game.duel)) lan.Poll(ref game, ref lastUpdate);
        UpdateReplay();
        UpdateDuelConnection();
        // Keep the final result locally even after the host closes its socket.
        // The host continues to retransmit it in case the first datagram was lost.
        if (client && game.Over && !game.duel && lan != null)
        {
            lan.Dispose();
            lan = null;
        }
        if (client && game.Over && !game.duel && online != null)
        {
            online.Dispose();
            online = null;
        }
        if (client && !game.Over && Time.time - lastUpdate > (online != null ? 24 : 7))
        {
            Leave(online != null ? "Sem resposta do anfitrião." : game.spatial ?
                "Sem resposta. Confira PIN, Wi-Fi e se a sala está livre." : "Sem resposta. Confira o IP e a rede ou se a sala está cheia.");
            return;
        }

        var cam = view.Cam;
        var inverse = Quaternion.Inverse(heading);
        input.seq++;
        var local = game.Find(game.you);
        if (local != null) input.life = local.life;
        floorOffset = view.Room.EyeOffset(origin);
        if (view.Ready && !game.Over) game.cover?.Refresh(game);
        if (!game.spatial) input.lean = PlayerDisplacement(inverse * (cam.transform.position - origin));
        bool ready = CanPlay;
        input.paused = !ready || online?.Cooperative==true && client && local==null;
        if (client) input.Observe(local, ready && !game.Over);
        if (ready && !game.Over && game.eco?.paused != true)
        {
            if (Input.GetKeyDown(KeyCode.Space)) Fire();
            if (Input.GetKeyDown(KeyCode.R)) Reload();
        }
        if (!client)
        {
            if (ready || game.spatial || game.coop!=null) game.Apply(0, input);
            else if (game.cover != null) local.trigger = input.trigger;
            int warning = game.eco?.attacker ?? 0;
            bool wasOver = game.Over;
            if (!DuelWaiting && (lan != null || ready || online != null && online.Connected))
                game.Advance(Time.deltaTime, lan, online != null);
            if (game.eco != null && !wasOver)
            {
                if (game.eco.won) effects.EcoCue(2);
                else if (warning == 0 && game.eco.attacker != 0) effects.EcoCue(1);
            }
        }
        if ((lan != null || online != null && online.Connected && !(client && game.Over)) &&
            (game.dirty || Time.time >= nextSync))
        {
            nextSync = Time.time + (game.Over && online != null ? 1f : .05f);
            if (online != null)
            {
                if (client) online.Send(input.Ordered());
                else online.Broadcast(game);
            }
            else if (client) lan.Send(input.Ordered());
            else lan.Broadcast(game);
        }
        var me = game.Find(game.you);
        if (me == null) return;
        if (game.duel) ObserveDuel(me);
        effects.Observe(me, ready && me.hits > hits, ready && me.taken > taken,
            ready && !game.Over, game.cover?.BlockedUntil ?? 0);
        kick = Mathf.Max(0, kick - Time.deltaTime * 6);
        marker = Mathf.Max(0, marker - Time.deltaTime);
        hurt = Mathf.Max(0, hurt - Time.deltaTime);
        if (me.hits > hits)
        {
            ShowDamageNumber(me.dealt);
            marker = me.remaining == 0 ? 1.3f : .7f;
            hitText = me.remaining == 0 ? $"VOCÊ ELIMINOU {Pilot.Label(me.victim)}"
                : $"ACERTO EM {Pilot.Label(me.victim)}    −{me.dealt}    •    {me.remaining} DE VIDA";
        }
        if (me.taken > taken)
        {
            hurt = .95f;
            damageText = me.hp <= 0 ? $"{Pilot.Label(me.attacker)} ELIMINOU VOCÊ"
                : $"{Pilot.Label(me.attacker)} ATINGIU VOCÊ    −{me.loss}";
        }
        if (hp > 0 && me.hp == 0)
        {
            deathStart = Time.unscaledTime;
            if (music && defeat.clip) defeat.Play();
        }
        if (hp == 0 && me.hp > 0)
        {
            defeat.Stop();
            hurt = marker = 0;
            ClearDamageNumbers();
        }
        hits = me.hits;
        taken = me.taken;
        hp = me.hp;
        bool active = ready && !game.Over && game.coop?.waiting!=true;
        weapon.gameObject.SetActive(active && hp > 0);
        if (!Dual) Actors.AnimateWeapon(weapon, kick, me.reload > 0 ? 1 - me.reload / 1.4f : 0, cam, reduced: reduceMotion);
        gone.Clear();
        foreach (var id in actors.Keys)
            if (game.Find(id) == null || id == me.id) gone.Add(id);
        foreach (var id in gone) { Destroy(actors[id].gameObject); actors.Remove(id); bots.Remove(id); }

        var rotate = heading * Quaternion.Inverse(me.Facing);
        foreach (var p in game.players)
        {
            if (p == me) continue;
            if (!actors.TryGetValue(p.id, out var actor))
            {
                if (p.id < 0)
                {
                    var bot = BotView.Create(p);
                    bots.Add(p.id, bot);
                    actor = bot.transform;
                    game.cover?.BindMuzzle(p.id,actor.Find("Soldier/Sidearm/Flash"));
                }
                else actor = Actors.Drone();
                actors.Add(p.id, actor);
            }
            if (!game.spatial) actor.gameObject.SetActive(active && p.hp > 0 && (game.cover == null || game.cover.Supported(p)));
            actor.position = game.spatial ? SpatialTarget(p) : game.cover != null ? game.cover.World(p.pos)
                : cam.transform.position + rotate * (p.pos - me.Home) - heading * input.lean;
            if (game.spatial) actor.gameObject.SetActive(active && p.hp>0 && SpatialSight(actor.position)==1);
            if (p.id < 0) bots[p.id].Display(p, cam.transform.position, rotate, game.cover != null, game.cover?.Peeking(p) == true);
            else actor.LookAt(cam.transform);
        }
        UpdateLoot();
    }

    void Fire()
    {
        if (game.eco?.paused == true || game.coop?.waiting==true) return;
        var me = game.Find(game.you);
        if (me == null || me.hp <= 0 || me.reload > 0 || me.ammo <= 0 ||
            Time.unscaledTime < nextFire || game.Over || !CanPlay) return;
        // Capture exactly the camera ray and displacement used to draw this frame.
        // Later packets repeat them unchanged even when the phone keeps moving.
        var ray = view.Cam.ViewportPointToRay(new Vector3(.5f,.5f,0));
        input.aim = Quaternion.Inverse(heading) * ray.direction;
        input.shotLean = game.cover == null ? input.lean :
            Quaternion.Inverse(heading) * (view.Cam.transform.position - origin);
        game.cover?.Capture(view.Cam.transform.position, ray.direction,
            (Dual && ((input.trigger+1)&1)!=0 ? offhand : weapon).GetChild(0).position);
        if (game.spatial) CaptureSpatial(ray.direction);
        input.shotTick = game.tick;
        input.shotLife = me.life;
        input.trigger++;
        if (client) input.CaptureAction(me, false);
        effects.Shoot(Dual, LeftShot);
        kick = reduceMotion ? .15f : 1;
        nextFire = Time.unscaledTime + .22f;
        nextSync = 0;
        if (client)
        {
            input.seq++;
            if (online != null) online.Send(input.Ordered());
            else lan.Send(input.Ordered());
            nextSync = Time.time + .05f;
        }
    }
    void Reload()
    {
        if (game.eco?.paused == true || game.coop?.waiting==true) return;
        var me = game.Find(game.you);
        if (me == null || me.hp <= 0 || me.reload > 0 || me.ammo <= 0 ||
            me.ammo >= 17 || game.Over || !CanPlay) return;
        input.magazine++;
        if (client) input.CaptureAction(me, true);
        nextSync = 0;
    }
}
