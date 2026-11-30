using System;
using System.Collections.Generic;
using Godot;

namespace SmashCity.Render;

/// 셀 하나의 위를 꾸미는 일: 지붕, 숲의 나무, 건물의 벽.
public partial class BoardView
{
    /// 심을 나무 하나.
    private sealed class TreeSpec
    {
        public Vector2 At;
        /// 잎이 둥근 나무인지, 뾰족한 나무인지
        public bool Round;
        public float Size;
        /// 서는 높이
        public float Base = SlabHeight;
        public Color Color;
    }

    /// 블록 위를 꾸민다. 높이는 블록 몸통의 윗면을 0으로 한다.
    ///
    /// 블록 자체가 건물이므로 여기서는 지붕만 얹는다. 종류마다 지붕이 다르다.
    /// 집은 뾰족지붕과 굴뚝, 낮은 건물은 층층이 좁아지는 기와지붕, 높은 건물은 옥상 정원과 물탱크가 있는 평지붕이다.
    /// 공원은 큰 나무를 심고, 목표 건물은 명소의 모양이나 유리 탑을 세운다.
    /// 숫자 표지를 띄울 자리(지도 좌표와 높이)를 _labelAt 에 남긴다.
    private void Furnish(SurfaceTool st, int ci, StageCell cell, Vector2[] lawn, List<Lot> real)
    {
        Vector2[] outline = _outline[ci];
        float area = Area(outline);
        Color roof = _roofTint[ci];
        Color wall = _wallTint[ci];
        int h = Hash(ci, 0, 17);
        Vector2 axis = LongestEdge(cell.Points);
        var side = new Vector2(-axis.Y, axis.X);
        switch (_kind[ci])
        {
            case KindLandmark:
                FurnishLandmark(st, ci, outline, area, real);
                break;
            case KindModel:
            {
                // 네모에 가까운 구획에 건물 모델을 통째로 올린다
                Fit fit = _fit[ci];
                float tall = ModelHeights[Math.Clamp(cell.Hp - 1, 0, 3)];
                Model model = ModelLibrary.PickByShape(cell.Hp >= 4 ? ModelLibrary.Towers : ModelLibrary.Buildings, fit.HalfLong / Math.Max(1.0f, fit.HalfShort), h);
                if (model != null) AddModelFit(st, model, fit, tall, wall, roof);
                _labelAt[ci] = new Vector3(fit.Center.X, tall + 16.0f, fit.Center.Y);
                ObjectCount++;
                break;
            }
            case KindHeritage:
                FurnishHeritage(st, ci, outline, area);
                break;
            case KindPark:
                FurnishPark(st, ci, lawn, axis, side, h);
                break;
            case KindHouse:
            {
                // 처마 위에 뾰족지붕
                float peak = Math.Clamp(MathF.Sqrt(area) * 0.3f, 10.0f, 26.0f);
                AddPrism(st, outline, 0.0f, 2.2f, roof.Lightened(0.18f), roof.Darkened(0.12f), 0.0f);
                AddPrism(st, Inset(outline, 1.5f), 2.2f, 2.2f, roof, roof, peak);
                Vector2 spot = RoomiestPoint(lawn);
                Vector2 chimney = spot + axis * Math.Min(9.0f, MathF.Sqrt(area) * 0.12f);
                if (Geometry2D.IsPointInPolygon(chimney, lawn))
                    AddPrism(st, Rect(chimney, axis, side, 2.6f, 2.6f), 2.2f, peak * 0.75f + 6.0f, wall.Darkened(0.1f), Warm, 0.0f);
                _labelAt[ci] = new Vector3(spot.X, peak + 20.0f, spot.Y);
                ObjectCount++;
                break;
            }
            case KindTiered:
            {
                // 층층이 좁아지는 기와지붕
                float step = Math.Clamp(MathF.Sqrt(area) * 0.11f, 5.0f, 12.0f);
                AddPrism(st, outline, 0.0f, 2.5f, roof.Lightened(0.2f), roof.Darkened(0.12f), 0.0f);
                Vector2[] ring = outline;
                float top = 2.5f;
                for (int k = 0; k < 3; k++)
                {
                    Vector2[] next = Inset(ring, step);
                    if (next.Length < 3 || Area(next) > Area(ring) * 0.96f || Area(next) < 120.0f) break;
                    AddPrism(st, next, top, top + 6.0f, roof.Lightened(0.07f * (k + 1)), roof.Darkened(0.1f), 0.0f);
                    ring = next;
                    top += 6.0f;
                }
                Vector2 spot = RoomiestPoint(ring);
                _labelAt[ci] = new Vector3(spot.X, top + 18.0f, spot.Y);
                ObjectCount++;
                break;
            }
            default:
                FurnishFlat(st, ci, outline, lawn, axis, side, roof, wall);
                break;
        }
    }

