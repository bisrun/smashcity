using System;
using System.Collections.Generic;
using Godot;

namespace SmashCity.Render;

/// 셀의 종류와 윤곽을 정하는 일, 몸통을 쌓는 일.
public partial class BoardView
{
    /// 셀 안에 놓인 실제 건물 하나.
    private sealed class Lot
    {
        public Vector2[] Points;
        public Vector2 Center;
        public float Area;
        public int Levels;
        public bool Landmark;
        public int Seed;
    }

    /// 네모에 가까운 구획에 건물 모델을 올릴 자리.
    private sealed class Fit
    {
        public Vector2 Center;
        public Vector2 Along;
        public Vector2 Across;
        public float HalfLong;
        public float HalfShort;
        /// 구획이 감싸는 네모를 채우는 비율
        public float Fill;
    }

    /// 부서진 자리에 터를 남긴다. 건물이 있던 윤곽이 바닥에 옅게 남아, 판이 휑해 보이지 않고 어디가 뚫렸는지도 읽힌다.
    /// 공은 그 위를 그대로 지나간다.
    private void LeaveTrace(int cell)
    {
        SurfaceTool st = Begin();
        Color tint = CellColor(cell);
        AddPrism(st, _outline[cell], 0.0f, 0.7f, TraceEdge, TraceEdge, 0.0f);
        AddPrism(st, _lawn[cell], 0.7f, 1.0f, TraceEdge.Lerp(tint, 0.22f), TraceEdge, 0.0f);
        MeshInstance3D trace = AddMesh(st, false);
        trace.Scale = new Vector3(1.0f, 0.01f, 1.0f);
        Tween tween = trace.CreateTween();
        tween.TweenInterval(0.18);
        tween.TweenProperty(trace, "scale:y", 1.0, 0.2);
    }

    /// 건물이 화면에 그려지는 높이.
    public static float DisplayHeight(int levels, bool landmark)
    {
        float h = landmark ? LandmarkHeight : levels * FloorHeight;
        if (h > SoftLimit) h = SoftLimit + (h - SoftLimit) * SoftRatio;
        return Math.Max(9.0f, h);
    }

    /// 남은 HP를 1~4단계로 옮긴다. 보통 셀은 HP가 곧 단계이고, HP가 큰 목표 건물은 4단계로 나눈다.
    private static int Tier(int hp, int maxHp)
    {
        if (maxHp > 4) return Math.Clamp((int)Math.Ceiling(hp * 4.0 / maxHp), 1, 4);
        return Math.Clamp(hp, 1, 4);
    }

    /// 블록 몸통의 높이. 건물은 남은 단계만큼 층이 쌓이고, 공원은 낮은 화단이다.
    private float BodyHeight(int ci, int tier)
    {
        switch (_kind[ci])
        {
            case KindPark: return ParkHeight;
            case KindHeritage: return HeritageHeight;
            // 모델 건물은 받침 위에 서 있다가, 맞을 때마다 땅속으로 한 단씩 내려앉는다
            case KindModel: return Plinth - (_maxTier[ci] - tier) * _sink[ci];
        }
        // 숫자가 클수록 훌쩍 높다. 같은 숫자라도 건물마다 조금씩 다르다.
        return TierHeights[Math.Clamp(tier, 1, 4) - 1] * (0.86f + 0.28f * (Hash(ci, 5, 9) % 100) / 100.0f);
    }

