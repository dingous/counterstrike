using System;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

internal static class ImportCheck
{
    public static void Validate()
    {
        ArenaSetup.Configure();
        var music = Resources.Load<AudioClip>("Defeat");
        var impact = Resources.Load<Shader>("Impact");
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
