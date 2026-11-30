using System;
using System.Collections.Generic;
using Godot;

namespace SmashCity.Render;

/// 밖에서 가져온 3D 모델 하나. 삼각형 목록과 꼭짓점마다의 색이다.
/// 바닥 가운데가 원점이고 높이가 1이 되게 맞춰져 있다. Half 는 그렇게 맞춘 뒤의 바닥 반폭(x)과 반깊이(z)다.
public sealed class Model
{
    public Vector3[] Points;
    public Color[] Colors;
    public Vector2 Half;
}

/// 밖에서 가져온 3D 모델을 판의 메시에 구워 넣을 수 있는 꼴로 읽어 둔다.
///
/// 모델은 Kenney 의 Nature Kit 과 City Kit (Commercial) 에서 가져왔다. 둘 다 CC0 다(assets/models/kenney/*/License.txt).
///
/// 모델을 노드로 하나하나 세우지 않는다. 삼각형과 색을 꺼내 두었다가 블록의 메시에 함께 넣는다.
/// 그래야 블록이 주저앉거나 부서질 때 함께 움직이고, 그리는 횟수도 늘지 않는다.
/// 색은 재질의 색이나 색상표 그림에서 꼭짓점 색으로 옮긴다.
public static class ModelLibrary
{
    private const string Dir = "res://assets/models/kenney/";

    // 잎이 둥근 나무, 뾰족한 나무, 덤불, 꽃, 바위, 파라솔
    public static readonly string[] RoundTrees = { "nature/tree_default", "nature/tree_oak", "nature/tree_fat", "nature/tree_detailed" };
    public static readonly string[] PointedTrees = { "nature/tree_cone", "nature/tree_pineRoundA", "nature/tree_pineRoundC" };
    public static readonly string[] Bushes = { "nature/plant_bushLarge", "nature/plant_bush" };
    public static readonly string[] Flowers = { "nature/flower_redA", "nature/flower_yellowA", "nature/flower_purpleA" };
    public static readonly string[] Rocks = { "nature/rock_largeA" };
    public static readonly string[] Parasols = { "city/detail-parasol-a", "city/detail-parasol-b" };
    // 낮은 건물과 높은 건물. 네모에 가까운 구획 위에 통째로 올린다.
    public static readonly string[] Buildings =
    {
        "city/building-a", "city/building-b", "city/building-c", "city/building-d", "city/building-e", "city/building-f", "city/building-g",
        "city/building-h", "city/building-i", "city/building-j", "city/building-k", "city/building-l", "city/building-m", "city/building-n",
    };
    public static readonly string[] Towers =
    {
        "city/building-skyscraper-a", "city/building-skyscraper-b", "city/building-skyscraper-c", "city/building-skyscraper-d", "city/building-skyscraper-e",
    };
    // 길을 달리는 차, 가로등, 호수의 카누와 수련, 공원의 조각상
    public static readonly string[] Cars =
    {
        "cars/sedan", "cars/taxi", "cars/suv", "cars/van", "cars/police", "cars/hatchback-sports", "cars/truck", "cars/delivery", "cars/ambulance", "cars/firetruck",
    };
    public static readonly string[] Lights = { "roads/light-square", "roads/light-curved" };
    public static readonly string[] Canoes = { "nature/canoe" };
    public static readonly string[] Lilies = { "nature/lily_large", "nature/lily_small" };
    public static readonly string[] Statues = { "nature/statue_column", "nature/statue_obelisk", "nature/statue_head", "nature/statue_ring" };

    /// 이름 → 모델. 못 읽은 모델은 null.
    private static readonly Dictionary<string, Model> Cache = new();

    public static Model Get(string name)
    {
        if (!Cache.TryGetValue(name, out Model m))
        {
            m = Load(Dir + name + ".glb");
            Cache[name] = m;
        }
        return m;
    }

