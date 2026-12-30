// Reads the .glb models that Blender makes (people, furniture, house) just as they are: same numbers,
// same axes. The game puts them in a mirrored root (see World in Game.cs), so left stays left.
// uv2 (channel 1) holds the ink of each corner. People also keep their resting shape in channels 2 and 3,
// so the specks of the print stay on a sleeve when the arm moves.
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

[ScriptedImporter(1, "glb")]
public class GlbImporter : ScriptedImporter
{
#pragma warning disable 649
    [Serializable] class Gltf { public Node[] nodes; public GMesh[] meshes; public Acc[] accessors; public View[] bufferViews; public Skin[] skins; }
    [Serializable] class Node { public string name; public int mesh = -1, skin = -1; public int[] children; public float[] translation, rotation, scale; }
    [Serializable] class GMesh { public string name; public Prim[] primitives; public Extras extras; }
    [Serializable] class Extras { public string[] targetNames; }
    [Serializable] class Prim { public Attr attributes; public int indices = -1; public Attr[] targets; }
    [Serializable] class Attr { public int POSITION = -1, NORMAL = -1, TEXCOORD_0 = -1, JOINTS_0 = -1, WEIGHTS_0 = -1, _INK = -1; }
    [Serializable] class Acc { public int bufferView, byteOffset, componentType, count; public string type; }
    [Serializable] class View { public int byteOffset, byteLength; }
    [Serializable] class Skin { public int[] joints; public int inverseBindMatrices; }
#pragma warning restore 649

    Gltf g; byte[] b; int bin;

    float[] Read(int a)
    {
        var acc = g.accessors[a];
        int n = acc.count * (acc.type == "SCALAR" ? 1 : acc.type == "VEC2" ? 2 : acc.type == "VEC3" ? 3 : acc.type == "VEC4" ? 4 : 16), at = bin + g.bufferViews[acc.bufferView].byteOffset + acc.byteOffset;
        var r = new float[n];
        for (int i = 0; i < n; i++) r[i] = acc.componentType switch { 5126 => BitConverter.ToSingle(b, at + i * 4), 5125 => BitConverter.ToUInt32(b, at + i * 4), 5123 => BitConverter.ToUInt16(b, at + i * 2), 5121 => b[at + i], _ => throw new Exception("number type " + acc.componentType) };
        return r;
    }
    Vector3[] Read3(int a) { var f = Read(a); return Enumerable.Range(0, f.Length / 3).Select(i => new Vector3(f[i * 3], f[i * 3 + 1], f[i * 3 + 2])).ToArray(); }

    public override void OnImportAsset(AssetImportContext ctx)
    {
        b = File.ReadAllBytes(ctx.assetPath);
        int len = BitConverter.ToInt32(b, 12);
        bin = 28 + len;
        g = JsonUtility.FromJson<Gltf>(Encoding.UTF8.GetString(b, 20, len));
        var root = new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));
        var all = g.nodes.Select(n => new GameObject(n.name).transform).ToArray();
        for (int i = 0; i < all.Length; i++)
        {
            var n = g.nodes[i];
            if (all[i].parent == null) all[i].SetParent(root.transform, false);
            foreach (int c in n.children ?? new int[0]) all[c].SetParent(all[i], false);
            if (n.translation?.Length == 3) all[i].localPosition = new Vector3(n.translation[0], n.translation[1], n.translation[2]);
            if (n.rotation?.Length == 4) all[i].localRotation = new Quaternion(n.rotation[0], n.rotation[1], n.rotation[2], n.rotation[3]);
            if (n.scale?.Length == 3) all[i].localScale = new Vector3(n.scale[0], n.scale[1], n.scale[2]);
        }
        for (int i = 0; i < all.Length; i++)
        {
            var n = g.nodes[i];
            if (n.mesh < 0) continue;
            var m = MakeMesh(g.meshes[n.mesh], n.skin >= 0);
            ctx.AddObjectToAsset("mesh " + n.name, m);
            if (n.skin >= 0)
            {
                var s = g.skins[n.skin]; var f = Read(s.inverseBindMatrices); var binds = new Matrix4x4[s.joints.Length];
                for (int k = 0; k < binds.Length; k++) for (int e = 0; e < 16; e++) binds[k][e] = f[k * 16 + e];
                m.bindposes = binds;
                var r = all[i].gameObject.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = m; r.bones = s.joints.Select(j => all[j]).ToArray(); r.rootBone = all[s.joints[0]];
                r.localBounds = new Bounds(Vector3.zero, Vector3.one * 6);
            }
            else { all[i].gameObject.AddComponent<MeshFilter>().sharedMesh = m; all[i].gameObject.AddComponent<MeshRenderer>(); }
        }
        ctx.AddObjectToAsset("root", root);
        ctx.SetMainObject(root);
    }

    Mesh MakeMesh(GMesh d, bool skinned)
    {
        if (d.primitives.Length != 1) throw new Exception(d.name + " has more than one part");
        var p = d.primitives[0]; var a = p.attributes;
        var pos = Read3(a.POSITION); var nor = Read3(a.NORMAL);
        var m = new Mesh { name = d.name, indexFormat = IndexFormat.UInt32, vertices = pos, normals = nor };
        if (a.TEXCOORD_0 >= 0) { var u = Read(a.TEXCOORD_0); m.uv = Enumerable.Range(0, pos.Length).Select(i => new Vector2(u[i * 2], u[i * 2 + 1])).ToArray(); }
        var ink = Read(a._INK);
        m.SetUVs(1, ink.Select(x => new Vector2(x, 0)).ToArray());
        m.triangles = Read(p.indices).Select(x => (int)x).ToArray();
        if (skinned)
        {
            m.SetUVs(2, pos); m.SetUVs(3, nor);
            var j = Read(a.JOINTS_0); var w = Read(a.WEIGHTS_0);
            float k = g.accessors[a.WEIGHTS_0].componentType == 5121 ? 1 / 255f : g.accessors[a.WEIGHTS_0].componentType == 5123 ? 1 / 65535f : 1;
            m.boneWeights = Enumerable.Range(0, pos.Length).Select(i => new BoneWeight { boneIndex0 = (int)j[i * 4], boneIndex1 = (int)j[i * 4 + 1], boneIndex2 = (int)j[i * 4 + 2], boneIndex3 = (int)j[i * 4 + 3], weight0 = w[i * 4] * k, weight1 = w[i * 4 + 1] * k, weight2 = w[i * 4 + 2] * k, weight3 = w[i * 4 + 3] * k }).ToArray();
            for (int t = 0; t < (p.targets?.Length ?? 0); t++) m.AddBlendShapeFrame(d.extras.targetNames[t], 100, Read3(p.targets[t].POSITION), null, null);
        }
        m.RecalculateBounds();
        return m;
    }
}
