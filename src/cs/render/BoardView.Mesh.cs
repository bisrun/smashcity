using System;
using Godot;

namespace SmashCity.Render;

/// 삼각형을 쌓는 기본 도구와 다각형 계산.
public partial class BoardView
{
    /// 둥근 단면을 쌓아 올린 모양. profile 의 각 점은 (반지름, 높이)다. 구간마다 colors 를 차례로 쓴다.
    private void AddLathe(SurfaceTool st, Vector2 center, Vector2[] profile, int sides, Color[] colors)
    {
        for (int i = 0; i < profile.Length - 1; i++)
        {
            Vector2 p0 = profile[i];
            Vector2 p1 = profile[i + 1];
            st.SetColor(colors[i % colors.Length]);
            for (int k = 0; k < sides; k++)
            {
                float a0 = Mathf.Tau * k / sides;
                float a1 = Mathf.Tau * (k + 1) / sides;
                var d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                var d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                st.AddVertex(At(center + d0 * p0.X, p0.Y));
                st.AddVertex(At(center + d1 * p0.X, p0.Y));
                st.AddVertex(At(center + d1 * p1.X, p1.Y));
                if (p1.X <= 0.0f) continue;
                st.AddVertex(At(center + d0 * p0.X, p0.Y));
                st.AddVertex(At(center + d1 * p1.X, p1.Y));
                st.AddVertex(At(center + d0 * p1.X, p1.Y));
            }
        }
    }

    private void AddBox(SurfaceTool st, Vector2 at, Vector2 axis, Vector2 side, float halfW, float halfD, float y0, float y1, Color top, Color wall, float apex) =>
        AddPrism(st, Rect(at, axis, side, halfW, halfD), y0, y1, top, wall, apex);

    private MeshInstance3D MeshChild(Node3D parent, SurfaceTool st, bool shadows)
    {
        st.GenerateNormals();
        var mi = new MeshInstance3D
        {
            Mesh = st.Commit(),
            MaterialOverride = _material,
            CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        };
        parent.AddChild(mi);
        return mi;
    }

    private static Vector2 LongestEdge(Vector2[] pts)
    {
        Vector2 best = Vector2.Right;
        float bestLen = 0.0f;
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 e = pts[(i + 1) % pts.Length] - pts[i];
            if (e.Length() > bestLen)
            {
                bestLen = e.Length();
                best = e.Normalized();
            }
        }
        return best;
    }

    private static SphereMesh Sphere(float radius) => new() { Radius = radius, Height = radius * 2.0f, RadialSegments = 16, Rings = 8 };

    private static MeshInstance3D Prim(Node3D parent, Mesh mesh, Color color, Vector3 at, bool unshaded = false)
    {
        var mat = new StandardMaterial3D { AlbedoColor = color, Roughness = 1.0f };
        if (unshaded) mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        var mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat };
        parent.AddChild(mi);
        mi.Position = at;
        return mi;
    }

    private static SurfaceTool Begin()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(uint.MaxValue); // 면마다 따로 음영을 준다
        return st;
    }

    private MeshInstance3D AddMesh(SurfaceTool st, bool shadows) => MeshChild(this, st, shadows);

    /// 다각형을 y0에서 y1까지 올린 기둥을 더한다. apex가 0보다 크면 윗면 대신 뾰족지붕을 얹는다.
    private void AddPrism(SurfaceTool st, Vector2[] pts, float y0, float y1, Color top, Color side, float apex)
    {
        int n = pts.Length;
        if (n < 3) return;
        st.SetColor(top);
        if (apex > 0.0f)
        {
            Vector3 tip = At(Center(pts), y1 + apex);
            for (int i = 0; i < n; i++)
            {
                st.AddVertex(At(pts[i], y1));
                st.AddVertex(At(pts[(i + 1) % n], y1));
                st.AddVertex(tip);
            }
        }
        else
        {
            foreach (int idx in Geometry2D.TriangulatePolygon(pts)) st.AddVertex(At(pts[idx], y1));
        }
        st.SetColor(side);
        for (int i = 0; i < n; i++)
        {
            Vector2 a = pts[i];
            Vector2 b = pts[(i + 1) % n];
            st.AddVertex(At(a, y0));
            st.AddVertex(At(b, y0));
            st.AddVertex(At(b, y1));
            st.AddVertex(At(a, y0));
            st.AddVertex(At(b, y1));
            st.AddVertex(At(a, y1));
        }
    }

    /// 지도 좌표와 높이를 장면 좌표로 옮긴다.
    private Vector3 At(Vector2 p, float y) => new(p.X - _w / 2.0f, y, _h / 2.0f - p.Y);

    private void AddPlane(Vector2 size, Vector3 at, Color color) =>
        Prim(this, new PlaneMesh { Size = size }, color, at).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

    /// 그 자리의 셀 번호. 어느 셀 안도 아니면 -1.
    private int CellAt(Vector2 p)
    {
        for (int ci = 0; ci < _boxes.Length; ci++)
            if (_boxes[ci].HasPoint(p) && Geometry2D.IsPointInPolygon(p, _stage.Cells[ci].Points)) return ci;
        return -1;
    }

    /// 세 정수에서 늘 같은 수를 만든다. 꾸밈을 자리마다 다르게, 그러나 켤 때마다 같게 놓는 데 쓴다.
    private static int Hash(int a, int b, int c) =>
        (int)(Math.Abs((a * 73856093L) ^ (b * 19349663L) ^ (c * 83492791L)) & 0xFFFFFF);

    private static Rect2 Bounds(Vector2[] pts)
    {
        var r = new Rect2(pts[0], Vector2.Zero);
        foreach (Vector2 p in pts) r = r.Expand(p);
        return r;
    }

    private static Vector2 Center(Vector2[] pts)
    {
        Vector2 c = Vector2.Zero;
        foreach (Vector2 p in pts) c += p;
        return c / pts.Length;
    }

    private static float Area(Vector2[] pts)
    {
        float a = 0.0f;
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 p = pts[i];
            Vector2 q = pts[(i + 1) % pts.Length];
            a += p.X * q.Y - q.X * p.Y;
        }
        return Math.Abs(a) / 2.0f;
    }
}
