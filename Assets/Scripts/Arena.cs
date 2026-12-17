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
    Match game;
    Command input;
    readonly Dictionary<int, Transform> drones = new Dictionary<int, Transform>();
    readonly List<int> gone = new List<int>();
    Vector3 origin;
    Quaternion heading;
    bool client;
    float lastUpdate, nextSync, kick, marker, hurt;
    int hits, shots, hp;
    string error, address;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!FindAnyObjectByType<Arena>()) new GameObject("First Shoot AR").AddComponent<Arena>();
    }

    void Awake()
    {
        Application.targetFrameRate = 60;
        view = gameObject.AddComponent<ArView>();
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
        var cam = view.Cam.transform;
        var forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (forward.sqrMagnitude < .65f) { error = "Mantenha o celular na altura dos olhos e mire à frente."; return; }
        try { if (mode != 0) lan = new Lan(ip); }
        catch (Exception e) when (e is SocketException || e is ArgumentException)
        {
            error = "Falha na rede. Confira o IPv4, a conexão Wi-Fi e a porta UDP 38471.";
            return;
        }
        error = null;
        client = mode == 2;
        address = client ? ip : mode == 0 ? "TREINO" : LocalIP();
        heading = Quaternion.LookRotation(forward);
        origin = cam.position;
        game = new Match();
        input = new Command();
        kick = marker = hurt = nextSync = hits = shots = 0;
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
    }

    void Leave(string reason = null)
    {
        error = reason;
        lan?.Dispose();
        lan = null;
        game = null;
        weapon.gameObject.SetActive(false);
        foreach (var drone in drones.Values) Destroy(drone.gameObject);
        drones.Clear();
    }

    void OnDestroy() => lan?.Dispose();

    void Receive(int sender, string json)
    {
        try
        {
            if (!client) { game.Apply(sender, JsonUtility.FromJson<Command>(json)); return; }
            var state = JsonUtility.FromJson<Match>(json);
            if (state == null || state.tick <= game.tick || state.you <= 0 || state.players == null ||
                state.players.Count > 8) return;
            foreach (var p in state.players)
                if (p == null || !(p.pos.sqrMagnitude < 25) || p.station < 0 || p.station > 7) return;
            if (state.Find(state.you) == null) return;
            game = state;
            lastUpdate = Time.time;
        }
        catch (ArgumentException) { } // Ignore malformed datagrams.
    }

    void Update()
    {
        if (game == null) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { Leave(); return; }
        lan?.Poll(Receive);
        if (client && Time.time - lastUpdate > 7) { Leave("Sem resposta. Confira o IP e a rede ou se a sala está cheia."); return; }

        var cam = view.Cam;
        var inverse = Quaternion.Inverse(heading);
        input.seq++;
        input.aim = inverse * cam.ViewportPointToRay(new Vector3(.5f,.5f,0)).direction;
        input.lean = Vector3.ClampMagnitude(inverse * (cam.transform.position - origin), .42f);
        if (view.Ready && !game.Over)
        {
            if (Input.GetKeyDown(KeyCode.Space)) Fire();
            if (Input.GetKeyDown(KeyCode.R)) Reload();
        }
        if (!client)
        {
            if (view.Ready) game.Apply(0, input);
            if (lan != null || view.Ready) game.Advance(Time.deltaTime, lan);
        }
        if (lan != null && Time.time >= nextSync)
        {
            nextSync = Time.time + .05f;
            if (client) lan.Send(0, JsonUtility.ToJson(input));
            else
            {
                game.tick++;
                foreach (var p in game.players)
                {
                    if (p.id <= 0) continue;
                    game.you = p.id;
                    lan.Send(p.id, JsonUtility.ToJson(game));
                }
                game.you = 0;
            }
        }
        var me = game.Find(game.you);
        if (me == null) return;
        kick = me.shots > shots ? 1 : Mathf.Max(0,kick - Time.deltaTime * 6);
        marker = me.hits > hits ? 1 : Mathf.Max(0,marker - Time.deltaTime * 5);
        hurt = me.hp < hp ? 1 : Mathf.Max(0,hurt - Time.deltaTime * 3);
        shots = me.shots;
        hits = me.hits;
        hp = me.hp;
        bool active = view.Ready && !game.Over;
        weapon.gameObject.SetActive(active && hp > 0);
        Actors.AnimateWeapon(weapon, kick, me.reload > 0 ? 1 - me.reload / 1.4f : 0);
        gone.Clear();
        foreach (var id in drones.Keys)
            if (game.Find(id) == null || id == me.id) gone.Add(id);
        foreach (var id in gone) { Destroy(drones[id].gameObject); drones.Remove(id); }

        var rotate = heading * Quaternion.Inverse(me.Facing);
        foreach (var p in game.players)
        {
            if (p == me) continue;
            if (!drones.TryGetValue(p.id, out var drone)) drones[p.id] = drone = Actors.Drone(p.id < 0);
            drone.gameObject.SetActive(active && p.hp > 0);
            drone.position = cam.transform.position + rotate * (p.pos - me.Home) - heading * input.lean;
            drone.LookAt(cam.transform);
        }
    }

    void Fire() { input.trigger++; nextSync = 0; }
    void Reload() { input.magazine++; nextSync = 0; }
}
