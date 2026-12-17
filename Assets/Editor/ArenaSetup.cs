using System.Linq;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.ARCore;
using UnityEngine.XR.Management;

internal static class ArenaSetup
{
    [InitializeOnLoadMethod]
    static void Schedule()
    {
        if (!AssetDatabase.IsAssetImportWorkerProcess())
            EditorApplication.delayCall += Configure;
    }

    [MenuItem("Tools/Arena/Configurar ARCore")]
    public static void Configure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        // Runtime materials reference this shader by name. Keep it during stripping.
        var graphics = new SerializedObject(UnityEngine.Rendering.GraphicsSettings.GetGraphicsSettings());
        var shaders = graphics.FindProperty("m_AlwaysIncludedShaders");
        var unlit = Shader.Find("Unlit/Color");
        if (unlit && !Enumerable.Range(0, shaders.arraySize)
                .Any(i => shaders.GetArrayElementAtIndex(i).objectReferenceValue == unlit))
        {
            shaders.arraySize++;
            shaders.GetArrayElementAtIndex(shaders.arraySize - 1).objectReferenceValue = unlit;
            graphics.ApplyModifiedPropertiesWithoutUndo();
        }

        const BuildTargetGroup target = BuildTargetGroup.Android;
        const string path = "Assets/ArenaXR.asset";
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey,
                out XRGeneralSettingsPerBuildTarget xr) || !xr)
        {
            xr = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(path);
            if (!xr)
            {
                xr = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(xr, path);
            }
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, xr, true);
        }

        if (!xr.HasManagerSettingsForBuildTarget(target))
        {
            xr.CreateDefaultManagerSettingsForBuildTarget(target);
            EditorUtility.SetDirty(xr);
            EditorUtility.SetDirty(xr.SettingsForBuildTarget(target));
        }

        var manager = xr.ManagerSettingsForBuildTarget(target);
        if (!manager.activeLoaders.OfType<ARCoreLoader>().Any())
        {
            XRPackageMetadataStore.AssignLoader(manager, typeof(ARCoreLoader).FullName, target);
            if (!manager.activeLoaders.OfType<ARCoreLoader>().Any())
                throw new System.InvalidOperationException("ARCore ausente. Após a importação, use Tools > Arena > Configurar ARCore.");
        }
        AssetDatabase.SaveAssetIfDirty(xr);
        AssetDatabase.SaveAssetIfDirty(manager);
        Debug.Log("ARCore Android: " + manager.activeLoaders[0].name);
    }
}
