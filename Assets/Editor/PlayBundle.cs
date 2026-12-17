using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class PlayBundle
{
    public static void Build()
    {
        if (!Application.isBatchMode || EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new InvalidOperationException("Android batch mode required.");
        string key = Environment.GetEnvironmentVariable("FIRSTSHOOT_KEYSTORE");
        string password = Environment.GetEnvironmentVariable("FIRSTSHOOT_PASSWORD");
        if (!File.Exists(key) || string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Upload signing unavailable.");
        Environment.SetEnvironmentVariable("FIRSTSHOOT_PASSWORD", null);
        ArenaSetup.Configure();
        EditorUserBuildSettings.development = false;
        EditorUserBuildSettings.buildAppBundle = true;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = key;
        PlayerSettings.Android.keyaliasName = "firstshoot";
        PlayerSettings.Android.keystorePass = password;
        PlayerSettings.Android.keyaliasPass = password;
        string output = Path.GetFullPath($"Build/FirstShootAR-{PlayerSettings.Android.bundleVersionCode}.aab");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { "Assets/Arena.unity" },
            locationPathName = output,
            target = BuildTarget.Android,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Android bundle build failed.");
        Debug.Log("First Shoot AR bundle OK: " + report.summary.totalSize);
    }
}
#if UNITY_ANDROID
public sealed class PlayGradle : UnityEditor.Android.IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 9999;
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        PlayPermissions.Prepare(path);
        var properties = Path.Combine(path, "..", "gradle.properties");
        if (File.Exists(properties))
            File.AppendAllText(properties, "\norg.gradle.parallel=false\norg.gradle.workers.max=1\n");
    }
}
#endif

// AGP 9 rejects two libraries with the same namespace. Only edit the generated
// permissions AAR, never Unity's cached ARCore package or the compiled classes.
public static class PlayPermissions
{
    public static void Prepare(string library)
    {
        string original = System.IO.Path.Combine(library, "libs", "unityandroidpermissions.aar");
        if (!System.IO.File.Exists(original)) return;
        string copy = original + ".tmp";
        // Recreate the zip. In-place updates can leave stale sizes in local
        // headers, which Jetifier rejects when reading the stream.
        try
        {
            using (var source = System.IO.Compression.ZipFile.OpenRead(original))
            using (var stream = File.Create(copy))
            using (var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Create))
            {
                foreach (var entry in source.Entries)
                {
                    var target = zip.CreateEntry(entry.FullName);
                    using var input = entry.Open();
                    using var output = target.Open();
                    if (entry.FullName == "AndroidManifest.xml")
                    {
                        using var reader = new StreamReader(input);
                        using var writer = new StreamWriter(output);
                        writer.Write(reader.ReadToEnd().Replace("package=\"com.google.ar.core\"",
                            "package=\"br.com.dingous.arenaar.permissions\""));
                    }
                    else input.CopyTo(output);
                }
            }
            File.Replace(copy, original, null);
        }
        finally { if (System.IO.File.Exists(copy)) System.IO.File.Delete(copy); }
    }
}
