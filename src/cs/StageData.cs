using System;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity;

/// 판정상의 벽돌 하나. 블록을 작은 길로 쪼갠 구획이다.
public sealed class StageCell
{
    public Vector2[] Points;
    public int Hp;
    public bool Landmark;
    /// 실제로 건물이 없던 구획
    public bool Empty;
    /// 부서지지 않는 구획. 지금의 스테이지에는 없다.
    public bool Solid;

    /// 숲이나 공원인 셀인지. 실제로 건물이 없던 낮은 구획이 그렇다. 판정과 화면이 같은 기준을 쓴다.
    public bool IsPark => Empty && Hp <= 1 && !Landmark;
}

public sealed class StageBuilding
{
    public Vector2[] Points;
    public int Levels;
    public bool Landmark;
}

public sealed class StageRoad
{
    public Vector2[] Points;
    public string RoadClass;
    public float RealWidth;
}

public sealed class StagePoi
{
    public Vector2 Position;
    public string Kind;
    public string Name;
}

/// 그 동네의 명소가 선 자리.
public sealed class StageSight
{
    public Vector2 At;
    /// 부서지지 않는가
    public bool Solid;
    /// 목표인가
    public bool Target;
}

/// 스테이지 파일(map.json)을 읽어 담아 두는 순수 데이터 객체.
///
/// 장면 노드에 의존하지 않는다. 판정(Sim)과 화면(BoardView)이 함께 쓴다.
/// 좌표는 지도 좌표다. x는 화면 오른쪽, y는 기준선에서 화면 위쪽으로 가는 거리(m).
public partial class StageData : RefCounted
{
    public double Width;
    public double Height;
    public double BallDiameter;

    public StageCell[] Cells = Array.Empty<StageCell>();
    public StageBuilding[] Buildings = Array.Empty<StageBuilding>();
    public StageRoad[] Roads = Array.Empty<StageRoad>();
    /// 호수의 윤곽. 섬은 구멍으로 빠져 있지 않고 셀이 그 위를 덮는다.
    public Vector2[][] Lakes = Array.Empty<Vector2[]>();
    public StagePoi[] Pois = Array.Empty<StagePoi>();
    /// 공원의 윤곽
    public Vector2[][] Parks = Array.Empty<Vector2[]>();
    /// 통로 면의 바깥 윤곽. 물 위를 지나는 통로(다리)를 가릴 때 쓴다
    public Vector2[][] Corridors = Array.Empty<Vector2[]>();
    /// 명소가 선 자리. 없으면 null.
    public StageSight Sight;

    // 아래 넷은 아직 GDScript 로 남은 본체와 테스트가 읽는 길이다. C# 의 배열은 GDScript 에서 바로 읽지 못한다. 그쪽을 옮기면 없앤다.
    private GArray _cellDicts;

    /// 셀들을 {points, hp, landmark, empty, solid} 사전의 목록으로 돌려준다.
    public GArray CellList()
    {
        if (_cellDicts != null) return _cellDicts;
        _cellDicts = new GArray();
        foreach (StageCell c in Cells)
            _cellDicts.Add(new GDict { { "points", c.Points }, { "hp", c.Hp }, { "landmark", c.Landmark }, { "empty", c.Empty }, { "solid", c.Solid } });
        return _cellDicts;
    }

    public int BuildingCount() => Buildings.Length;

    public int LakeCount() => Lakes.Length;

    public int CorridorCount() => Corridors.Length;

    /// 명소의 자리를 {at, solid, target} 사전으로 돌려준다. 없으면 빈 사전.
    public GDict SightDict() => Sight == null ? new GDict() : new GDict { { "at", Sight.At }, { "solid", Sight.Solid }, { "target", Sight.Target } };

    /// 파일을 읽는다. 못 읽으면 null.
    public static StageData LoadFile(string path)
    {
        if (!FileAccess.FileExists(path))
        {
            GD.PushError($"스테이지 파일이 없다: {path}");
            return null;
        }
        Variant parsed = Json.ParseString(FileAccess.GetFileAsString(path));
        if (parsed.VariantType != Variant.Type.Dictionary)
        {
            GD.PushError($"스테이지 파일을 읽을 수 없다: {path}");
            return null;
        }
        return FromDict(parsed.AsGodotDictionary());
    }