    /// 블록 몸통. 블록의 윤곽이 그대로 건물의 벽이 된다. 층마다 창문 띠를 두른다.
    private ArrayMesh BodyMesh(int ci, int tier)
    {
        SurfaceTool st = Begin();
        AddSkirt(st, _outline[ci]);
        switch (_kind[ci])
        {
            case KindPark:
                // 숲: 짙은 수풀 띠가 올록볼록하게 둘러 숲의 경계를 보여 준다. 맞을수록 풀빛이 가을빛으로 바뀐다.
                Color grass = _grass[ci % _grass.Length].Lerp(Autumn, 1.0f - _health[ci]);
                AddPrism(st, _outline[ci], 0.0f, ParkHeight, grass.Darkened(0.3f), grass.Darkened(0.42f), 0.0f);
                AddPrism(st, _lawn[ci], ParkHeight, ParkHeight + 2.0f, grass, grass.Darkened(0.3f), 0.0f);
                break;
            case KindHeritage:
                // 깨지지 않는 셀: 돌 기단 위에 색 기둥을 두른 몸통
                AddPrism(st, _outline[ci], 0.0f, 7.0f, Stone.Lightened(0.12f), Stone.Darkened(0.08f), 0.0f);
                AddBands(st, Inset(_outline[ci], 6.0f), 7.0f, HeritageHeight, 1, _heritageWall, _heritageTrim, _heritageRoof, 1.0f, true);
                break;
            case KindModel:
                // 받침은 그대로 남고 건물만 내려앉는다
                AddPrism(st, _outline[ci], 0.0f, Plinth, Deck, Stone, 0.0f);
                break;
            default:
                Color wall = _wallTint[ci];
                AddFacade(st, _outline[ci], 0.0f, BodyHeight(ci, tier), tier * 3, wall, _roofTint[ci], wall.Darkened(0.06f), Hash(ci, 11, 3));
                break;
        }
        st.GenerateNormals();
        return st.Commit();
    }

    /// 구획이 네모에 가까우면 건물 모델을 올릴 자리를 돌려준다. 아니면 null.
    private Fit ModelFit(Vector2[] outline)
    {
        if (ModelLibrary.Pick(ModelLibrary.Buildings, 0) == null) return null;
        Fit rect = BoundingRect(outline);
        if (rect == null || rect.Fill < FitFill || Area(outline) < FitArea) return null;
        if (rect.HalfLong / Math.Max(1.0f, rect.HalfShort) > FitAspect) return null;
        // 건물이 구획 밖으로 나가지 않을 때까지 줄여 본다
        foreach (float shrink in new[] { 0.9f, 0.82f, 0.74f })
        {
            Vector2[] corners = Rect(rect.Center, rect.Along, rect.Across, rect.HalfLong * shrink, rect.HalfShort * shrink);
            if (!RectFits(corners, outline)) continue;
            rect.HalfLong *= shrink;
            rect.HalfShort *= shrink;
            return rect;
        }
        return null;
    }

    /// 블록의 종류를 정한다. 건물이 없던 낮은 구획은 공원, 나머지는 블록 전체가 건물 한 채다.
    private static string Classify(StageCell cell, float area)
    {
        if (cell.Landmark) return KindLandmark;
        if (cell.Solid) return KindHeritage;
        // 판정이 숲으로 치는 셀과 같은 기준이어야 한다
        if (cell.IsPark) return KindPark;
        if (cell.Hp >= 3) return KindFlat;
        if (cell.Hp == 2 && area >= 2600.0f) return KindTiered;
        return KindHouse;
    }

    /// 지역 테마가 지붕 모양의 비율을 정했으면 그 비율대로 고른다.
    private string Styled(string kind, int ci)
    {
        if (_style.Count == 0 || kind == KindPark || kind == KindLandmark || kind == KindHeritage) return kind;
        float roll = Hash(ci, 3, 61) % 1000 / 1000.0f;
        foreach (string k in new[] { KindHouse, KindTiered, KindFlat })
        {
            roll -= _style.ContainsKey(k) ? (float)_style[k].AsDouble() : 0.0f;
            if (roll < 0.0f) return k;
        }
        return kind;
    }