    /// 목표 건물. 명소가 정해져 있으면 그 모양으로, 아니면 유리 탑으로 세운다.
    private void FurnishLandmark(SurfaceTool st, int ci, Vector2[] outline, float area, List<Lot> real)
    {
        Lot tower = null;
        foreach (Lot b in real)
            if (b.Landmark && (tower == null || b.Area > tower.Area)) tower = b;
        AddPrism(st, outline, 0.0f, 2.5f, LandmarkLot, GoldWall, 0.0f);
        if (ci == _sightCell)
        {
            // 목표가 명소면 그 명소의 모양으로 세운다
            bool placed = !float.IsPositiveInfinity(_sightAt.X) && Geometry2D.IsPointInPolygon(_sightAt, outline);
            Vector2 spot = placed ? _sightAt : (tower != null ? tower.Center : Center(outline));
            float peak = AddSight(st, spot, Math.Clamp(MathF.Sqrt(area) * 0.36f, 30.0f, 52.0f));
            _sightTop = new Vector3(spot.X, peak, spot.Y);
            _labelAt[ci] = new Vector3(spot.X, peak + 170.0f, spot.Y);
        }
        else if (tower != null)
        {
            float top = DisplayHeight(tower.Levels, true);
            AddBands(st, tower.Points, 2.5f, top, 18, GlassFrame, GlassDeep, Gold, 0.36f, false);
            _labelAt[ci] = new Vector3(tower.Center.X, top + 66.0f, tower.Center.Y);
        }
    }

    /// 깨지지 않는 셀. 층층이 좁아지는 큰 기와지붕을 얹는다. 처마가 몸통 밖으로 나온다. 숫자는 붙이지 않는다.
    private void FurnishHeritage(SurfaceTool st, int ci, Vector2[] outline, float area)
    {
        Color tile = _heritageRoof;
        Vector2[] eave = Inset(outline, 1.0f);
        AddPrism(st, eave, 0.0f, 3.0f, tile.Lightened(0.12f), tile.Darkened(0.18f), 0.0f);
        ObjectCount++;
        if (ci == _sightCell)
        {
            // 깨지지 않는 명소. 기와지붕 대신 그 명소의 모양을 세운다.
            _sightTop = new Vector3(_sightAt.X, AddSight(st, _sightAt, Math.Clamp(MathF.Sqrt(area) * 0.36f, 30.0f, 52.0f), 3.0f), _sightAt.Y);
            return;
        }
        Vector2[] ring = eave;
        float top = 3.0f;
        float step = Math.Clamp(MathF.Sqrt(area) * 0.12f, 6.0f, 14.0f);
        for (int k = 0; k < 4; k++)
        {
            Vector2[] next = Inset(ring, step);
            if (next.Length < 3 || Area(next) > Area(ring) * 0.96f || Area(next) < 150.0f) break;
            AddPrism(st, next, top, top + 7.0f, tile.Lightened(0.05f * (k + 1)), tile.Darkened(0.12f), 0.0f);
            ring = next;
            top += 7.0f;
        }
        AddPrism(st, Inset(ring, step * 0.5f), top, top, _heritageTrim, _heritageTrim, 9.0f);
    }

