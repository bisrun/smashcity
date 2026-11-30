using System;
using Godot;
using SmashCity.Render;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Tests;

/// 스테이지 자료와 그리는 코드의 테스트.
public partial class RunTests
{
    private void JamsilLoads()
    {
        StageData s = StageData.LoadFile(Jamsil);
        Check(s != null, "잠실 스테이지 파일을 읽는다");
        if (s == null) return;
        Check(s.Width > 1000.0 && s.Height > s.Width, "판은 세로로 길다");
        Check(s.BallDiameter > 0.0, "공 지름이 있다");
        Check(s.Cells.Length >= 80, $"벽돌이 80개 이상이다 (실제 {s.Cells.Length})");
        Check(s.Buildings.Length > s.Cells.Length, "건물이 벽돌보다 많다");
        Check(Array.Exists(s.Cells, c => c.Landmark), "목표 건물이 선 벽돌이 있다");
        Check(s.Lakes.Length >= 1, "호수가 있다");
        Check(s.Corridors.Length >= 1, "통로 면이 있다");
        Check(Balance.Load().Count > 0, "밸런스 값 파일을 읽는다");
    }

    private void JamsilShapesAreValid()
    {
        StageData s = StageData.LoadFile(Jamsil);
        if (s == null) return;
        int outside = 0;
        int badHp = 0;
        int untriangulated = 0;
        foreach (StageCell c in s.Cells)
        {
            if (c.Hp < 1 || c.Hp > 4) badHp++;
            if (Geometry2D.TriangulatePolygon(c.Points).Length == 0) untriangulated++;
            foreach (Vector2 p in c.Points)
                if (p.X < -5.0f || p.X > s.Width + 5.0 || p.Y < -5.0f || p.Y > s.Height + 5.0) outside++;
        }
        Check(badHp == 0, $"벽돌 HP는 1~4다 (벗어난 것 {badHp})");
        Check(outside == 0, $"벽돌은 판 안에 있다 (벗어난 꼭짓점 {outside})");
        Check(untriangulated == 0, $"모든 벽돌의 윗면을 삼각형으로 나눌 수 있다 (못 나눈 것 {untriangulated})");
    }

    private void NearestRoadPoint()
    {
        StageData s = Stage(new GDict
        {
            { "roads", new GArray
                {
                    new GDict { { "l", new GArray { 0, 0, 10, 10 } }, { "c", "primary" }, { "w", 20 } },
                    new GDict { { "l", new GArray { 50, 50, 60, 60 } }, { "c", "residential" }, { "w", 7 } },
                }
            },
        });
        Check(s.NearestRoadPoint(new[] { "primary" }, new Vector2(55, 55)) == new Vector2(10, 10), "지정한 등급의 도로에서만 찾는다");
        Check(s.NearestRoadPoint(new[] { "trunk" }, new Vector2(55, 55)) == new Vector2(55, 55), "해당 등급이 없으면 목표 지점을 돌려준다");
    }

    private void DisplayHeight()
    {
        Check(Mathf.IsEqualApprox(BoardView.DisplayHeight(10, false), 32.0f), "10층은 그대로 32m로 그린다");
        Check(BoardView.DisplayHeight(1, false) == 9.0f, "아주 낮은 건물도 9m로는 그린다");
        float tower = BoardView.DisplayHeight(123, true);
        Check(tower > 60.0f && tower < 555.0f, $"목표 건물은 눌러 그린다 (실제 {tower:0})");
    }

