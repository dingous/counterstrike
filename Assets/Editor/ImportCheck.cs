using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

internal static class ImportCheck
{
    public static void Validate()
    {
        ArenaSetup.Configure();
        var bodies = Resources.LoadAll<Mesh>("Operators");
        var movement = Resources.LoadAll<AnimationClip>("Operators");
        var shader = Resources.Load<Shader>("Uniform");
        foreach (var body in bodies)
            Debug.Log($"Bot {body.name}: {body.vertexCount} vertices, {body.bindposes.Length} bones.");
        if (bodies.Length != 2 || !bodies.Any(m => m.name == "Scout") ||
            bodies.Any(m => m.bindposes.Length == 0 || m.vertexCount < 1000) ||
            !new[]{"Aim","Left","Right"}.All(n => movement.Any(c => c.name == n && c.legacy && c.length > 0)) ||
            !shader || ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Falha ao importar soldados ou movimentos.");
        Debug.Log("Bot import OK: " + string.Join(", ",movement.Select(c=>c.name)));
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