    /// 숲. 나무를 줄지어 심고 사이사이에 덤불, 꽃, 바위를 둔다. 몇 곳에는 조각상을 세운다.
    private void FurnishPark(SurfaceTool st, int ci, Vector2[] lawn, Vector2 axis, Vector2 side, int h)
    {
        Vector2 spot = RoomiestPoint(lawn);
        _labelAt[ci] = new Vector3(spot.X, 44.0f, spot.Y);
        bool statued = h % 4 == 0 && AddProp(st, ModelLibrary.Statues, spot, 0.0f, 26.0f, h);
        Rect2 box = Bounds(lawn);
        Vector2 origin = box.GetCenter();
        int reach = (int)Math.Ceiling(box.Size.Length() / 2.0f / TreeSpacing);
        int planted = 0;
        for (int ix = -reach; ix <= reach; ix++)
        {
            for (int iy = -reach; iy <= reach; iy++)
            {
                int t = Hash(ci, ix * 31 + 7, iy);
                Vector2 at = origin + axis * (ix * TreeSpacing) + side * (iy * TreeSpacing) + new Vector2((t >> 4) % 13 - 6.0f, (t >> 8) % 13 - 6.0f);
                if (!TreeFits(at, lawn) || (statued && at.DistanceTo(spot) < 22.0f)) continue;
                bool lakeside = false;
                foreach (Vector2[] lake in _stage.Lakes)
                    if (ClosestOnRing(lake, at).DistanceTo(at) < 52.0f) lakeside = true;
                bool roundTree = lakeside || (t >> 12) % 3 != 0;
                bool blossom = lakeside || (t >> 22) % 100 / 100.0f < _blossom;
                Color[] palette = blossom ? BlossomColors : (roundTree ? Leaf : Pine);
                AddTree(st, new TreeSpec { At = at, Round = roundTree, Size = 1.5f + (t >> 14) % 5 * 0.12f, Base = 0.0f, Color = palette[(t >> 17) % 3] });
                planted++;
                Vector2 extra = at + axis * 15.0f + side * 11.0f;
                if (!TreeFits(extra, lawn)) continue;
                switch ((t >> 20) % 4)
                {
                    case 0: AddProp(st, ModelLibrary.Bushes, extra, 0.0f, 10.0f, t); break;
                    case 1: AddProp(st, ModelLibrary.Flowers, extra, 0.0f, 8.0f, t); break;
                    case 2: AddProp(st, ModelLibrary.Rocks, extra, 0.0f, 8.0f, t); break;
                }
            }
        }
        if (planted == 0 && Geometry2D.IsPointInPolygon(spot, lawn))
            AddTree(st, new TreeSpec { At = spot, Round = true, Size = 1.2f, Base = 0.0f, Color = Leaf[h % 3] });
    }

    /// 평지붕: 색 테두리 안에 밝은 옥상, 그 위에 표지판과 옥탑, 물탱크, 화분.
    private void FurnishFlat(SurfaceTool st, int ci, Vector2[] outline, Vector2[] lawn, Vector2 axis, Vector2 side, Color roof, Color wall)
    {
        AddPrism(st, outline, 0.0f, 2.2f, roof, roof.Darkened(0.12f), 0.0f);
        AddPrism(st, lawn, 2.2f, 3.6f, Deck, Deck.Darkened(0.1f), 0.0f);
        Vector2 spot = RoomiestPoint(lawn);
        AddLathe(st, spot, new[] { new Vector2(15.0f, 3.6f), new Vector2(15.0f, 4.6f), new Vector2(11.0f, 4.6f), new Vector2(11.0f, 5.0f), new Vector2(0.0f, 5.0f) }, 16,
            new[] { roof, roof, RoofWhite, RoofWhite });
        Vector2 hut = spot + axis * 30.0f;
        if (RectFits(Rect(hut, axis, side, 8.0f, 6.0f), lawn))
            AddPrism(st, Rect(hut, axis, side, 8.0f, 6.0f), 3.6f, 12.0f, roof.Lightened(0.15f), wall, 0.0f);
        Vector2 tank = spot - axis * 28.0f + side * 6.0f;
        if (TreeFits(tank, lawn))
            AddLathe(st, tank, new[] { new Vector2(5.5f, 3.6f), new Vector2(5.5f, 12.0f), new Vector2(0.0f, 14.5f) }, 8, new[] { Stone, Stone.Lightened(0.15f) });
        // 옥상 소품: 파라솔, 덤불, 꽃. 가져온 모델을 쓴다.
        Vector2[] decor = { side * 26.0f, side * -26.0f + axis * 8.0f, side * 22.0f + axis * 24.0f, side * -24.0f - axis * 18.0f, axis * -44.0f, axis * 46.0f + side * 10.0f };
        for (int k = 0; k < decor.Length; k++)
        {
            Vector2 place = spot + decor[k];
            if (!TreeFits(place, lawn)) continue;
            int pick = Hash(ci, k, 41);
            switch (k % 3)
            {
                case 0:
                    if (!AddProp(st, ModelLibrary.Parasols, place, 3.6f, 15.0f, pick))
                        AddTree(st, new TreeSpec { At = place, Round = true, Size = 0.75f, Base = 3.6f, Color = Leaf[pick % 3] });
                    break;
                case 1: AddProp(st, ModelLibrary.Bushes, place, 3.6f, 9.0f, pick); break;
                default: AddProp(st, ModelLibrary.Flowers, place, 3.6f, 7.0f, pick); break;
            }
        }
        _labelAt[ci] = new Vector3(spot.X, 24.0f, spot.Y);
        ObjectCount++;
    }

