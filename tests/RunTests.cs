using System;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Tests;

/// 화면 없이 도는 테스트 실행기.
///
/// 실행: godot --headless --path . -s tests/RunTests.cs
/// 실패가 하나라도 있으면 종료 코드 1로 끝난다.
/// 테스트를 더할 때는 메서드를 만들고 아래 목록에 넣는다. 테스트는 주제별로 파일을 나눴다.
///   RunTests.Stage.cs  스테이지 자료와 그리는 코드
///   RunTests.Sim.cs    판정: 공, 패들, 셀, 아이템
///   RunTests.Meta.cs   저장, 설정, 성장, 화면
public partial class RunTests : SceneTree
{
    private const string Jamsil = "res://assets/stages/seoul/jamsil/map.json";

    private int _failures;
    private int _checks;

    public override void _Initialize()
    {
        foreach (Action test in new Action[]
                 {
                     JamsilLoads, JamsilShapesAreValid, NearestRoadPoint, DisplayHeight, BoardViewBuilds,
                     BallLaunchesAndBouncesOffWalls, BallBreaksACell, ForestLastsSeveralHits, SolidCellNeverBreaks, StageBalanceOverridesDefaults,
                     ShieldSavesOneBall, WreckingBallHitsTwiceAsHard, PaddleSendsBallUp, MissedBallCostsALife, WaterSplitsBallInTwo,
                     ExtraBallFadesAfterBounces, ExtraBallSplitsToo, SoundsAreBuilt, LandmarkClearsStage, ItemDropsAndIsCaught, Multiball, WideFireLife,
                     ExtraBallsDoNotCostALife, SpeedGrowsWithProgress, IdleBallIsPulledToACell, FeverChainsToNeighbors, WallBlocksButGapLetsThrough,
                     BoltFinishesTheLastCells, PressureBuildsOverTime, NarrowItemHurts, ModelsLoad, SaveDataRanksScores, StageListIsValid, SimIsDeterministic, JamsilPlays,
                     SecretGestureOpensDevRoom, SettingsAreKept, AccountIsKept, ScreensBuild, StartGear, ProgressionAndProfile, MoreScreensBuild, SightShapesBuild, TourRules, CameraLeavesThumbZone, RimIsSceneryOnly, RiverReachesScreenEdge,
                 })
        {
            test();
        }
        GD.Print($"{_checks}개 확인, 실패 {_failures}개");
    }

    /// 첫 프레임에 끝낸다. _Initialize 안에서 바로 끝내면 엔진이 정리 도중에 비정상 종료한다.
    public override bool _Process(double delta)
    {
        Quit(_failures > 0 ? 1 : 0);
        return true;
    }

    private void Check(bool ok, string what)
    {
        _checks++;
        if (ok) return;
        _failures++;
        GD.PrintErr("실패: " + what);
    }

    /// 가로 1000, 세로 2000의 빈 판. 공 지름 40. extra 의 항목을 더한다.
    private static StageData Stage(GDict extra = null)
    {
        var d = new GDict { { "W", 1000 }, { "H", 2000 }, { "ball", 40 } };
        if (extra != null)
            foreach (Variant key in extra.Keys) d[key] = extra[key];
        return StageData.FromDict(d);
    }

    /// 셀들만 있는 빈 판.
    private static StageData StageOf(params GDict[] cells)
    {
        var list = new GArray();
        foreach (GDict c in cells) list.Add(c);
        return Stage(new GDict { { "cells", list } });
    }

    private static GDict Square(float x, float y, float size, int hp, int landmark = 0) => new()
    {
        { "p", new GArray { x, y, x + size, y, x + size, y + size, x, y + size } }, { "hp", hp }, { "lm", landmark },
    };

    /// 숲인 네모. 실제로 건물이 없던 낮은 구획이다.
    private static GDict Forest(float x, float y, float size)
    {
        GDict c = Square(x, y, size, 1);
        c["e"] = 1;
        return c;
    }

    private static void Run(Sim sim, double seconds)
    {
        int steps = (int)(seconds / Sim.Step);
        for (int i = 0; i < steps; i++) sim.Tick();
    }

    private static double Cfg(Sim sim, string key) => sim.Cfg[key].AsDouble();

    /// 발사를 기다린 뒤 공을 원하는 자리와 방향에 놓는다.
    private static void Place(Sim sim, Vector2 pos, Vector2 dir)
    {
        Run(sim, Cfg(sim, "launch_delay") + 0.05);
        sim.TakeEvents();
        sim.BallPos = pos;
        sim.BallVel = dir.Normalized() * (float)Cfg(sim, "ball_speed");
    }

    /// 중력과, 시간에 따라 조여 오는 장치를 끈 밸런스 값. 한 가지 규칙만 따로 볼 때 쓴다.
    private static GDict NoGravity()
    {
        GDict cfg = Balance.Load();
        cfg["gravity"] = 0.0;
        cfg["time_speed_every"] = 99999.0;
        cfg["drop_interval_start"] = 99999.0;
        cfg["drop_interval_end"] = 99999.0;
        cfg["rush_after"] = 99999.0;
        return cfg;
    }

    /// 지난 사건들 가운데 그 종류가 있는지. 사건을 가져가 비운다.
    private static bool Happened(Sim sim, string type) => Has(sim.TakeEvents(), type);

    private static bool Has(GArray events, string type)
    {
        foreach (Variant e in events)
            if (e.AsGodotDictionary()["type"].AsString() == type) return true;
        return false;
    }

    private static void Remove(string userPath)
    {
        if (FileAccess.FileExists(userPath)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(userPath));
    }
}
