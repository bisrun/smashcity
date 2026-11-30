using System;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Tests;

/// 판정의 테스트: 공, 패들, 셀, 아이템.
public partial class RunTests
{
    private void BallLaunchesAndBouncesOffWalls()
    {
        var sim = new Sim(Stage(), NoGravity());
        Check(sim.ball_state == Sim.Waiting, "처음에는 공이 패들 위에서 기다린다");
        Run(sim, Cfg(sim, "launch_delay") + 0.05);
        Check(sim.ball_state == Sim.Flying && sim.ball_vel.Y > 0.0f, "잠시 뒤 위로 발사된다");
        Place(sim, new Vector2(900, 500), new Vector2(1, 0.5f));
        Run(sim, 0.5);
        Check(sim.ball_vel.X < 0.0f && sim.ball_pos.X <= 1000.0 - sim.ball_radius + 0.01, "오른쪽 벽에서 튕긴다");
        Place(sim, new Vector2(500, 1900), new Vector2(0.2f, 1));
        Run(sim, 0.5);
        Check(sim.ball_vel.Y < 0.0f, "위쪽 벽에서 튕긴다");
        Check(Mathf.IsEqualApprox(sim.ball_vel.Length(), (float)Cfg(sim, "ball_speed")), "속도는 일정하다");
    }

    private void BallBreaksACell()
    {
        var sim = new Sim(StageOf(Square(400, 1000, 200, 2)), NoGravity());
        Place(sim, new Vector2(500, 900), new Vector2(0, 1));
        Run(sim, 0.3);
        Check(sim.cell_hp[0] == 1, $"맞으면 HP가 1 준다 (실제 {sim.cell_hp[0]})");
        Check(sim.ball_vel.Y < 0.0f, "맞은 뒤 되튄다");
        GArray events = sim.take_events();
        Check(Has(events, "hit") && !Has(events, "destroyed"), "맞았다는 사건만 생긴다");
        Place(sim, new Vector2(500, 900), new Vector2(0, 1));
        Run(sim, 0.3);
        Check(sim.cell_hp[0] == 0 && sim.destroyed == 1, "HP가 0이 되면 부서진다");
        Check(Happened(sim, "destroyed"), "부서졌다는 사건이 생긴다");
        Check(sim.score == 10 + 10 + 200, $"점수는 타격 10점씩과 파괴 100 x HP (실제 {sim.score})");
        Place(sim, new Vector2(500, 900), new Vector2(0, 1));
        Run(sim, 0.4);
        Check(sim.ball_pos.Y > 1100.0f, "부서진 자리는 공이 지나간다");
    }

    private void ForestLastsSeveralHits()
    {
        StageData One() => StageOf(Forest(400, 1000, 200), Square(100, 1700, 100, 2));
        var sim = new Sim(One(), NoGravity());
        int tough = (int)Cfg(sim, "forest_hp");
        Check(tough == 3 && sim.cell_hp[0] == tough, "건물이 없던 낮은 구획은 숲이고, 세 번 맞아야 부서진다");
        Check(sim.breakable_count() == 2, "숲도 부술 셀로 센다");
        for (int i = 0; i < tough - 1; i++)
        {
            Place(sim, new Vector2(500, 900), new Vector2(0, 1));
            Run(sim, 0.3);
        }
        Check(sim.cell_hp[0] == 1 && sim.destroyed == 0, $"마지막 한 번 전까지는 서 있다 (남은 HP {sim.cell_hp[0]})");
        Check(sim.ball_vel.Y < 0.0f, "공은 숲에서 튕겨 나온다");
        Place(sim, new Vector2(500, 900), new Vector2(0, 1));
        Run(sim, 0.3);
        Check(sim.cell_hp[0] == 0 && sim.destroyed == 1, "마지막 한 번에 부서진다");
        var mixed = new Sim(StageOf(Forest(400, 1000, 60), Forest(700, 1000, 90), Forest(400, 1300, 200), Square(100, 1700, 100, 2)), NoGravity());
        Check(mixed.cell_hp[0] == 1 && mixed.cell_hp[1] == 2 && mixed.cell_hp[2] == 3, "숲은 넓을수록 오래 버틴다: 작은 쉼터 1, 보통 숲 2, 큰 숲 3");
        var fire = new Sim(One(), NoGravity()) { fire_left = 5.0 };
        Place(fire, new Vector2(500, 900), new Vector2(0, 1));
        Run(fire, 0.3);
        Check(fire.cell_hp[0] == 0 && fire.ball_vel.Y > 0.0f, "불공은 숲을 한 번에 태우고 지나간다");
        var hot = new Sim(One(), NoGravity());
        Place(hot, new Vector2(500, 900), new Vector2(0, 1));
        hot.BallList[0].combo = (int)Cfg(hot, "fever_combo");
        Run(hot, 0.3);
        Check(hot.cell_hp[0] == 0 && hot.ball_vel.Y < 0.0f, "달아오른 공은 숲을 한 번에 태우고 튕겨 나온다");
        var heavy = new Sim(One(), NoGravity()) { wreck_left = 5.0 };
        Place(heavy, new Vector2(500, 900), new Vector2(0, 1));
        Run(heavy, 0.3);
        Check(heavy.cell_hp[0] == tough - 2, "레킹볼은 숲을 두 칸 깎는다");
    }

