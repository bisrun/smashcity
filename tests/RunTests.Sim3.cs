using System;
using System.Collections.Generic;
using Godot;
using SmashCity.Render;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Tests;

/// 판정의 테스트: 멀티볼, 불공, 피버, 벽, 번개.
public partial class RunTests
{
    private void Multiball()
    {
        var sim = new Sim(Stage(), NoGravity());
        Place(sim, new Vector2(500, 600), new Vector2(0, 1));
        sim._apply_item("multi");
        Check(sim.BallList.Count == 3, $"멀티볼을 받으면 공이 셋이 된다 (실제 {sim.BallList.Count})");
        var dirs = new HashSet<double>();
        foreach (SimBall b in sim.BallList) dirs.Add(Math.Round(b.vel.Angle(), 2));
        Check(dirs.Count == 3, "세 공은 서로 다른 방향으로 간다");
        sim._apply_item("multi");
        Check(sim.BallList.Count == 9, $"한 번 더 받으면 공마다 다시 갈라진다 (실제 {sim.BallList.Count})");
        sim._apply_item("multi");
        Check(sim.BallList.Count == (int)Cfg(sim, "max_balls"), $"공의 수는 한도를 넘지 않는다 (실제 {sim.BallList.Count})");
    }

    private void WideFireLife()
    {
        Sim wide = ItemStage("wide");
        double normal = wide.paddle_width();
        DropItem(wide, 500);
        Check(wide.paddle_width() > normal, "넓은 패들을 받으면 패들이 넓어진다");
        Run(wide, Cfg(wide, "wide_seconds") + 0.1);
        Check(Mathf.IsEqualApprox(wide.paddle_width(), normal), "시간이 지나면 원래대로 돌아온다");
        Sim life = ItemStage("life");
        int start = life.lives;
        DropItem(life, 500);
        Check(life.lives == start + 1, "공 +1을 받으면 남은 공이 하나 는다");
        var fire = new Sim(StageOf(Square(400, 1000, 200, 3), Square(400, 1300, 200, 4)), NoGravity()) { fire_left = 5.0 };
        Place(fire, new Vector2(500, 900), new Vector2(0, 1));
        Run(fire, 0.7);
        Check(fire.destroyed == 2, $"불공은 HP와 상관없이 셀을 부수며 지나간다 (부순 수 {fire.destroyed})");
        Check(fire.ball_vel.Y > 0.0f || fire.ball_pos.Y > 1500.0f, "불공은 셀에 튕기지 않는다");
        var boss = new Sim(StageOf(Square(400, 1000, 200, 4, 1)), NoGravity()) { fire_left = 5.0 };
        Place(boss, new Vector2(500, 900), new Vector2(0, 1));
        Run(boss, 0.3);
        Check(boss.cell_hp[0] == (int)Cfg(boss, "landmark_hp") - 1 && boss.ball_vel.Y < 0.0f, "목표 건물은 불공으로도 한 번에 못 부수고 튕긴다");
    }

    private void ExtraBallsDoNotCostALife()
    {
        var sim = new Sim(Stage(), NoGravity());
        Place(sim, new Vector2(500, 600), new Vector2(0, 1));
        sim._apply_item("multi");
        int start = sim.lives;
        sim.set_paddle(150);
        sim.BallList[0].pos = new Vector2(800, -500);
        sim.BallList[0].vel = new Vector2(0, -1) * (float)sim.ball_speed();
        Run(sim, 0.3);
        Check(sim.BallList.Count == 2 && sim.lives == start, "공이 남아 있으면 하나를 놓쳐도 목숨은 그대로다");
    }

    private void SpeedGrowsWithProgress()
    {
        var sim = new Sim(StageOf(Square(400, 1000, 200, 1), Square(100, 1700, 100, 1)), NoGravity());
        double slow = sim.ball_speed();
        Place(sim, new Vector2(500, 900), new Vector2(0, 1));
        Run(sim, 0.2);
        Check(sim.destroyed == 1 && sim.ball_speed() > slow, "셀을 부술수록 공이 빨라진다");
        Check(Mathf.IsEqualApprox(sim.ball_vel.Length(), (float)sim.ball_speed()), "공은 그 속도로 난다");
    }

    private void IdleBallIsPulledToACell()
    {
        GDict cfg = NoGravity();
        cfg["finale_cells"] = 0;
        var sim = new Sim(StageOf(Square(100, 1500, 100, 1)), cfg);
        Place(sim, new Vector2(800, 300), new Vector2(0, 1));
        Run(sim, 0.5);
        Check(Math.Abs(sim.ball_vel.X) < 1.0f, "방금 발사된 공은 곧게 간다");
        sim.BallList[0].idle = cfg["homing_after"].AsDouble() + 0.1;
        Run(sim, 0.5);
        Check(sim.ball_vel.X < -50.0f, "오래 아무것도 못 맞힌 공은 남은 셀 쪽으로 꺾인다");
        var down = new Sim(StageOf(Square(100, 1500, 100, 1)), cfg);
        Place(down, new Vector2(800, 1900), new Vector2(0, -1));
        down.BallList[0].idle = 99.0;
        Run(down, 0.5);
        Check(Math.Abs(down.ball_vel.X) < 1.0f, "내려오는 공은 건드리지 않는다");
    }