    /// 다각형 안에서 가장자리로부터 가장 먼 점을 대강 찾는다.
    private static Vector2 RoomiestPoint(Vector2[] poly)
    {
        Rect2 box = Bounds(poly);
        Vector2 best = Center(poly);
        float bestD = -1.0f;
        for (int ix = 0; ix < 7; ix++)
        {
            for (int iy = 0; iy < 7; iy++)
            {
                Vector2 p = box.Position + new Vector2((ix + 0.5f) / 7.0f, (iy + 0.5f) / 7.0f) * box.Size;
                if (!Geometry2D.IsPointInPolygon(p, poly)) continue;
                float d = ClosestOnRing(poly, p).DistanceSquaredTo(p);
                if (d > bestD)
                {
                    bestD = d;
                    best = p;
                }
            }
        }
        return best;
    }

    private static Vector2 ClosestOnRing(Vector2[] pts, Vector2 p)
    {
        Vector2 best = pts[0];
        float bestD = float.PositiveInfinity;
        for (int i = 0; i < pts.Length; i++)
        {
            Vector2 q = Geometry2D.GetClosestPointToSegment(p, pts[i], pts[(i + 1) % pts.Length]);
            float d = q.DistanceSquaredTo(p);
            if (d < bestD)
            {
                bestD = d;
                best = q;
            }
        }
        return best;
    }

    private static bool RectFits(Vector2[] rect, Vector2[] poly)
    {
        for (int i = 0; i < rect.Length; i++)
        {
            if (!Geometry2D.IsPointInPolygon(rect[i], poly)) return false;
            if (!Geometry2D.IsPointInPolygon((rect[i] + rect[(i + 1) % rect.Length]) / 2.0f, poly)) return false;
        }
        return true;
    }

    private static bool TreeFits(Vector2 at, Vector2[] lawn)
    {
        foreach (Vector2 off in new[] { new Vector2(9, 0), new Vector2(-9, 0), new Vector2(0, 9), new Vector2(0, -9) })
            if (!Geometry2D.IsPointInPolygon(at + off, lawn)) return false;
        return true;
    }

    /// 큰 나무 하나와 작은 나무 둘.
    private void AddClump(SurfaceTool st, Vector2 at, int h, float size)
    {
        AddTree(st, new TreeSpec { At = at, Round = true, Size = 1.9f * size, Base = 0.0f, Color = Leaf[(h >> 4) % 3] });
        AddTree(st, new TreeSpec { At = at + new Vector2(19, 9) * size, Round = (h >> 7) % 2 == 0, Size = 1.25f * size, Base = 0.0f, Color = Pine[(h >> 9) % 3] });
        AddTree(st, new TreeSpec { At = at + new Vector2(-17, 12) * size, Round = true, Size = 1.15f * size, Base = 0.0f, Color = Leaf[(h >> 12) % 3] });
    }

    private static Vector2[] Rect(Vector2 at, Vector2 axis, Vector2 side, float halfW, float halfD) => new[]
    {
        at - axis * halfW - side * halfD, at + axis * halfW - side * halfD,
        at + axis * halfW + side * halfD, at - axis * halfW + side * halfD,
    };