    /// 깨지지 않는 셀. 지금의 스테이지에는 없지만 규칙은 남아 있다.
    private void SolidCellNeverBreaks()
    {
        GDict shrine = Square(400, 1000, 200, 2);
        shrine["s"] = 1;
        var sim = new Sim(StageOf(shrine, Square(100, 1700, 100, 2)), NoGravity());
        Check(sim.cell_solid[0] == 1 && sim.breakable_count() == 1, "깨지지 않는 셀은 부술 셀로 세지 않는다");
        for (int i = 0; i < 4; i++)
        {
            Place(sim, new Vector2(500, 900), new Vector2(0, 1));
            Run(sim, 0.3);
        }
        Check(sim.cell_hp[0] == 2 && sim.destroyed == 0, "여러 번 맞아도 그대로다");
        Check(sim.ball_vel.Y < 0.0f, "공은 튕겨 나온다");
        sim.fire_left = 5.0;
        Place(sim, new Vector2(500, 900), new Vector2(0, 1));
        Run(sim, 0.3);
        Check(sim.cell_hp[0] == 2, "불공도 부수지 못한다");
    }

    private void StageBalanceOverridesDefaults()
    {
        GDict baseCfg = NoGravity();
        GDict cfg = Balance.Merged(baseCfg, new GDict { { "balance", new GDict { { "ball_speed", 1300 }, { "cell_hp_bonus", 1 }, { "landmark_hp", 20 } } } });
        Check(cfg["ball_speed"].AsInt32() == 1300 && baseCfg["ball_speed"].AsInt32() != 1300, "스테이지 값이 기본 값을 덮어쓰고, 기본 값은 그대로다");
        Check(Balance.Merged(baseCfg, new GDict())["ball_speed"].AsDouble() == baseCfg["ball_speed"].AsDouble(), "스테이지 값이 없으면 기본 값 그대로다");
        var sim = new Sim(StageOf(Square(400, 1000, 200, 2), Square(100, 1700, 100, 1, 1)), cfg);
        Check(sim.cell_hp[0] == 3, "건물 HP에 스테이지의 덧값이 붙는다");
        Check(sim.cell_hp[1] == 20, "목표 건물의 HP는 스테이지 값을 따른다");
    }

    private void ShieldSavesOneBall()
    {
        var sim = new Sim(StageOf(Square(100, 1700, 100, 2)), NoGravity());
        sim._apply_item("shield");
        sim._apply_item("shield");
        Check(sim.shield == 1, "방어막은 한 번에 하나만 가진다");
        int lives = sim.lives;
        sim.set_paddle(100.0);
        var above = new Vector2(800, (float)Cfg(sim, "paddle_y") + 200.0f);
        Place(sim, above, new Vector2(0, -1));
        Run(sim, 0.6);
        Check(sim.shield == 0 && sim.lives == lives && sim.ball_vel.Y > 0.0f, "놓친 공을 방어막이 한 번 받아 올려 보낸다");
        Check(Happened(sim, "shield_used"), "방어막이 쓰이면 사건이 생긴다");
        Place(sim, above, new Vector2(0, -1));
        Run(sim, 0.6);
        Check(sim.lives == lives - 1, "방어막이 없으면 목숨을 잃는다");
    }