    private void FeverChainsToNeighbors()
    {
        StageData Row() => StageOf(Square(400, 1000, 200, 1), Square(610, 1000, 200, 2), Square(820, 1000, 100, 1), Square(100, 1700, 100, 1));
        var cool = new Sim(Row(), NoGravity());
        Place(cool, new Vector2(500, 900), new Vector2(0, 1));
        Run(cool, 0.2);
        Check(cool.destroyed == 1 && cool.cell_hp[1] == 2, "보통 때는 맞은 셀만 깎인다");
        var hot = new Sim(Row(), NoGravity());
        Place(hot, new Vector2(500, 900), new Vector2(0, 1));
        hot.combo = (int)Cfg(hot, "fever_combo");
        Run(hot, 0.2);
        Check(hot.cell_hp[0] == 0 && hot.cell_hp[1] == 1, $"달아오른 공이 부순 셀은 맞닿은 셀을 한 번 깎는다 (이웃 HP {hot.cell_hp[1]})");
        Check(hot.cell_hp[3] == 1, "떨어져 있는 셀은 그대로다");
        bool scored = false;
        foreach (Variant ev in hot.take_events())
        {
            GDict e = ev.AsGodotDictionary();
            if (e["type"].AsString() == "destroyed" && e["points"].AsInt32() > 0) scored = true;
        }
        Check(scored, "부서진 사건에 얻은 점수가 실린다");
    }

    private void WallBlocksButGapLetsThrough()
    {
        var design = new GDict
        {
            { "walls", new GArray { new GDict { { "around", new GArray { 500, 1100 } }, { "gap_toward", new GArray { 0, -1 } }, { "gap_width", 120 }, { "offset", 20 }, { "thickness", 12 } } } },
        };
        var sim = new Sim(StageOf(Square(300, 1000, 400, 3)), NoGravity(), design);
        // 판정이 만든 벽을 화면이 그대로 받아 그릴 수 있어야 한다
        var wallView = new BoardView();
        wallView.AddWalls(sim.walls, sim.gates);
        Check(wallView.GetChildCount() > 0, "판정의 벽을 화면이 받아 그린다");
        wallView.Free();
        Check(sim.walls.Count >= 4 && sim.gates.Count == 1, $"셀이 선 구획을 벽이 두르고 구멍이 하나 난다 (벽 조각 {sim.walls.Count})");
        Place(sim, new Vector2(350, 800), new Vector2(0, 1));
        Run(sim, 0.4);
        Check(sim.cell_hp[0] == 3 && sim.ball_vel.Y < 0.0f, "벽에 맞은 공은 튕겨 나오고 안쪽 셀은 멀쩡하다");
        var through = new Sim(StageOf(Square(300, 1000, 400, 3)), NoGravity(), design);
        Place(through, new Vector2(500, 800), new Vector2(0, 1));
        Run(through, 0.4);
        Check(through.cell_hp[0] == 2, "구멍으로 들어간 공은 안쪽 셀을 맞힌다");
    }

    private void BoltFinishesTheLastCells()
    {
        GDict cfg = NoGravity();
        cfg["finale_cells"] = 3;
        cfg["homing_after"] = 999.0;
        cfg["finale_turn_deg"] = 0.0;
        var sim = new Sim(StageOf(Square(400, 1000, 200, 1), Square(100, 1700, 100, 3), Square(800, 1700, 100, 2), Square(450, 1500, 100, 4, 1)), cfg);
        Check(!sim.finale && sim.items.Count == 0, "처음에는 번개가 없다");
        Place(sim, new Vector2(500, 900), new Vector2(0, 1));
        Run(sim, 0.2);
        Check(sim.finale && sim.items.Count == 1 && Item(sim, 0)["type"].AsString() == "bolt", "셀이 몇 개 안 남으면 번개가 내려온다");
        for (int i = 0; i < 3000 && sim.items.Count > 0; i++)
        {
            sim.set_paddle(900);
            sim.step();
        }
        Check(sim.items.Count == 0 && sim.destroyed == 1, "놓친 번개는 아무 일도 일으키지 않는다");
        Run(sim, cfg["bolt_retry"].AsDouble() + 0.1);
        Check(sim.items.Count == 1, "놓친 번개는 잠시 뒤 다시 내려온다");
        for (int i = 0; i < 3000 && sim.items.Count > 0; i++)
        {
            sim.set_paddle(Item(sim, 0)["pos"].AsVector2().X);
            sim.step();
        }
        GArray seen = sim.take_events();
        Check(Has(seen, "item_caught"), "번개를 받는다");
        Run(sim, 1.0);
        seen.AddRange(sim.take_events());
        Check(sim.destroyed == 4, $"받으면 남은 셀을 모두 내리친다 (부순 수 {sim.destroyed})");
        Check(sim.cleared, "목표 건물까지 내리쳐 판이 끝난다");
        int bolts = 0;
        foreach (Variant e in seen)
            if (e.AsGodotDictionary()["type"].AsString() == "bolt") bolts++;
        Check(bolts == 3, "내리칠 때마다 번개 사건이 생긴다");
    }
}
