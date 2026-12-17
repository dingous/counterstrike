using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

internal static class ImportCheck
{
    static void CheckControls()
    {
        if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.AutoRotation ||
            !PlayerSettings.allowedAutorotateToPortrait || !PlayerSettings.allowedAutorotateToLandscapeLeft ||
            !PlayerSettings.allowedAutorotateToLandscapeRight)
            throw new InvalidOperationException("Rotação do Android desativada.");

        int cases = 0;
        void Check(int width, int height, Rect safe)
        {
            var layout = new CombatLayout(safe,height);
            void Validate(params Rect[] boxes)
            {
                for (int i = 0; i < boxes.Length; i++)
                {
                    var box = boxes[i];
                    if (box.width <= 0 || box.height <= 0 || box.xMin < layout.Safe.xMin ||
                        box.yMin < layout.Safe.yMin || box.xMax > layout.Safe.xMax || box.yMax > layout.Safe.yMax)
                        throw new InvalidOperationException($"HUD fora da área segura {width}x{height} {box}");
                    for (int j = 0; j < i; j++)
                        if (boxes[j].Overlaps(box)) throw new InvalidOperationException(
                            $"HUD sobreposto {width}x{height} {boxes[j]} {box}");
                }
            }
            var s = layout.Scale;
            var aim = new Rect(width*.5f - 48*s, height*.5f - 61*s,96*s,90*s);
            Validate(layout.Info, layout.Music, layout.Exit, layout.Score, layout.Effects, layout.Laser, layout.Health,
                layout.Ammo, layout.Fire, layout.Pickup, aim, layout.Center(412,40,64), layout.Center(350,40,110));
            Validate(layout.ExploreTitle,layout.ExploreExit,aim,layout.Center(312,72,0.5f*safe.height/s-55));
            Validate(layout.Music,layout.Exit,layout.Center(460,400,6));
            Validate(layout.Music,layout.Exit,layout.Center(layout.Compact ? 520 : 750,88));
            cases++;
            layout = new CombatLayout(safe,height,true);
            Validate(layout.Info,layout.Music,layout.Exit,layout.Score,layout.Effects,layout.Laser,
                layout.Health,layout.Ammo,layout.Fire,layout.Pickup,aim);
            cases++;
        }
        foreach (var (w,h) in new[] { (320,568), (360,800), (720,1280), (1080,2400), (1440,3200),
            (1536,2048), (1600,2560), (1000,1000), (1080,1404) })
        {
            Check(w,h,new Rect(0,0,w,h));
            Check(w,h,new Rect(0,h*.02f,w,h*.93f));
            Check(h,w,new Rect(0,0,h,w));
            Check(h,w,new Rect(h*.05f,w*.03f,h*.94f,w*.97f));
            Check(h,w,new Rect(h*.01f,w*.03f,h*.94f,w*.97f));
        }
        Debug.Log($"HUD layouts OK: {cases}");
    }

    public static void Validate()
    {
        ArenaSetup.Configure();
        foreach (string name in new[] { "Shot1", "Shot2", "Shot3", "Reload", "Equip",
            "Confirm", "Eliminate", "Cover", "Damage1", "Damage2" })
        {
            var clip = Resources.Load<AudioClip>("CombatAudio/" + name);
            if (!clip || clip.channels != 1 || clip.frequency != 48000 || clip.length < .15f ||
                clip.length > 1.41f || (name == "Reload" && Mathf.Abs(clip.length - 1.4f) > .001f))
                throw new InvalidOperationException("Áudio de combate inválido: " + name);
        }
        Debug.Log("Combat audio OK: 10 mono clips at 48000 Hz");
        CheckControls();
        Menu.ValidateLayouts();
        var bodies = Resources.LoadAll<Mesh>("Operators");
        var movement = Resources.LoadAll<AnimationClip>("Operators");
        var shader = Resources.Load<Shader>("Uniform");
        foreach (var body in bodies)
            Debug.Log($"Bot {body.name}: {body.vertexCount} vertices, {body.bindposes.Length} bones.");
        if (bodies.Length != 2 || !bodies.Any(m => m.name == "Scout") ||
            bodies.Any(m => m.bindposes.Length == 0 || m.vertexCount < 1000) ||
            !new[]{"Aim","Left","Right","ScoutAim","ScoutLeft","ScoutRight","Forward","ScoutForward"}.All(n => movement.Any(c => c.name == n && c.legacy && c.length > 0)) ||
            !shader || ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Falha ao importar soldados ou movimentos.");
        Debug.Log("Bot import OK: " + string.Join(", ",movement.Select(c=>c.name)));
        BotRoomCheck.Validate();
        var music = Resources.Load<AudioClip>("Defeat");
        var impact = Resources.Load<Shader>("Impact");
        var sparks = Resources.Load<Shader>("CombatSparks");
        var laser = Resources.Load<Shader>("DepthLaser");
        if (!laser || ShaderUtil.ShaderHasError(laser))
            throw new InvalidOperationException("Falha ao importar o laser.");
        if (!sparks || ShaderUtil.ShaderHasError(sparks))
            throw new InvalidOperationException("Falha ao importar as partículas de combate.");
        if (!music || music.length <= 0 || music.length > Pilot.ReturnDelay ||
            !impact || ShaderUtil.ShaderHasError(impact))
            throw new InvalidOperationException("Falha ao importar efeitos de combate.");
        Debug.Log($"Impact FX imported: {impact.name}, {music.samples} samples, {music.frequency} Hz.");
        var gun = Resources.Load<GameObject>("Pistol");
        var surface = Resources.Load<Material>("Glock/Glock");
        var mesh = gun.GetComponentInChildren<MeshFilter>().sharedMesh;
        if (!mesh.isReadable || mesh.vertexCount == 0 || !surface || surface.shader.name != "Arena/Glock")
            throw new InvalidOperationException("Falha ao importar a Glock.");
        foreach (var name in new[] {"_MainTex","_BumpMap","_MetallicMap","_RoughnessMap"})
            if (!surface.GetTexture(name)) throw new InvalidOperationException("Mapa ausente " + name);
        Debug.Log($"Glock import OK: {mesh.vertexCount} vertices, 4 maps.");
        var settings = new ScriptCompilationSettings
        {
            target = BuildTarget.Android, group = BuildTargetGroup.Android
        };
        string path = "Library/ArenaScripts";
        System.IO.Directory.CreateDirectory(path);
        var result = PlayerBuildInterface.CompilePlayerScripts(settings,path);
        if (result.assemblies == null || result.assemblies.Count == 0)
            throw new InvalidOperationException("Falha na compilação Android.");
        Debug.Log("Android scripts OK: " + result.assemblies.Count);
    }
}