    private void WreckingBallHitsTwiceAsHard()
    {
        var sim = new Sim(StageOf(Square(400, 1000, 200, 4), Square(100, 1700, 100, 2)), NoGravity());
        sim._apply_item("wreck");
        Place(sim, new Vector2(500, 900), new Vector2(0, 1));
        Run(sim, 0.3);
        Check(sim.cell_hp[0] == 2, $"레킹볼은 한 번에 두 칸을 깎는다 (남은 HP {sim.cell_hp[0]})");
        Run(sim, Cfg(sim, "wreck_seconds") + 0.1);
        Check(sim.wreck_left == 0.0, "레킹볼은 시간이 지나면 끝난다");
    }

    private void PaddleSendsBallUp()
    {
        var sim = new Sim(Stage(), NoGravity());
        sim.set_paddle(500);
        Place(sim, new Vector2(500, -400), new Vector2(0, -1));
        sim.combo = 3;
        Run(sim, 0.4);
        Check(sim.ball_vel.Y > 0.0f && Math.Abs(sim.ball_vel.X) < 1.0f, "패들 가운데에 맞으면 곧게 올라간다");
        Check(sim.combo == 0, "패들에 닿으면 콤보가 끊긴다");
        Place(sim, new Vector2(600, -400), new Vector2(0, -1));
        Run(sim, 0.4);
        Check(sim.ball_vel.Y > 0.0f && sim.ball_vel.X > 100.0f, "패들 오른쪽에 맞으면 오른쪽으로 눕는다");
    }

    private void MissedBallCostsALife()
    {
        var sim = new Sim(Stage(), NoGravity());
        int start = sim.lives;
        Check(start == (int)Cfg(sim, "lives") && start >= 1, "밸런스 값만큼의 공으로 시작한다");
        sim.set_paddle(200);
        Place(sim, new Vector2(800, -400), new Vector2(0, -1));
        Run(sim, 0.6);
        Check(sim.lives == start - 1 && sim.ball_state == Sim.Waiting, "패들 뒤로 넘어가면 공 하나를 잃는다");
        Check(Happened(sim, "lost"), "잃었다는 사건이 생긴다");
        Run(sim, Cfg(sim, "respawn_delay") + 0.05);
        Check(sim.ball_state == Sim.Flying && sim.ball_vel.Y > 0.0f, "공이 남아 있으면 패들에서 다시 발사된다");
        for (int i = 0; i < start - 1; i++)
        {
            sim.set_paddle(200);
            Place(sim, new Vector2(800, -400), new Vector2(0, -1));
            Run(sim, 0.6);
            Run(sim, Cfg(sim, "respawn_delay") + 0.05);
        }
        Check(sim.lives == 0 && sim.over, "공을 다 잃으면 판이 끝난다");
        Check(Happened(sim, "over"), "끝났다는 사건이 생긴다");
        double before = sim.elapsed;
        Run(sim, 0.5);
        Check(sim.elapsed == before, "끝난 뒤에는 판정이 멈춘다");
    }

    private static GDict LakeStage() => new()
    {
        { "lake", new GArray { new GDict { { "p", new GArray { 200, 800, 800, 800, 800, 1200, 200, 1200 } }, { "h", new GArray() } } } },
        { "corridors", new GArray { new GDict { { "p", new GArray { 450, 0, 550, 0, 550, 2000, 450, 2000 } }, { "h", new GArray() } } } },
    };

    /// 공을 호수에 빠뜨리고 튀어 오를 때까지 돌린다.
    private static void SinkAndEmerge(Sim sim, Vector2 at)
    {
        SimBall b = sim.BallList[0];
        b.grace = 0.0;
        b.skipping = false;
        b.pos = at;
        b.vel = new Vector2(0, 1) * (float)sim.ball_speed();
        sim.step();
        for (int waited = 0; sim.BallList[0].state == Sim.Sunk && waited < 1000; waited++) sim.step();
    }
}
