using System;
using Godot;

namespace SmashCity.Render;

/// 판 둘레의 풍경. 판의 좌우와 위쪽 바깥에 있는 실제 건물, 길, 물, 공원을 그린다(tools/stage_baker/rim.py).
/// 화면이 판보다 넓게 보일 때 옆이 비어 보이지 않게 한다. 그림일 뿐이고 판정과는 무관하다.
public partial class BoardView
{
    /// 둘레의 풍경을 그렸는지. 그렸으면 그 자리에 지어낸 나무와 언덕을 놓지 않는다.
    public bool HasRim => _stage != null && _stage.Rim != null;

    /// 둘레의 것은 벽돌이 아니다. 벽돌과 헷갈리지 않게 낮고 옅게 그리고, 판의 옆 끝에는 울타리를 세운다.
    private void BuildRim()
    {
        StageRim rim = _stage.Rim;
        if (rim == null) return;
        SurfaceTool flat = Begin();
        Color park = Bank.Darkened(0.07f);
        foreach (Vector2[] p in rim.Parks) AddPrism(flat, p, 0.3f, 0.42f, park, park, 0.0f);
        foreach (Vector2[] p in rim.Water) AddPrism(flat, p, 0.3f, 0.5f, Water, Water, 0.0f);
        Color lane = _road.Lerp(Bank, 0.12f);
        foreach (StageRoad road in rim.Roads)
        {
            float half = road.RealWidth / 2.0f;
            Vector2[] pts = road.Points;
            flat.SetColor(lane);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 dir = (pts[i + 1] - pts[i]).Normalized();
                Vector2 side = new Vector2(-dir.Y, dir.X) * half;
                foreach (Vector2 v in new[] { pts[i] - side, pts[i + 1] - side, pts[i + 1] + side, pts[i] - side, pts[i + 1] + side, pts[i] + side }) flat.AddVertex(At(v, 0.6f));
            }
        }
        AddMesh(flat, false);

        SurfaceTool st = Begin();
        for (int i = 0; i < rim.Buildings.Length; i++)
        {
            StageBuilding b = rim.Buildings[i];
            Color roof = Roofs[Hash(i, 7, 5) % Roofs.Length].Lerp(_road, RimFade);
            float top = 0.3f + DisplayHeight(b.Levels, false) * RimHeight;
            AddPrism(st, b.Points, 0.3f, top, roof, roof.Darkened(0.1f), 0.0f);
        }
        // 판의 옆 끝: 공이 튀는 자리를 알리는 낮은 울타리
        foreach (float x in new[] { -RimFence, _w })
            AddPrism(st, new[] { new Vector2(x, 0.0f), new Vector2(x + RimFence, 0.0f), new Vector2(x + RimFence, _h), new Vector2(x, _h) }, 0.3f, 7.0f, Colors.White, new Color("E8EEF5"), 0.0f);
        AddMesh(st, true);

        SurfaceTool green = Begin();
        foreach (Vector2[] p in rim.Parks)
        {
            Rect2 box = Bounds(p);
            int count = Math.Clamp((int)(box.Area / 2600.0f), 1, 14);
            for (int k = 0; k < count; k++)
            {
                int h = Hash((int)box.Position.X + k * 31, (int)box.Position.Y, k);
                var at = new Vector2(box.Position.X + h % 1000 / 1000.0f * box.Size.X, box.Position.Y + (h >> 10) % 1000 / 1000.0f * box.Size.Y);
                if (!Geometry2D.IsPointInPolygon(at, p)) continue;
                AddTree(green, new TreeSpec { At = at, Round = true, Size = 0.9f + (h >> 5) % 5 * 0.1f, Color = Leaf[(h >> 8) % 3] });
            }
        }
        AddMesh(green, true);
    }

    private const float RimFade = 0.38f;
    private const float RimHeight = 0.6f;
    private const float RimFence = 5.0f;
}