    /// 층마다 벽 띠와 유리 띠를 번갈아 두른 기둥. taper가 1보다 작으면 위로 갈수록 그 비율까지 좁아진다.
    /// grid 를 켜면 유리 띠를 세로 기둥으로 끊어 창문이 격자로 보이게 한다.
    private void AddBands(SurfaceTool st, Vector2[] pts, float y0, float y1, int floors, Color wall, Color glass, Color roof, float taper, bool grid)
    {
        int n = pts.Length;
        if (n < 3) return;
        Vector2 center = Center(pts);
        float floorH = (y1 - y0) / floors;
        var levels = new List<float> { y0 };
        for (int f = 0; f < floors; f++)
        {
            levels.Add(y0 + (f + 0.38f) * floorH);
            levels.Add(y0 + (f + 1.0f) * floorH);
        }
        for (int i = 0; i < levels.Count - 1; i++)
        {
            float s0 = Mathf.Lerp(1.0f, taper, (levels[i] - y0) / (y1 - y0));
            float s1 = Mathf.Lerp(1.0f, taper, (levels[i + 1] - y0) / (y1 - y0));
            bool isGlass = i % 2 == 1;
            Color color = isGlass ? glass : wall;
            if (i == 0) color = wall.Darkened(0.14f); // 바닥에 닿는 띠는 어둡게 해 건물이 땅에 붙어 보이게 한다
            for (int k = 0; k < n; k++)
            {
                Vector2 a = center + (pts[k] - center) * s0;
                Vector2 b = center + (pts[(k + 1) % n] - center) * s0;
                Vector2 aUp = center + (pts[k] - center) * s1;
                Vector2 bUp = center + (pts[(k + 1) % n] - center) * s1;
                float length = a.DistanceTo(b);
                if (!(grid && isGlass) || length < WindowPitch * 1.2f)
                {
                    WallQuad(st, a, b, aUp, bUp, levels[i], levels[i + 1], 0.0f, 1.0f, color);
                    continue;
                }
                // 창 하나마다 양옆에 벽 기둥을 세운다
                int count = Math.Max(1, (int)(length / WindowPitch));
                for (int w = 0; w < count; w++)
                {
                    float t0 = (float)w / count;
                    float t1 = (float)(w + 1) / count;
                    float gap = (t1 - t0) * 0.19f;
                    WallQuad(st, a, b, aUp, bUp, levels[i], levels[i + 1], t0, t0 + gap, wall);
                    WallQuad(st, a, b, aUp, bUp, levels[i], levels[i + 1], t0 + gap, t1 - gap, glass);
                    WallQuad(st, a, b, aUp, bUp, levels[i], levels[i + 1], t1 - gap, t1, wall);
                }
            }
        }
        st.SetColor(roof);
        var top = new Vector2[n];
        for (int i = 0; i < n; i++) top[i] = center + (pts[i] - center) * taper;
        foreach (int idx in Geometry2D.TriangulatePolygon(top)) st.AddVertex(At(top[idx], y1));
    }

    // 벽의 생김새 다섯 가지의 값: 창이 시작하고 끝나는 높이(층 높이에 대한 비율), 창 하나의 폭, 창 양옆 벽의 비율
    private static readonly float[] FacadeSill = { 0.34f, 0.42f, 0.1f, 0.4f, 0.34f };
    private static readonly float[] FacadeHead = { 0.9f, 0.9f, 0.95f, 0.8f, 0.9f };
    private static readonly float[] FacadePitch = { 12.0f, 0.0f, 9.0f, 13.0f, 12.0f };
    private static readonly float[] FacadePier = { 0.19f, 0.0f, 0.12f, 0.3f, 0.19f };

