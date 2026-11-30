using System;
using System.Collections.Generic;
using Godot;

namespace SmashCity.Render;

/// 길에 생기를 넣는 것들: 찻길 띠와 차선, 가로수와 가로등, 달리는 차.
/// 모두 그림일 뿐이고 판정과는 무관하다. 공은 그 위를 그대로 지나간다.
public partial class BoardView
{
    /// 차가 달릴 수 있는 길 하나.
    private sealed class CarRoad
    {
        public Vector2[] Points;
        /// 처음부터 각 꼭짓점까지의 거리
        public float[] Lengths;
        public float Total;
        /// 길 가운데에서 차로 가운데까지의 거리
        public float Lane;
    }

    private readonly List<CarRoad> _carRoads = new();

    /// 큰 도로를 따라 찻길 띠와 차선을 그리고, 길가에 가로수와 가로등을 세우고, 작은 차를 달리게 한다.
    private void BuildRoads()
    {
        SurfaceTool st = Begin();
        SurfaceTool trees = Begin();
        _carRoads.Clear();
        for (int ri = 0; ri < _stage.Roads.Length; ri++)
        {
            StageRoad road = _stage.Roads[ri];
            string cls = road.RoadClass;
            if (cls != "trunk" && cls != "primary" && cls != "secondary") continue;
            Vector2[] pts = road.Points;
            if (pts.Length < 2) continue;
            float half = cls != "secondary" ? 15.0f : 12.0f;
            float total = 0.0f;
            var lengths = new float[pts.Length];
            for (int i = 0; i < pts.Length - 1; i++)
            {
                total += pts[i].DistanceTo(pts[i + 1]);
                lengths[i + 1] = total;
            }
            if (total < 30.0f) continue;
            // 찻길 띠
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[i + 1];
                Vector2 dir = (b - a).Normalized();
                Vector2 side = new Vector2(-dir.Y, dir.X) * half;
                st.SetColor(Asphalt);
                foreach (Vector2 v in new[] { a - side, b - side, b + side, a - side, b + side, a + side }) st.AddVertex(At(v, RoadLift));
                // 꺾이는 자리의 틈을 메운다
                for (int k = 0; k < 8; k++)
                {
                    float a0 = Mathf.Tau * k / 8.0f;
                    float a1 = Mathf.Tau * (k + 1) / 8.0f;
                    st.AddVertex(At(b, RoadLift));
                    st.AddVertex(At(b + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * half, RoadLift));
                    st.AddVertex(At(b + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * half, RoadLift));
                }
            }
            // 가운데 점선
            float d = 12.0f;
            while (d + 16.0f < total)
            {
                Vector2 p0 = Along(pts, lengths, d);
                Vector2 p1 = Along(pts, lengths, d + 16.0f);
                Vector2 dir = (p1 - p0).Normalized();
                Vector2 side = new Vector2(-dir.Y, dir.X) * 1.3f;
                st.SetColor(Lane);
                foreach (Vector2 v in new[] { p0 - side, p1 - side, p1 + side, p0 - side, p1 + side, p0 + side }) st.AddVertex(At(v, RoadLift + 0.12f));
                d += 36.0f;
            }
            // 가로수: 찻길 양옆에 드문드문
            d = 40.0f + Hash(ri, 1, 5) % 40;
            while (d < total - 20.0f)
            {
                int h = Hash(ri, (int)d, 29);
                Vector2 at = Roadside(pts, lengths, d, half + 9.0f, h);
                if (FreeGround(at))
                    AddTree(trees, new TreeSpec { At = at, Round = true, Size = 0.62f + (h >> 3) % 4 * 0.05f, Base = 0.0f, Color = Leaf[(h >> 6) % 3] });
                d += 84.0f;
            }
            // 가로등: 가로수 사이사이에
            d = 82.0f + Hash(ri, 3, 9) % 40;
            while (d < total - 20.0f)
            {
                int h = Hash(ri, (int)d, 53);
                Vector2 at = Roadside(pts, lengths, d, half + 6.0f, h);
                if (FreeGround(at)) AddProp(trees, ModelLibrary.Lights, at, 0.0f, 30.0f, h);
                d += 168.0f;
            }
            if (total > 160.0f) _carRoads.Add(new CarRoad { Points = pts, Lengths = lengths, Total = total, Lane = half * 0.5f });
        }
        AddMesh(st, false);
        AddMesh(trees, true);
        SpawnCars();
    }

    /// 길 위에서 d 만큼 간 자리의 옆, 길 가운데에서 offset 만큼 떨어진 곳. 어느 쪽 옆인지는 h 가 정한다.
    private static Vector2 Roadside(Vector2[] pts, float[] lengths, float d, float offset, int h)
    {
        Vector2 p0 = Along(pts, lengths, d);
        Vector2 dir = (Along(pts, lengths, d + 4.0f) - p0).Normalized();
        return p0 + new Vector2(-dir.Y, dir.X) * offset * (h % 2 == 0 ? 1.0f : -1.0f);
    }

    /// 판 안쪽이고, 셀도 물도 아닌 빈 땅인지.
    private bool FreeGround(Vector2 at) =>
        at.X > 12.0f && at.X < _w - 12.0f && at.Y > 12.0f && at.Y < _h - 12.0f && CellAt(at) < 0 && !OnWater(at);

    private bool OnWater(Vector2 p)
    {
        foreach (Vector2[] lake in _stage.Lakes)
            if (Geometry2D.IsPointInPolygon(p, lake)) return true;
        return false;
    }

    /// 꺾인 선 위에서 처음부터 d 만큼 간 자리.
    private static Vector2 Along(Vector2[] pts, float[] lengths, float d)
    {
        int i = 0;
        while (i < lengths.Length - 2 && lengths[i + 1] < d) i++;
        float seg = lengths[i + 1] - lengths[i];
        return pts[i].Lerp(pts[i + 1], Math.Clamp((d - lengths[i]) / Math.Max(seg, 0.001f), 0.0f, 1.0f));
    }
}