    private void BoardViewBuilds()
    {
        StageData s = StageData.LoadFile(Jamsil);
        if (s == null) return;
        var first = new BoardView();
        first.Build(s, 760.0f, -690.0f);
        var second = new BoardView();
        second.Build(s, 760.0f, -690.0f);
        int cells = s.Cells.Length;
        Check(first.CellNodes.Count == cells, "셀마다 블록이 하나씩 있다");
        Check(first.ObjectCount >= cells * 0.5, $"블록의 절반 이상이 건물이다 (블록 {cells}, 건물 {first.ObjectCount})");
        Check(first.ObjectCount < cells, $"나머지는 공원이거나 목표 건물이다 (블록 {cells}, 건물 {first.ObjectCount})");
        Check(first.ObjectCount == second.ObjectCount, "같은 스테이지는 늘 같게 꾸며진다");
        first.Free();
        second.Free();
    }

    private void ModelsLoad()
    {
        int loaded = 0;
        int total = 0;
        foreach (string[] group in new[] { ModelLibrary.RoundTrees, ModelLibrary.PointedTrees, ModelLibrary.Bushes, ModelLibrary.Flowers, ModelLibrary.Rocks, ModelLibrary.Parasols })
        {
            foreach (string name in group)
            {
                total++;
                Model m = ModelLibrary.Get(name);
                if (m == null)
                {
                    GD.PrintErr("  읽지 못한 모델: " + name);
                    continue;
                }
                float top = 0.0f;
                foreach (Vector3 p in m.Points) top = Math.Max(top, p.Y);
                if (m.Points.Length % 3 != 0 || m.Points.Length != m.Colors.Length || !Mathf.IsEqualApprox(top, 1.0f))
                {
                    GD.PrintErr("  모양이 이상한 모델: " + name);
                    continue;
                }
                loaded++;
            }
        }
        Check(loaded == total, $"가져온 모델을 모두 읽는다 ({loaded}/{total})");
    }

    /// 선처럼 삐져나온 가지의 수. 길이가 40 넘는 두 변이 3도 안쪽으로 접혀 있으면 가지로 본다.
    private static int Spikes(StageData stage)
    {
        int n = 0;
        float narrow = Mathf.DegToRad(3.0f);
        foreach (StageCell c in stage.Cells)
        {
            Vector2[] pts = c.Points;
            for (int i = 0; i < pts.Length; i++)
            {
                Vector2 a = pts[(i + pts.Length - 1) % pts.Length] - pts[i];
                Vector2 b = pts[(i + 1) % pts.Length] - pts[i];
                if (a.Length() > 40.0f && b.Length() > 40.0f && Math.Abs(a.AngleTo(b)) < narrow) n++;
            }
        }
        return n;
    }

    private void StageListIsValid()
    {
        GDict data = Balance.Load("res://assets/stages/stages.json");
        Check(data.Count > 0 && data["cities"].AsGodotArray().Count >= 1, "스테이지 차례 파일을 읽는다");
        int ready = 0;
        foreach (Variant cv in data["cities"].AsGodotArray())
        {
            foreach (Variant sv in cv.AsGodotDictionary()["stages"].AsGodotArray())
            {
                GDict entry = sv.AsGodotDictionary();
                if (!entry["ready"].AsBool()) continue;
                ready++;
                string id = entry["id"].AsString();
                string dir = $"res://assets/stages/{id}/";
                Check(FileAccess.FileExists(dir + "map.json") && FileAccess.FileExists(dir + "design.json"), $"만들어졌다고 한 스테이지는 파일이 있다 ({id})");
                StageData stage = StageData.LoadFile(dir + "map.json");
                if (stage == null) continue;
                int goals = 0;
                int solid = 0;
                foreach (StageCell c in stage.Cells)
                {
                    if (c.Landmark) goals++;
                    if (c.Solid) solid++;
                }
                Check(goals == 1 && stage.Cells.Length >= 40, $"스테이지에 목표 건물이 하나 있고 셀이 넉넉하다 ({id})");
                // 보호하는 시설은 없다. 모든 셀이 부서질 수 있다 (2026-11-25 사용자 결정)
                Check(solid == 0, $"깨지지 않는 셀이 없다 ({id}: {solid}개)");
                // 명소: 스테이지마다 이름과 그릴 줄 아는 모양이 있고, 지도의 자리가 판정과 맞는다
                GDict design = Balance.Load(dir + "design.json");
                GDict sight = design.ContainsKey("sight") ? design["sight"].AsGodotDictionary() : new GDict();
                string name = sight.ContainsKey("name") ? sight["name"].AsString() : "";
                string kind = sight.ContainsKey("kind") ? sight["kind"].AsString() : "";
                Check(name != "" && Array.IndexOf(BoardView.SightKinds, kind) >= 0, $"스테이지에 명소의 이름과 모양이 있다 ({id})");
                if (stage.Sight != null)
                {
                    int under = -1;
                    for (int ci = 0; ci < stage.Cells.Length; ci++)
                        if (Geometry2D.IsPointInPolygon(stage.Sight.At, stage.Cells[ci].Points)) under = ci;
                    if (stage.Sight.Target) Check(under >= 0 && stage.Cells[under].Landmark, $"목표인 명소는 목표 셀 위에 있다 ({id})");
                    if (stage.Sight.Solid) Check(under >= 0 && stage.Cells[under].Solid && !stage.Cells[under].Landmark, $"깨지지 않는 명소는 깨지지 않는 셀 위에 있다 ({id})");
                }
                int spikes = Spikes(stage);
                Check(spikes == 0, $"셀 옆으로 선처럼 삐져나온 가지가 없다 ({id}: {spikes}개)");
            }
        }
        Check(ready >= 1, "플레이할 수 있는 스테이지가 하나 이상 있다");
    }

