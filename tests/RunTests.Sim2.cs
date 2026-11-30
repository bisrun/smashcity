using System;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Tests;

/// 판정의 테스트: 호수, 덤 공, 아이템.
public partial class RunTests
{
    private void WaterSplitsBallInTwo()
    {
        var sim = new Sim(Stage(LakeStage()), NoGravity());
        int start = sim.lives;
        Place(sim, new Vector2(300, 700), new Vector2(0, 1));
        sim.combo = 4;
        Run(sim, 0.2);
        Check(sim.ball_state == Sim.Sunk && sim.falls == 1, "호수에 들어가면 가라앉는다");
        Check(sim.lives == start && sim.combo == 0, "공은 잃지 않지만 콤보는 끊긴다");
        Vector2 sunkAt = sim.ball_pos;
        GArray seen = sim.take_events();
        for (int waited = 0; sim.ball_state == Sim.Sunk && waited < 1000; waited++) sim.step();
        seen.AddRange(sim.take_events());
        Check(Has(seen, "splash") && Has(seen, "emerge"), "빠질 때와 나올 때 사건이 생긴다");
        Check(sim.BallList.Count == 2, $"공 하나가 빠지면 둘이 나온다 (실제 {sim.BallList.Count})");
        Check(!sim.BallList[0].temporary && sim.BallList[1].temporary, "원래 공은 그대로이고 새로 나온 공이 덤 공이다");
        Check(sim.BallList[1].bounces_left == (int)Cfg(sim, "lake_extra_bounces"), "덤 공은 정해진 횟수만큼 튕길 수 있다");
        Check(sim.ball_pos.DistanceTo(sunkAt) < 60.0f, "빠진 자리에서 나온다");
        var center = new Vector2(500, 1000);
        bool outward = true;
        foreach (SimBall b in sim.BallList)
            if (b.vel.Dot(b.pos - center) <= 0.0f) outward = false;
        Check(outward, "두 공 모두 호수 가운데에서 먼 쪽으로 나간다");
        Check(sim.BallList[0].vel.AngleTo(sim.BallList[1].vel) != 0.0f, "두 공은 서로 다른 방향으로 간다");
        Run(sim, 0.35);
        Check(sim.falls == 1, "나온 공은 곧바로 다시 빠지지 않는다");
    }

    private void ExtraBallFadesAfterBounces()
    {
        GDict cfg = NoGravity();
        var sim = new Sim(Stage(LakeStage()), cfg);
        Place(sim, new Vector2(500, 400), new Vector2(0, 1));
        SinkAndEmerge(sim, new Vector2(300, 900));
        SimBall extra = sim.BallList[1];
        int limit = cfg["lake_extra_bounces"].AsInt32();
        // 덤 공을 좌우 벽 사이에서 튕긴다
        extra.pos = new Vector2(500, 300);
        extra.vel = new Vector2(1, 0.3f).Normalized() * (float)sim.ball_speed();
        extra.grace = 99.0;
        bool faded = false;
        int most = 0;
        for (int i = 0; i < 4000; i++)
        {
            SimBall main = sim.BallList[0];
            main.pos = new Vector2(500, 1700);
            main.vel = Vector2.Zero;
            main.state = Sim.Waiting;
            main.wait = 99.0;
            extra.pos.Y = Math.Clamp(extra.pos.Y, 100.0f, 600.0f);
            sim.step();
            most = Math.Max(most, limit - extra.bounces_left);
            bool alive = false;
            foreach (SimBall b in sim.BallList)
                if (b == extra) alive = true;
            if (alive) continue;
            faded = true;
            break;
        }
        Check(faded && most >= limit - 1, $"덤 공은 정해진 횟수만큼 튕기면 사라진다 (튕긴 횟수 {most})");
        Check(Happened(sim, "ball_faded"), "사라질 때 사건이 생긴다");
        Check(sim.BallList.Count == 1 && !sim.BallList[0].temporary, "원래 공은 남는다");
    }