    /// 건물의 벽. 건물마다 다른 생김새를 고르고, 1층은 가게처럼 꾸미고, 창문 몇 개에는 불을 켠다.
    ///
    /// 생김새는 다섯 가지다. 0 격자 창, 1 가로로 이어진 띠 창, 2 세로 기둥 사이의 통유리, 3 작은 창이 띄엄띄엄 난 주택 벽, 4 엇갈린 창.
    /// 층마다 벽의 밝기를 조금씩 달리해 줄무늬가 지게 하고, 맨 아래는 어둡게 해 건물이 땅에 붙어 보이게 한다.
    private void AddFacade(SurfaceTool st, Vector2[] pts, float y0, float y1, int floors, Color wall, Color accent, Color roof, int seed)
    {
        int n = pts.Length;
        if (n < 3) return;
        int style = seed % 5;
        float floorH = (y1 - y0) / floors;
        Color glass = Windows[(seed >> 3) % Windows.Length];
        for (int f = 0; f < floors; f++)
        {
            float bottom = y0 + f * floorH;
            Color shade = f % 2 == 0 ? wall : wall.Darkened(0.045f);
            float lo = FacadeSill[style];
            float hi = FacadeHead[style];
            float gap = FacadePier[style];
            float step = FacadePitch[style];
            Color pane = glass;
            if (f == 0)
            {
                // 1층: 큰 진열창과 그 위의 차양
                lo = 0.12f;
                hi = 0.66f;
                gap = 0.1f;
                step = 14.0f;
                pane = glass.Darkened(0.28f);
            }
            for (int k = 0; k < n; k++)
            {
                Vector2 a = pts[k];
                Vector2 b = pts[(k + 1) % n];
                float length = a.DistanceTo(b);
                WallQuad(st, a, b, a, b, bottom, bottom + floorH * lo, 0.0f, 1.0f, f == 0 ? shade.Darkened(0.16f) : shade);
                if (f == 0)
                {
                    WallQuad(st, a, b, a, b, bottom + floorH * hi, bottom + floorH * 0.84f, 0.0f, 1.0f, accent);
                    WallQuad(st, a, b, a, b, bottom + floorH * 0.84f, bottom + floorH, 0.0f, 1.0f, shade);
                }
                else if (hi < 1.0f)
                {
                    WallQuad(st, a, b, a, b, bottom + floorH * hi, bottom + floorH, 0.0f, 1.0f, shade);
                }
                float w0 = bottom + floorH * lo;
                float w1 = bottom + floorH * hi;
                if (step <= 0.0f)
                {
                    // 띠 창: 모서리만 남기고 가로로 이어진다
                    float edge = Math.Min(0.12f, 3.0f / Math.Max(1.0f, length));
                    WallQuad(st, a, b, a, b, w0, w1, 0.0f, edge, shade);
                    WallQuad(st, a, b, a, b, w0, w1, edge, 1.0f - edge, pane);
                    WallQuad(st, a, b, a, b, w0, w1, 1.0f - edge, 1.0f, shade);
                    continue;
                }
                if (length < step * 0.9f)
                {
                    WallQuad(st, a, b, a, b, w0, w1, 0.0f, 1.0f, shade);
                    continue;
                }
                int count = Math.Max(1, (int)(length / step));
                for (int w = 0; w < count; w++)
                {
                    float t0 = (float)w / count;
                    float t1 = (float)(w + 1) / count;
                    float pier = (t1 - t0) * gap;
                    int h = Hash(seed + f * 31, k * 17 + w, 91);
                    bool open = !(style == 4 && f > 0 && (w + f) % 2 == 1);
                    if (!open)
                    {
                        WallQuad(st, a, b, a, b, w0, w1, t0, t1, shade);
                        continue;
                    }
                    Color color = pane;
                    // 창 몇 개에는 불이 켜져 있고, 몇 개는 커튼이 쳐져 있다
                    if (f > 0 && h % 9 == 0) color = Lit;
                    else if (f > 0 && h % 7 == 0) color = pane.Darkened(0.2f);
                    WallQuad(st, a, b, a, b, w0, w1, t0, t0 + pier, shade);
                    WallQuad(st, a, b, a, b, w0, w1, t0 + pier, t1 - pier, color);
                    WallQuad(st, a, b, a, b, w0, w1, t1 - pier, t1, shade);
                }
            }
        }
        st.SetColor(roof);
        foreach (int idx in Geometry2D.TriangulatePolygon(pts)) st.AddVertex(At(pts[idx], y1));
    }

    /// 벽의 한 변에서 t0~t1 구간만큼의 네모.
    private void WallQuad(SurfaceTool st, Vector2 a, Vector2 b, Vector2 aUp, Vector2 bUp, float y0, float y1, float t0, float t1, Color color)
    {
        st.SetColor(color);
        Vector3 p0 = At(a.Lerp(b, t0), y0);
        Vector3 p1 = At(a.Lerp(b, t1), y0);
        Vector3 q0 = At(aUp.Lerp(bUp, t0), y1);
        Vector3 q1 = At(aUp.Lerp(bUp, t1), y1);
        st.AddVertex(p0);
        st.AddVertex(p1);
        st.AddVertex(q1);
        st.AddVertex(p0);
        st.AddVertex(q1);
        st.AddVertex(q0);
    }

    /// 건물 밑동의 그늘. 윤곽을 조금 넓힌 어두운 띠를 바닥에 깔아 건물이 땅에 붙어 보이게 한다.
    private void AddSkirt(SurfaceTool st, Vector2[] outline)
    {
        foreach (Vector2[] grown in Geometry2D.OffsetPolygon(CounterClockwise(outline), Skirt, Geometry2D.PolyJoinType.Round))
            if (grown.Length >= 3 && !Geometry2D.IsPolygonClockwise(grown)) AddPrism(st, grown, 0.0f, 0.32f, Shade, Shade, 0.0f);
    }