    private void SightShapesBuild()
    {
        StageData s = StageData.LoadFile(Jamsil);
        if (s == null) return;
        foreach (string kind in BoardView.SightKinds)
        {
            var view = new BoardView();
            view.Build(s, 760.0f, -690.0f, new GDict { { "sight", new GDict { { "name", kind }, { "kind", kind }, { "color", "E8E2D4" } } } });
            Check(view.HasSight && view.SightTopHeight > 20.0f, $"명소 모양 {kind} 이 선다 (높이 {(int)view.SightTopHeight})");
            view.Free();
        }
        var plain = new BoardView();
        plain.Build(s, 760.0f, -690.0f);
        Check(!plain.HasSight, "명소가 없는 판은 전처럼 그린다");
        plain.Free();
    }

    private void PressureBuildsOverTime()
    {
        GDict cfg = NoGravity();
        cfg["time_speed_every"] = 10.0;
        cfg["time_speed_max_tiers"] = 2;
        cfg["drop_interval_start"] = 4.0;
        cfg["drop_interval_end"] = 1.0;
        cfg["drop_ramp_seconds"] = 20.0;
        cfg["rush_after"] = 30.0;
        cfg["rush_drop_interval"] = 0.5;
        var sim = new Sim(StageOf(Square(100, 1800, 100, 4)), cfg);
        double slow = sim.ball_speed();
        bool spedUp = false;
        bool rushed = false;
        int dropsEarly = 0;
        int dropsLate = 0;
        int steps = (int)(45.0 / Sim.Step);
        for (int i = 0; i < steps; i++)
        {
            sim.set_paddle(sim.ball_pos.X);
            sim.step();
            foreach (Variant ev in sim.take_events())
            {
                string type = ev.AsGodotDictionary()["type"].AsString();
                if (type == "speed_up") spedUp = true;
                if (type == "rush") rushed = true;
                if (type != "item_spawn") continue;
                if (sim.elapsed < 10.0) dropsEarly++;
                else if (sim.elapsed >= 35.0) dropsLate++;
            }
        }
        Check(sim.speed_tier == 2 && sim.ball_speed() > slow, $"시간이 흐르면 공이 빨라지고, 정해진 단계에서 멈춘다 (단계 {sim.speed_tier})");
        Check(spedUp, "빨라질 때 사건이 생긴다");
        Check(dropsEarly >= 1, $"처음에도 하늘에서 아이템이 떨어진다 (처음 10초에 {dropsEarly}개)");
        Check(sim.rush && rushed, "한참 지나면 몰아치는 단계에 들어간다");
        Check(dropsLate > dropsEarly * 3, $"몰아치는 단계에서는 아이템이 훨씬 자주 떨어진다 (처음 10초 {dropsEarly}개, 끝 10초 {dropsLate}개)");
    }