    private void ExtraBallSplitsToo()
    {
        var sim = new Sim(Stage(LakeStage()), NoGravity());
        Place(sim, new Vector2(500, 400), new Vector2(0, 1));
        SinkAndEmerge(sim, new Vector2(300, 900));
        Check(sim.BallList.Count == 2, "한 번 빠져 공이 둘이 됐다");
        SimBall extra = sim.BallList[1];
        sim.BallList[0].state = Sim.Waiting;
        sim.BallList[0].wait = 99.0;
        extra.grace = 0.0;
        extra.skipping = false;
        extra.pos = new Vector2(700, 1000);
        extra.vel = new Vector2(0, 1) * (float)sim.ball_speed();
        sim.step();
        for (int waited = 0; extra.state == Sim.Sunk && waited < 1000; waited++) sim.step();
        Check(sim.BallList.Count == 3, $"덤 공이 빠져도 둘이 되어 나온다 (실제 {sim.BallList.Count})");
        Check(sim.BallList[2].temporary, "거기서 나온 공도 덤 공이다");
        var bridge = new Sim(Stage(LakeStage()), NoGravity());
        Place(bridge, new Vector2(500, 700), new Vector2(0, 1));
        Run(bridge, 0.7);
        Check(bridge.falls == 0 && bridge.ball_pos.Y > 1200.0f, "호수 위를 지나는 통로로는 건넌다");
    }

    private void SoundsAreBuilt()
    {
        GDict sounds = Sfx.BuildAll();
        int empty = 0;
        foreach (Variant name in sounds.Keys)
            if (sounds[name].As<AudioStreamWav>().Data.Length < 400) empty++;
        Check(sounds.Count >= 12 && empty == 0, $"효과음을 모두 만든다 ({sounds.Count}개)");
        foreach (string needed in new[] { "hit", "pop", "paddle", "splash", "item", "miss", "clear" })
            Check(sounds.ContainsKey(needed), $"{needed} 소리가 있다");
    }

    private void LandmarkClearsStage()
    {
        GDict cfg = NoGravity();
        cfg["landmark_hp"] = 1;
        var sim = new Sim(StageOf(Square(400, 1000, 200, 4, 1), Square(100, 1500, 100, 1)), cfg);
        Place(sim, new Vector2(500, 900), new Vector2(0, 1));
        Run(sim, 0.3);
        Check(sim.cleared, "목표 건물이 부서지면 클리어다");
        Check(Happened(sim, "cleared"), "클리어 사건이 생긴다");
        double before = sim.elapsed;
        Run(sim, 0.5);
        Check(sim.elapsed == before, "클리어 뒤에는 판정이 멈춘다");
    }

    /// 아이템 하나가 든 셀 하나짜리 판.
    private static Sim ItemStage(string type)
    {
        GDict cfg = NoGravity();
        cfg["finale_cells"] = -1; // 마무리 단계의 번개가 끼어들지 않게 한다
        var design = new GDict { { "items", new GArray { new GDict { { "at", new GArray { 500, 1100 } }, { "type", type } } } } };
        return new Sim(StageOf(Square(400, 1000, 200, 1)), cfg, design);
    }

    /// 셀을 부숴 아이템을 떨어뜨리고, 패들을 x 에 두어 받거나 놓친다.
    private static void DropItem(Sim sim, double paddleX)
    {
        Place(sim, new Vector2(500, 900), new Vector2(0, 1));
        Run(sim, 0.2);
        for (int i = 0; i < 2000 && sim.items.Count > 0; i++)
        {
            sim.set_paddle(paddleX);
            sim.step();
        }
    }

    private static GDict Item(Sim sim, int index) => sim.items[index].AsGodotDictionary();

    private void ItemDropsAndIsCaught()
    {
        Sim sim = ItemStage("wide");
        Check(sim.item_in_cell(0) == "wide", "기획 파일의 자리에 있는 셀에 아이템이 들어간다");
        Place(sim, new Vector2(500, 900), new Vector2(0, 1));
        Run(sim, 0.2);
        Check(sim.items.Count == 1 && Item(sim, 0)["type"].AsString() == "wide", "셀이 부서지면 아이템이 나온다");
        Check(Happened(sim, "item_spawn"), "아이템이 나왔다는 사건이 생긴다");
        float y0 = Item(sim, 0)["pos"].AsVector2().Y;
        Run(sim, 0.5);
        Check(Item(sim, 0)["pos"].AsVector2().Y < y0, "아이템은 패들 쪽으로 내려온다");
        int before = sim.score;
        for (int i = 0; i < 2000 && sim.items.Count > 0; i++)
        {
            sim.set_paddle(500);
            sim.step();
        }
        Check(sim.items.Count == 0 && sim.wide_left > 0.0, "패들로 받으면 발동한다");
        Check(sim.score >= before + (int)Cfg(sim, "score_item"), "받으면 점수를 얻는다");
        Sim missed = ItemStage("wide");
        DropItem(missed, 900);
        Check(missed.items.Count == 0 && missed.wide_left == 0.0, "놓친 아이템은 사라지고 발동하지 않는다");
    }
}
