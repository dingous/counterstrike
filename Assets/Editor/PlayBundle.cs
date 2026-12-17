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
        string output = Path.GetFullPath("Build/FirstShootAR-1.aab");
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
    public void OnPostGenerateGradleAndroidProject(string path) => PlayPermissions.Prepare(path);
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
        System.IO.File.Copy(original, copy, true);
        try
        {
            using (var zip = System.IO.Compression.ZipFile.Open(copy, System.IO.Compression.ZipArchiveMode.Update))
            {
                foreach (string path in new[] { "AndroidManifest.xml", "aapt/AndroidManifest.xml" })
                {
                    var entry = zip.GetEntry(path);
                    if (entry == null) continue;
                    string xml;
                    using (var reader = new System.IO.StreamReader(entry.Open())) xml = reader.ReadToEnd();
                    const string oldName = "package=\"com.google.ar.core\"";
                    if (!xml.Contains(oldName)) continue;
                    entry.Delete();
                    using (var writer = new System.IO.StreamWriter(zip.CreateEntry(path).Open()))
                        writer.Write(xml.Replace(oldName, "package=\"br.com.dingous.arenaar.permissions\""));
                }
            }
            System.IO.File.Delete(original);
            System.IO.File.Move(copy, original);
        }
        finally { if (System.IO.File.Exists(copy)) System.IO.File.Delete(copy); }
    }
}