    /// 구획을 감싸는 가장 작은 네모와, 구획이 그 네모를 얼마나 채우는지를 구한다. 못 구하면 null.
    private static Fit BoundingRect(Vector2[] pts)
    {
        Vector2[] hull = Geometry2D.ConvexHull(pts);
        Fit best = null;
        float bestArea = float.PositiveInfinity;
        for (int i = 0; i < hull.Length - 1; i++)
        {
            Vector2 dir = (hull[i + 1] - hull[i]).Normalized();
            if (dir == Vector2.Zero) continue;
            var side = new Vector2(-dir.Y, dir.X);
            var lo = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var hi = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (Vector2 p in hull)
            {
                float u = p.Dot(dir);
                float v = p.Dot(side);
                lo = new Vector2(Math.Min(lo.X, u), Math.Min(lo.Y, v));
                hi = new Vector2(Math.Max(hi.X, u), Math.Max(hi.Y, v));
            }
            Vector2 size = hi - lo;
            if (size.X * size.Y >= bestArea) continue;
            bestArea = size.X * size.Y;
            Vector2 mid = (lo + hi) / 2.0f;
            bool longFirst = size.X >= size.Y;
            best = new Fit
            {
                Center = dir * mid.X + side * mid.Y,
                Along = longFirst ? dir : side,
                Across = longFirst ? side : dir,
                HalfLong = Math.Max(size.X, size.Y) / 2.0f,
                HalfShort = Math.Min(size.X, size.Y) / 2.0f,
            };
        }
        if (best != null) best.Fill = Area(pts) / Math.Max(1.0f, bestArea);
        return best;
    }

    /// 가져온 건물 모델을 네모에 맞춰 올린다. 모델의 긴 쪽이 네모의 긴 쪽을 따르도록 바닥을 늘린다.
    ///
    /// 이 건물들은 벽과 지붕이 모두 어두운 청회색이라 이 판의 밝은 색과 어긋난다.
    /// 회색 계열인 면만 골라, 위를 보는 면은 지붕 색으로, 옆을 보는 면은 벽 색으로 물들인다. 밝기의 차이는 살려 창과 띠가 그대로 읽히게 한다.
    /// 차양이나 문처럼 원래 색이 있는 면은 그대로 둔다.
    private void AddModelFit(SurfaceTool st, Model model, Fit fit, float height, Color wall, Color roof)
    {
        Vector3[] points = model.Points;
        bool longIsX = model.Half.X >= model.Half.Y;
        float sx = (longIsX ? fit.HalfLong : fit.HalfShort) / Math.Max(0.0001f, model.Half.X);
        float sz = (longIsX ? fit.HalfShort : fit.HalfLong) / Math.Max(0.0001f, model.Half.Y);
        Vector2 ax = longIsX ? fit.Along : fit.Across;
        Vector2 az = longIsX ? fit.Across : fit.Along;
        // 지도 좌표의 방향을 장면 좌표로 옮긴다
        var x3 = new Vector3(ax.X, 0.0f, -ax.Y);
        var z3 = new Vector3(az.X, 0.0f, -az.Y);
        Vector3 origin = At(fit.Center, 0.0f);
        for (int t = 0; t + 2 < points.Length; t += 3)
        {
            bool up = Math.Abs((points[t + 1] - points[t]).Cross(points[t + 2] - points[t]).Normalized().Y) > 0.7f;
            for (int k = 0; k < 3; k++)
            {
                Color c = model.Colors[t + k];
                if (c.S < 0.32f)
                {
                    float shade = Mathf.Lerp(0.82f, 1.08f, Math.Clamp((c.V - 0.35f) / 0.65f, 0.0f, 1.0f));
                    Color tint = up ? roof : wall;
                    c = new Color(tint.R * shade, tint.G * shade, tint.B * shade);
                }
                st.SetColor(c);
                Vector3 v = points[t + k];
                st.AddVertex(origin + x3 * (v.X * sx) + z3 * (v.Z * sz) + new Vector3(0.0f, v.Y * height, 0.0f));
            }
        }
    }

    /// 가져온 모델을 가로 크기에 맞춰 놓는다. 수련이나 카누처럼 납작한 것은 높이가 아니라 너비로 크기를 정한다.
    private void AddModelWide(SurfaceTool st, Model model, Vector2 at, float baseY, float width, int seed) =>
        AddModel(st, model, at, baseY, width / Math.Max(0.0001f, 2.0f * Math.Max(model.Half.X, model.Half.Y)), seed, null);
}
