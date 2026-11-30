using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Godot;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Tools;

/// 스테이지의 난이도를 봇으로 잰다. 화면 없이 돈다.
///
/// 실행: godot --headless --path . -s tools/difficulty/Measure.cs -- [판 수] [스테이지 id ...]
///   스테이지를 적지 않으면 stages.json 의 ready 스테이지를 모두 잰다. 결과는 한 줄에 스테이지 하나씩 JSON 으로 찍는다.
///
/// 봇은 사람처럼 모자라게 만든 세 가지다(docs/07_stage_leveling.md). 공이 떨어질 자리를 내다보고 패들을 옮기지만,
/// 보고 나서 움직이기까지 시간이 걸리고(React), 겨냥이 빗나가고(Aim), 패들을 옮기는 빠르기에 한계가 있다(Speed).
public partial class Measure : SceneTree
{
    private readonly record struct Bot(string Name, double React, double Aim, double Speed);

    private static readonly Bot[] Bots =
    {
        new("novice", 0.30, 80.0, 1000.0),
        new("average", 0.18, 45.0, 1600.0),
        new("expert", 0.08, 15.0, 2600.0),
    };

    /// 이 시간 안에 못 끝내면 실패로 친다 (초)
    private const double TimeLimit = 420.0;

    public override void _Initialize()
    {
        int runs = 8;
        var ids = new List<string>();
        foreach (string a in OS.GetCmdlineUserArgs())
        {
            if (int.TryParse(a, out int n)) runs = n;
            else ids.Add(a);
        }
        if (ids.Count == 0)
        {
            foreach (Variant city in Balance.Load("res://assets/stages/stages.json")["cities"].AsGodotArray())
                foreach (Variant s in city.AsGodotDictionary()["stages"].AsGodotArray())
                    if (s.AsGodotDictionary()["ready"].AsBool()) ids.Add(s.AsGodotDictionary()["id"].AsString());
        }
        GDict baseCfg = Balance.Load();
        foreach (string id in ids)
        {
            string dir = $"res://assets/stages/{id}/";
            StageData stage = StageData.LoadFile(dir + "map.json");
            if (stage == null) continue;
            GDict design = FileAccess.FileExists(dir + "design.json") ? Balance.Load(dir + "design.json") : new GDict();
            // 찍는 차례는 GDScript 판과 같게 이름순이다
            var line = new StringBuilder("{");
            line.Append(Row("average", stage, baseCfg, design, Bots[1], runs)).Append(',');
            line.Append(Row("expert", stage, baseCfg, design, Bots[2], runs)).Append(',');
            line.Append($"\"id\":\"{id}\",");
            line.Append(Row("novice", stage, baseCfg, design, Bots[0], runs)).Append(',');
            line.Append($"\"runs\":{runs}}}");
            GD.Print(line.ToString());
        }
    }

    /// 첫 프레임에 끝낸다. _Initialize 안에서 바로 끝내면 엔진이 정리 도중에 비정상 종료한다.
    public override bool _Process(double delta) => true;

    private static string Row(string name, StageData stage, GDict baseCfg, GDict design, Bot bot, int runs)
    {
        var (clear, time, lost, broken) = Run(stage, baseCfg, design, bot, runs);
        return string.Format(CultureInfo.InvariantCulture, "\"{0}\":{{\"broken\":{1:0.0#},\"clear\":{2:0.0#},\"lost\":{3:0.0#},\"time\":{4:0.0}}}", name, broken, clear, lost, time);
    }

    private static (double clear, double time, double lost, double broken) Run(StageData stage, GDict baseCfg, GDict design, Bot bot, int runs)
    {
        int clears = 0;
        double timeSum = 0.0;
        int lostSum = 0;
        double brokenSum = 0.0;
        for (int r = 0; r < runs; r++)
        {
            GDict cfg = Balance.Merged(baseCfg, design);
            cfg["seed"] = 1000 + r * 7919;
            var sim = new Sim(stage, cfg, design) { record_events = false };
            int startLives = sim.lives;
            var rng = new RandomNumberGenerator { Seed = (ulong)(77 + r * 104729) };
            double paddleY = cfg["paddle_y"].AsDouble();
            double target = sim.paddle_x;
            double seenIn = 0.0;
            double x = sim.paddle_x;
            while (!sim.cleared && !sim.over && sim.elapsed < TimeLimit)
            {
                seenIn -= Sim.Step;
                if (seenIn <= 0.0)
                {
                    seenIn = bot.React;
                    target = AimAt(sim, paddleY) + rng.Randfn(0.0f, (float)bot.Aim);
                }
                x = MoveToward(x, target, bot.Speed * Sim.Step);
                sim.set_paddle(x);
                sim.step();
            }
            if (sim.cleared)
            {
                clears++;
                timeSum += sim.elapsed;
            }
            lostSum += Math.Max(0, startLives - sim.lives);
            brokenSum += sim.destroyed / Math.Max(1.0, sim.breakable_count());
        }
        return (Snap((double)clears / runs, 0.01), Snap(timeSum / Math.Max(1.0, clears), 1.0), Snap((double)lostSum / runs, 0.01), Snap(brokenSum / runs, 0.01));
    }

    /// 봇이 가려는 자리. 내려오는 공 가운데 패들에 가장 먼저 닿을 공이 떨어질 곳이다. 도중에 건물에 튕기는 것은 내다보지 못한다.
    private static double AimAt(Sim sim, double paddleY)
    {
        double bestT = double.PositiveInfinity;
        double bestX = sim.paddle_x;
        foreach (SimBall b in sim.BallList)
        {
            if (b.state != Sim.Flying) continue;
            if (b.vel.Y >= 0.0f)
            {
                if (double.IsPositiveInfinity(bestT)) bestX = b.pos.X;
                continue;
            }
            double t = (b.pos.Y - paddleY) / -b.vel.Y;
            if (t >= bestT) continue;
            bestT = t;
            double land = b.pos.X + b.vel.X * t;
            // 옆 벽에 튕기는 것은 내다본다
            double w = sim.Width;
            land = Mathf.PosMod(land, w * 2.0);
            bestX = land <= w ? land : w * 2.0 - land;
        }
        // 공이 멀리 있으면 좋은 아이템을 받으러 간다
        if (bestT > 1.2)
        {
            foreach (Variant v in sim.items)
            {
                GDict it = v.AsGodotDictionary();
                Vector2 pos = it["pos"].AsVector2();
                if (it["type"].AsString() != Sim.ItemNarrow && pos.Y < 500.0f) return pos.X;
            }
        }
        return bestX;
    }

    private static double MoveToward(double from, double to, double delta) =>
        Math.Abs(to - from) <= delta ? to : from + Math.Sign(to - from) * delta;

    private static double Snap(double value, double step) => Math.Floor(value / step + 0.5) * step;
}