    /// 목록에서 바닥의 가로세로 비가 want 에 가장 가까운 것들 가운데 하나를 seed 에 따라 고른다.
    /// 구획에 건물을 맞춰 늘릴 때 덜 찌그러지게 하려는 것이다.
    public static Model PickByShape(string[] names, float want, int seed)
    {
        var scored = new List<(float score, string name)>();
        foreach (string n in names)
        {
            Model m = Get(n);
            if (m == null) continue;
            float ratio = Math.Max(m.Half.X, m.Half.Y) / Math.Max(0.0001f, Math.Min(m.Half.X, m.Half.Y));
            scored.Add((Math.Abs(MathF.Log(ratio / want)), n));
        }
        if (scored.Count == 0) return null;
        scored.Sort((a, b) => a.score != b.score ? a.score.CompareTo(b.score) : string.CompareOrdinal(a.name, b.name));
        int pool = Math.Min(4, scored.Count);
        return Get(scored[seed % pool].name);
    }

    /// 목록에서 seed 에 따라 하나를 고른다. 읽을 수 있는 것이 없으면 null.
    public static Model Pick(string[] names, int seed)
    {
        for (int i = 0; i < names.Length; i++)
        {
            Model m = Get(names[(seed + i) % names.Length]);
            if (m != null) return m;
        }
        return null;
    }

    private static Model Load(string path)
    {
        if (!ResourceLoader.Exists(path)) return null;
        var scene = GD.Load<PackedScene>(path);
        if (scene == null) return null;
        Node root = scene.Instantiate();
        var points = new List<Vector3>();
        var colors = new List<Color>();
        Collect(root, Transform3D.Identity, points, colors);
        root.Free();
        if (points.Count == 0) return null;
        // 바닥 가운데를 원점으로, 높이를 1로 맞춘다
        Vector3 lo = points[0];
        Vector3 hi = points[0];
        foreach (Vector3 p in points)
        {
            lo = lo.Min(p);
            hi = hi.Max(p);
        }
        float height = Math.Max(hi.Y - lo.Y, 0.0001f);
        var shift = new Vector3((lo.X + hi.X) / 2.0f, lo.Y, (lo.Z + hi.Z) / 2.0f);
        var fitted = new Vector3[points.Count];
        for (int i = 0; i < fitted.Length; i++) fitted[i] = (points[i] - shift) / height;
        return new Model { Points = fitted, Colors = colors.ToArray(), Half = new Vector2((hi.X - lo.X) / 2.0f, (hi.Z - lo.Z) / 2.0f) / height };
    }

    private static void Collect(Node node, Transform3D parent, List<Vector3> points, List<Color> colors)
    {
        Transform3D xf = node is Node3D n3 ? parent * n3.Transform : parent;
        if (node is MeshInstance3D { Mesh: not null } mi)
        {
            Mesh mesh = mi.Mesh;
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
            {
                Godot.Collections.Array arrays = mesh.SurfaceGetArrays(s);
                Vector3[] verts = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                if (verts.Length == 0) continue;
                Variant indexVar = arrays[(int)Mesh.ArrayType.Index];
                int[] index = indexVar.VariantType == Variant.Type.Nil ? Array.Empty<int>() : indexVar.AsInt32Array();
                Variant uvVar = arrays[(int)Mesh.ArrayType.TexUV];
                Vector2[] uvs = uvVar.VariantType == Variant.Type.Nil ? Array.Empty<Vector2>() : uvVar.AsVector2Array();
                Color tint = Colors.White;
                Image image = null;
                if (mesh.SurfaceGetMaterial(s) is BaseMaterial3D mat)
                {
                    tint = mat.AlbedoColor;
                    if (mat.AlbedoTexture != null)
                    {
                        image = mat.AlbedoTexture.GetImage();
                        if (image != null && image.IsCompressed()) image.Decompress();
                    }
                }
                int count = index.Length > 0 ? index.Length : verts.Length;
                for (int k = 0; k < count; k++)
                {
                    int vi = index.Length > 0 ? index[k] : k;
                    points.Add(xf * verts[vi]);
                    Color c = tint;
                    if (image != null && vi < uvs.Length && !image.IsEmpty())
                    {
                        Vector2 uv = uvs[vi];
                        int px = Math.Clamp((int)(Mathf.PosMod(uv.X, 1.0f) * image.GetWidth()), 0, image.GetWidth() - 1);
                        int py = Math.Clamp((int)(Mathf.PosMod(uv.Y, 1.0f) * image.GetHeight()), 0, image.GetHeight() - 1);
                        c = image.GetPixel(px, py) * tint;
                    }
                    colors.Add(c);
                }
            }
        }
        foreach (Node child in node.GetChildren()) Collect(child, xf, points, colors);
    }
}
