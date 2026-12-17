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
    bool OutsideRoom => (view.Cam.transform.position - origin).sqrMagnitude > .42f * .42f;
    bool CanPlay => !WaitingOnline && view.Ready && (game?.cover == null || (view.Room.Fresh && !OutsideRoom));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!FindAnyObjectByType<Arena>()) new GameObject("First Shoot AR").AddComponent<Arena>();
    }

    void Awake()
    {
        Application.targetFrameRate = 60;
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
        if (mode == 11) { exploring = true; error = null; return; }
        if (mode == 4)
        {
            error = null;
            scanStarted = Time.unscaledTime;
            view.Room.Enable(true);
            return;
        }
        if (mode == 6) { Leave(); return; }
        bool hard = mode == 5;
        if (hard)
        {
            if (!view.Room.Fresh || !view.Ready) return;
            mode = 0;
        }
        var cam = view.Cam.transform;
        var forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (forward.sqrMagnitude < .65f) { error = "Mantenha o celular na altura dos olhos e mire à frente."; return; }
        if (hard && Mathf.Abs(cam.forward.y) > .18f)
        {
            error = "Nivele o celular e toque em MAPEAR novamente.";
            return;
        }
        try
        {
            if (mode >= 7)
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
        if (online == null) StartMatch(mode, ip, hard);
    }

    void StartMatch(int mode, string ip, bool hard)
    {
        view.Room.Enable(hard, laserEnabled);
        client = mode == 2;
        address = online != null ? (quick ? "RÁPIDA" : "SALA " + online.Code) :
            client ? ip : mode == 0 ? "TREINO" : LocalIP();
        game = new Match();
        input = new Command();
        kick = marker = hurt = nextSync = nextFire = hits = taken = 0;
        deathStart = -100;
        hitText = damageText = null;
        hp = 100;
        lastUpdate = Time.time;
        if (client) return;
        game.Join(0);
        if (mode == 0 || mode == 3)
        {
            game.Join(-1);
            game.Join(-2);
            if (mode == 0) game.Join(-3);
        }
        if (hard)
        {
            var cover = new HardCover(view.Room, origin, heading, game.Find(0).Home);
            if (!cover.Scan(view.Cam))
            {
                game = null;
                error = "Sem espaço para três bots. Mire em uma área mais aberta e toque em MAPEAR.";
                return;
            }
            game.cover = cover;
            address = $"AR HARD   /   {cover.Shelters} ABRIGOS";
            foreach (var bot in game.players) if (bot.id < 0) cover.Place(bot);
        }
    }

    void Leave(string reason = null)
    {
        if (beam) beam.enabled = false;
        CloseLoot();
        exploring = false;
        online?.Dispose();
        online = null;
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

    void Update()
    {
        view.Room.Refresh(view.Ready);
        if (game == null && online == null && !exploring && !view.Room.Running && Menu.SearchingLan)
            (discovery ??= new Lan.Discovery()).Poll();
        else if (discovery != null) { discovery.Dispose(); discovery = null; }
        if (exploring)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Leave();
            else UpdateLoot();
            return;
        }
        if (online != null && game?.Over != true)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { Leave(); return; }
            if (game == null && online.Connected)
                StartMatch(online.Id != 0 ? 2 : online.Mixed ? 3 : 1, null, false);
            if (game != null) online.Poll(ref game, ref lastUpdate);
            if (online.Error != null && game?.Over != true) { Leave(online.Error); return; }
        }
        if (view.Room.Running && game == null && Input.GetKeyDown(KeyCode.Escape)) Leave();
        if (game == null) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { Leave(); return; }
        if (lan != null && !game.Over) lan.Poll(ref game, ref lastUpdate);
        // Keep the final result locally even after the host closes its socket.
        // The host continues to retransmit it in case the first datagram was lost.
        if (client && game.Over && lan != null)
        {
            lan.Dispose();
            lan = null;
        }
        if (client && game.Over && online != null)
        {
            online.Dispose();
            online = null;
        }
        if (client && !game.Over && Time.time - lastUpdate > (online != null ? 24 : 7))
        {
            Leave(online != null ? "Sem resposta do anfitrião." : "Sem resposta. Confira o IP e a rede ou se a sala está cheia.");
            return;
        }

        var cam = view.Cam;
        var inverse = Quaternion.Inverse(heading);
        input.seq++;
        var local = game.Find(game.you);
        if (local != null) input.life = local.life;
        floorOffset = Mathf.MoveTowards(floorOffset, view.Room.EyeOffset(origin), .28f * Time.deltaTime);
        input.lean = PlayerDisplacement(inverse * (cam.transform.position - origin));
        bool ready = CanPlay;
        if (ready && !game.Over)
        {
            if (Input.GetKeyDown(KeyCode.Space)) Fire();
            if (Input.GetKeyDown(KeyCode.R)) Reload();
        }
        if (!client)
        {
            if (ready) game.Apply(0, input);
            else if (game.cover != null) local.trigger = input.trigger;
            if (ready && game.cover != null)
                foreach (var bot in game.players)
                    if (bot.id < 0) game.cover.AlignFloor(bot, floorOffset);
            if (lan != null || ready || online != null && online.Connected)
                game.Advance(Time.deltaTime, lan, online != null);
        }
        if ((lan != null || online != null && online.Connected && !(client && game.Over)) &&
            (game.dirty || Time.time >= nextSync))
        {
            nextSync = Time.time + (game.Over && online != null ? 1f : .05f);
            if (online != null)
            {
                if (client) online.Send(input);
                else online.Broadcast(game);
            }
            else if (client) lan.Send(input);
            else lan.Broadcast(game);
        }
        var me = game.Find(game.you);
        if (me == null) return;
        effects.Observe(me, ready && me.hits > hits, ready && me.taken > taken,
            ready && !game.Over, game.cover?.BlockedUntil ?? 0);
        kick = Mathf.Max(0, kick - Time.deltaTime * 6);
        marker = Mathf.Max(0, marker - Time.deltaTime);
        hurt = Mathf.Max(0, hurt - Time.deltaTime);
        if (me.hits > hits)
        {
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
        }
        hits = me.hits;
        taken = me.taken;
        hp = me.hp;
        bool active = ready && !game.Over;
        weapon.gameObject.SetActive(active && hp > 0);
        if (!Dual) Actors.AnimateWeapon(weapon, kick, me.reload > 0 ? 1 - me.reload / 1.4f : 0, cam);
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
                }
                else actor = Actors.Drone();
                actors.Add(p.id, actor);
            }
            actor.gameObject.SetActive(active && p.hp > 0);
            actor.position = game.cover != null ? game.cover.World(p.pos)
                : cam.transform.position + rotate * (p.pos - me.Home) - heading * input.lean;
            if (p.id < 0) bots[p.id].Display(p, cam.transform.position, game.cover != null);
            else actor.LookAt(cam.transform);
        }
        UpdateLoot();
    }

    void Fire()
    {
        var me = game.Find(game.you);
        if (me == null || me.hp <= 0 || me.reload > 0 || me.ammo <= 0 ||
            Time.unscaledTime < nextFire || game.Over || !CanPlay) return;
        // Capture exactly the camera ray and displacement used to draw this frame.
        // Later packets repeat them unchanged even when the phone keeps moving.
        var ray = view.Cam.ViewportPointToRay(new Vector3(.5f,.5f,0));
        input.aim = Quaternion.Inverse(heading) * ray.direction;
        input.shotLean = game.cover == null ? input.lean :
            Quaternion.Inverse(heading) * (view.Cam.transform.position - origin);
        game.cover?.Capture(view.Cam.transform.position, ray.direction);
        input.shotTick = game.tick;
        input.shotLife = me.life;
        input.trigger++;
        effects.Shoot(Dual, LeftShot);
        kick = 1;
        nextFire = Time.unscaledTime + .22f;
        nextSync = 0;
        if (client)
        {
            input.seq++;
            if (online != null) online.Send(input);
            else lan.Send(input);
            nextSync = Time.time + .05f;
        }
    }
    void Reload()
    {
        var me = game.Find(game.you);
        if (me == null || me.hp <= 0 || me.reload > 0 || me.ammo <= 0 ||
            me.ammo >= 17 || game.Over || !CanPlay) return;
        input.magazine++;
        nextSync = 0;
    }
}
