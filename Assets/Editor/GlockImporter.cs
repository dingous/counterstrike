using UnityEditor;

// Scope all overrides to the one Meshy import, including reimports.
internal sealed class GlockImporter : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (assetPath != "Assets/Resources/Pistol.fbx") return;
        var fbx = (ModelImporter)assetImporter;
        fbx.materialImportMode = ModelImporterMaterialImportMode.None;
        fbx.importAnimation = false;
        fbx.importCameras = false;
        fbx.importLights = false;
        fbx.addCollider = false;
        fbx.isReadable = true; // Locate the grip after FBX handedness conversion.
        fbx.importTangents = ModelImporterTangents.CalculateMikk;
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/Glock/Pistol")) return;
        var map = (TextureImporter)assetImporter;
        if (assetPath.EndsWith("_normal.png"))
            map.textureType = TextureImporterType.NormalMap;
        map.sRGBTexture = assetPath.EndsWith("/Pistol.png");
        map.maxTextureSize = 1024;
        map.mipmapEnabled = true;
    }
}
