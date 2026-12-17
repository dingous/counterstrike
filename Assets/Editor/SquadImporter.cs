using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

// Each uniform has a different sole thickness and its own floor correction.
[ScriptedImporter(3, "squad")]
public sealed class SquadImporter : ScriptedImporter
{
    static Vector3 V(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    public override void OnImportAsset(AssetImportContext context)
    {
        using var r = new BinaryReader(File.OpenRead(context.assetPath));
        int count = r.ReadInt32();
        r.ReadInt32(); // Right hand index reserved for other weapon poses.
        var bind = new Matrix4x4[count];
        for (int i=0; i<count; i++) bind[i] = Matrix4x4.Translate(-V(r));
        foreach (string name in new[]{"Guard","Scout"})
        {
            int n = r.ReadInt32(), size = r.ReadInt32();
            var pos = new Vector3[n];
            var normals = new Vector3[n];
            var colors = new Color32[n];
            var weights = new BoneWeight[n];
            for (int i=0; i<n; i++)
            {
                pos[i] = V(r);
                normals[i] = V(r);
                Vector3 c = V(r);
                colors[i] = new Color(c.x,c.y,c.z).gamma;
                weights[i] = new BoneWeight {
                    boneIndex0=(int)r.ReadSingle(), boneIndex1=(int)r.ReadSingle(),
                    boneIndex2=(int)r.ReadSingle(), boneIndex3=(int)r.ReadSingle(),
                    weight0=r.ReadSingle(), weight1=r.ReadSingle(), weight2=r.ReadSingle(), weight3=r.ReadSingle()
                };
            }
            var indices = new int[size];
            for (int i=0; i<size; i++) indices[i] = r.ReadUInt16();
            var mesh = new Mesh {name=name, vertices=pos, normals=normals, colors32=colors,
                bindposes=bind, boneWeights=weights, triangles=indices};
            context.AddObjectToAsset(name,mesh);
            if (name=="Guard") context.SetMainObject(mesh);
        }

        foreach (string name in new[]{"Aim","Left","Right","ScoutAim","ScoutLeft","ScoutRight","Forward","ScoutForward"})
        {
            int frames = r.ReadInt32();
            var clip = new AnimationClip {name=name, legacy=true, wrapMode=WrapMode.Loop, frameRate=24};
            for (int bone=0; bone<count; bone++)
            {
                var channels = new AnimationCurve[7];
                for (int j=0; j<7; j++) channels[j]=new AnimationCurve();
                for (int f=0; f<frames; f++)
                {
                    var p = V(r);
                    var q = Quaternion.LookRotation(V(r),V(r));
                    float t = f/(frames-1f);
                    for (int j=0; j<3; j++) channels[j].AddKey(t,p[j]);
                    for (int j=0; j<4; j++) channels[j+3].AddKey(t,q[j]);
                }
                string path = "Bone"+bone;
                for (int j=0; j<7; j++)
                    clip.SetCurve(path,typeof(Transform), (j<3 ? "localPosition." : "localRotation.") + "xyzxyzw"[j],channels[j]);
            }
            clip.EnsureQuaternionContinuity();
            context.AddObjectToAsset(name,clip);
        }
        if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException(context.assetPath);

    }
}