    public static StageData FromDict(GDict d)
    {
        var s = new StageData { Width = Num(d, "W"), Height = Num(d, "H"), BallDiameter = Num(d, "ball") };
        GArray cells = List(d, "cells");
        s.Cells = new StageCell[cells.Count];
        for (int i = 0; i < cells.Count; i++)
        {
            GDict c = cells[i].AsGodotDictionary();
            s.Cells[i] = new StageCell { Points = Points(c["p"].AsGodotArray()), Hp = Int(c, "hp", 1), Landmark = Int(c, "lm", 0) == 1, Empty = Int(c, "e", 0) == 1, Solid = Int(c, "s", 0) == 1 };
        }
        GArray buildings = List(d, "buildings");
        s.Buildings = new StageBuilding[buildings.Count];
        for (int i = 0; i < buildings.Count; i++)
        {
            GDict b = buildings[i].AsGodotDictionary();
            s.Buildings[i] = new StageBuilding { Points = Points(b["p"].AsGodotArray()), Levels = Int(b, "lv", 1), Landmark = Int(b, "lm", 0) == 1 };
        }
        GArray roads = List(d, "roads");
        s.Roads = new StageRoad[roads.Count];
        for (int i = 0; i < roads.Count; i++)
        {
            GDict r = roads[i].AsGodotDictionary();
            s.Roads[i] = new StageRoad { Points = Points(r["l"].AsGodotArray()), RoadClass = r.ContainsKey("c") ? r["c"].AsString() : "", RealWidth = (float)Num(r, "w") };
        }
        GArray lakes = List(d, "lake");
        s.Lakes = new Vector2[lakes.Count][];
        for (int i = 0; i < lakes.Count; i++) s.Lakes[i] = Points(lakes[i].AsGodotDictionary()["p"].AsGodotArray());
        GArray parks = List(d, "parks");
        s.Parks = new Vector2[parks.Count][];
        for (int i = 0; i < parks.Count; i++) s.Parks[i] = Points(parks[i].AsGodotArray());
        GArray corridors = List(d, "corridors");
        s.Corridors = new Vector2[corridors.Count][];
        for (int i = 0; i < corridors.Count; i++) s.Corridors[i] = Points(corridors[i].AsGodotDictionary()["p"].AsGodotArray());
        if (d.ContainsKey("sight"))
        {
            GDict sg = d["sight"].AsGodotDictionary();
            GArray at = sg["at"].AsGodotArray();
            s.Sight = new StageSight { At = new Vector2((float)at[0].AsDouble(), (float)at[1].AsDouble()), Solid = Int(sg, "s", 0) == 1, Target = Int(sg, "lm", 0) == 1 };
        }
        GArray pois = List(d, "pois");
        s.Pois = new StagePoi[pois.Count];
        for (int i = 0; i < pois.Count; i++)
        {
            GDict p = pois[i].AsGodotDictionary();
            s.Pois[i] = new StagePoi { Position = new Vector2((float)Num(p, "x"), (float)Num(p, "y")), Kind = p.ContainsKey("k") ? p["k"].AsString() : "", Name = p.ContainsKey("n") ? p["n"].AsString() : "" };
        }
        return s;
    }

    /// 지정한 등급의 도로 꼭짓점 중 목표 지점에 가장 가까운 것을 돌려준다. 없으면 목표 지점 그대로.
    public Vector2 NearestRoadPoint(string[] classes, Vector2 target)
    {
        Vector2 best = target;
        float bestD = float.PositiveInfinity;
        foreach (StageRoad r in Roads)
        {
            if (Array.IndexOf(classes, r.RoadClass) < 0) continue;
            foreach (Vector2 pt in r.Points)
            {
                float d = pt.DistanceSquaredTo(target);
                if (d < bestD)
                {
                    bestD = d;
                    best = pt;
                }
            }
        }
        return best;
    }

    /// NearestRoadPoint 와 같되, 그 지점에서 도로가 뻗는 방향도 함께 돌려준다.
    public (Vector2 point, Vector2 direction) NearestRoadSegment(string[] classes, Vector2 target)
    {
        Vector2 best = target;
        Vector2 dir = Vector2.Up;
        float bestD = float.PositiveInfinity;
        foreach (StageRoad r in Roads)
        {
            if (Array.IndexOf(classes, r.RoadClass) < 0) continue;
            Vector2[] pts = r.Points;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                float d = pts[i].DistanceSquaredTo(target);
                if (d < bestD && pts[i] != pts[i + 1])
                {
                    bestD = d;
                    best = pts[i];
                    dir = (pts[i + 1] - pts[i]).Normalized();
                }
            }
        }
        return (best, dir);
    }

    private static double Num(GDict d, string key) => d.ContainsKey(key) ? d[key].AsDouble() : 0.0;

    private static int Int(GDict d, string key, int fallback) => d.ContainsKey(key) ? d[key].AsInt32() : fallback;

    private static GArray List(GDict d, string key) => d.ContainsKey(key) ? d[key].AsGodotArray() : new GArray();

    private static Vector2[] Points(GArray flat)
    {
        var pts = new Vector2[flat.Count / 2];
        for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2((float)flat[2 * i].AsDouble(), (float)flat[2 * i + 1].AsDouble());
        return pts;
    }
}