    private void NarrowItemHurts()
    {
        var sim = new Sim(Stage(), NoGravity());
        double normal = sim.paddle_width();
        int before = sim.score;
        sim._apply_item("narrow");
        Check(sim.paddle_width() < normal, "좁은 패들을 받으면 패들이 좁아진다");
        sim._apply_item("wide");
        Check(sim.paddle_width() > normal, "넓은 패들을 받으면 좁아진 것이 풀리고 넓어진다");
        sim._apply_item("narrow");
        Run(sim, Cfg(sim, "narrow_seconds") + 0.1);
        Check(Mathf.IsEqualApprox(sim.paddle_width(), normal), "시간이 지나면 원래대로 돌아온다");
        Check(sim.score == before, "나쁜 아이템은 점수를 주지 않는다");
    }

    /// 공을 늘 받아 내는 패들로 잠실을 돌린다. 패들은 조금씩 흔들린다.
    private static Sim Play(double seconds)
    {
        var sim = new Sim(StageData.LoadFile(Jamsil), Balance.Load(), Balance.Load("res://assets/stages/seoul/jamsil/design.json"));
        int steps = (int)(seconds / Sim.Step);
        for (int i = 0; i < steps; i++)
        {
            double target = sim.paddle_x;
            float lowest = float.PositiveInfinity;
            foreach (SimBall b in sim.BallList)
            {
                if (b.state != Sim.Flying || b.vel.Y >= 0.0f || b.pos.Y >= lowest) continue;
                lowest = b.pos.Y;
                target = b.pos.X;
            }
            foreach (Variant v in sim.items)
            {
                GDict it = v.AsGodotDictionary();
                if (lowest > 400.0f && it["type"].AsString() != "narrow") target = it["pos"].AsVector2().X;
            }
            sim.set_paddle(target + Math.Sin(i * 0.013) * 90.0);
            sim.step();
        }
        return sim;
    }

    private void SimIsDeterministic()
    {
        Sim a = Play(20.0);
        Sim b = Play(20.0);
        Check(a.ball_pos == b.ball_pos && a.score == b.score && a.destroyed == b.destroyed && a.BallList.Count == b.BallList.Count, "같은 입력이면 같은 결과가 나온다");
    }

    /// 공을 늘 받아 내는 패들로 잠실을 2분 돌려 본다. 판이 굴러가는지 보는 것이지 밸런스를 보는 것이 아니다.
    private void JamsilPlays()
    {
        Sim sim = Play(120.0);
        bool sane = true;
        foreach (SimBall ball in sim.BallList)
        {
            Vector2 p = ball.pos;
            if (float.IsNaN(p.X) || float.IsNaN(p.Y) || p.X < 0.0f || p.X > sim.stage.Width || p.Y > sim.stage.Height) sane = false;
        }
        Check(sane, "공이 판 밖으로 나가거나 위치가 깨지지 않는다");
        Check(sim.destroyed >= 10, $"2분 동안 벽돌이 10개 이상 부서진다 (실제 {sim.destroyed})");
        GD.Print($"  잠실 자동 플레이 {(int)sim.elapsed}초: 부순 벽돌 {sim.destroyed}/{sim.breakable_count()}, 호수에 빠짐 {sim.falls}회, 남은 목숨 {sim.lives}, {sim.score}점{(sim.cleared ? ", 클리어" : "")}{(sim.over ? ", 게임 오버" : "")}");
    }
}
