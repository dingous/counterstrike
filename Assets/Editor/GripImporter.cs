using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

// Bake the GLB skin offline, then let Unity serialize ordinary shared meshes.
[ScriptedImporter(1, "grip")]
public sealed class GripImporter : ScriptedImporter
{
    public override void OnImportAsset(AssetImportContext context)
    {
        using var input = new BinaryReader(File.OpenRead(context.assetPath));
        int count = input.ReadInt32();
        int size = input.ReadInt32();
        if (count < 1 || count > 65535 || size < 3 || size % 3 != 0 ||
            input.BaseStream.Length != 8 + 32L * count + 2L * size)
            throw new InvalidDataException(context.assetPath);
        var vertices = new Vector3[count];
        var normals = new Vector3[count];
        var uv = new Vector2[count];
        var triangles = new int[size];
        for (int i = 0; i < count; i++)
        {
            vertices[i] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
            normals[i] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
            uv[i] = new Vector2(input.ReadSingle(), input.ReadSingle());
        }
        for (int i = 0; i < size; i++) triangles[i] = input.ReadUInt16();
        var mesh = new Mesh {
            name = Path.GetFileNameWithoutExtension(context.assetPath),
            vertices = vertices, normals = normals, uv = uv, triangles = triangles
        };
        mesh.RecalculateBounds();
        context.AddObjectToAsset("mesh", mesh);
        context.SetMainObject(mesh);
    }
}