    /// 구획의 윤곽을 수풀처럼 바꾼다. 모서리를 둥글리고 가장자리를 올록볼록하게 판다.
    /// 안쪽으로만 파므로 판정에 쓰는 구획 밖으로 나가지 않는다. 모양을 못 만들면 원래 윤곽을 돌려준다.
    private static Vector2[] Blob(Vector2[] pts, int seed)
    {
        Vector2[] ring = CounterClockwise(pts);
        // 모서리 둥글리기: 안으로 줄였다가 둥글게 다시 키운다
        float round = Math.Min(16.0f, MathF.Sqrt(Area(ring)) * 0.16f);
        Godot.Collections.Array<Vector2[]> shrunk = Geometry2D.OffsetPolygon(ring, -round, Geometry2D.PolyJoinType.Round);
        if (shrunk.Count == 0) return pts;
        Vector2[] core = shrunk[0];
        foreach (Vector2[] c in shrunk)
            if (Area(c) > Area(core)) core = c;
        Godot.Collections.Array<Vector2[]> grown = Geometry2D.OffsetPolygon(core, round, Geometry2D.PolyJoinType.Round);
        if (grown.Count == 0 || grown[0].Length < 3) return pts;
        Vector2[] smooth = grown[0];
        int n = smooth.Length;
        float total = 0.0f;
        for (int i = 0; i < n; i++) total += smooth[i].DistanceTo(smooth[(i + 1) % n]);
        if (total < Lobe * 3.0f) return smooth;
        // 둘레를 따라 걸으며 혹과 혹 사이를 안으로 판다
        int lobes = Math.Max(5, (int)MathF.Round(total / Lobe, MidpointRounding.AwayFromZero));
        int samples = lobes * 6;
        var blob = new Vector2[samples];
        int seg = 0;
        float segStart = 0.0f;
        float segLen = smooth[0].DistanceTo(smooth[1 % n]);
        Vector2 center = Vector2.Zero;
        foreach (Vector2 q in smooth) center += q / n;
        for (int k = 0; k < samples; k++)
        {
            float d = total * k / samples;
            while (d > segStart + segLen && seg < n - 1)
            {
                segStart += segLen;
                seg++;
                segLen = smooth[seg].DistanceTo(smooth[(seg + 1) % n]);
            }
            Vector2 at = smooth[seg].Lerp(smooth[(seg + 1) % n], Math.Clamp((d - segStart) / Math.Max(0.001f, segLen), 0.0f, 1.0f));
            float depth = LobeDepth * (0.6f + 0.8f * (Hash(seed, k / 6, 77) % 100) / 100.0f);
            float dip = 1.0f - Math.Abs(Mathf.Sin(Mathf.Pi * (k % 6) / 6.0f + Mathf.Pi / 12.0f));
            blob[k] = at + (center - at).Normalized() * depth * dip;
        }
        return Geometry2D.TriangulatePolygon(blob).Length == 0 ? smooth : blob;
    }

    private static Vector2[] CounterClockwise(Vector2[] pts)
    {
        var ring = (Vector2[])pts.Clone();
        if (Geometry2D.IsPolygonClockwise(ring)) Array.Reverse(ring);
        return ring;
    }

    /// 윤곽을 안으로 들인다. 들일 수 없을 만큼 좁으면 그대로 돌려준다.
    private static Vector2[] Inset(Vector2[] pts, float by)
    {
        Vector2[] ring = CounterClockwise(pts);
        Vector2[] best = null;
        float bestArea = 0.0f;
        foreach (Vector2[] candidate in Geometry2D.OffsetPolygon(ring, -by))
        {
            if (candidate.Length < 3 || Geometry2D.IsPolygonClockwise(candidate)) continue;
            float area = Area(candidate);
            if (area > bestArea)
            {
                best = candidate;
                bestArea = area;
            }
        }
        return bestArea > 0.0f ? best : ring;
    }

    /// 건물을 그 중심이 놓인 셀에 나눠 담는다. 어느 셀에도 속하지 않는 건물(통로에 깎인 건물)은 버린다.
    private List<Lot>[] AssignBuildings()
    {
        var lots = new List<Lot>[_stage.Cells.Length];
        for (int i = 0; i < lots.Length; i++) lots[i] = new List<Lot>();
        for (int bi = 0; bi < _stage.Buildings.Length; bi++)
        {
            StageBuilding b = _stage.Buildings[bi];
            Vector2 center = Center(b.Points);
            int ci = CellAt(center);
            if (ci >= 0) lots[ci].Add(new Lot { Points = b.Points, Center = center, Area = Area(b.Points), Levels = b.Levels, Landmark = b.Landmark, Seed = bi });
        }
        return lots;
    }
}
