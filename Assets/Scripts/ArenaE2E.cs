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
        deadline = EditorApplication.timeSinceStartup + 100;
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

    IEnumerator Scenarios()
    {
        yield return null;
        Check(game == null && view.Ready && !weapon.gameObject.activeSelf &&
              Resources.Load<Texture2D>("FirstShootAR"),"scene boot and menu");
        Check(defeat.clip && Mathf.Abs(defeat.clip.length-2.25f)<.01f &&
              Resources.Load<Shader>("Impact"),"death assets loaded, listener paused");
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
        }
        Check(scouts==1,"two distinct soldier meshes");
        CaptureBots();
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
        peer.Leave(); Leave();
        yield return null;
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
    }
}
#endif
