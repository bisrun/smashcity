using System;
using Godot;
using GArray = Godot.Collections.Array;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Tools;

/// 맵 에디터가 쓰는 판정 덤프. 스테이지와 기획 파일로 판정을 만들어 벽, 구멍, 셀의 HP, 아이템이 든 셀을 한 줄로 찍는다.
/// 에디터가 충돌 영역을 흉내 내지 않고 게임의 판정을 그대로 보여 주려는 것이다.
///
/// 실행: godot --headless --path . -s tools/map_editor/Dump.cs -- <스테이지 id> [design.json 경로]
///   결과는 "DUMP " 로 시작하는 한 줄의 JSON 이다.
public partial class Dump : SceneTree
{
    private int _exit;

    public override void _Initialize()
    {
        string[] args = OS.GetCmdlineUserArgs();
        if (args.Length == 0)
        {
            _exit = 1;
            return;
        }
        string dir = $"res://assets/stages/{args[0]}/";
        StageData stage = StageData.LoadFile(dir + "map.json");
        if (stage == null)
        {
            _exit = 1;
            return;
        }
        string designPath = args.Length > 1 ? args[1] : dir + "design.json";
        GDict design = FileAccess.FileExists(designPath) ? Balance.Load(designPath) : new GDict();
        GDict cfg = Balance.Merged(Balance.Load(), design);
        var sim = new Sim(stage, cfg, design);

        var walls = new GArray();
        foreach (Variant w in sim.walls)
        {
            var flat = new GArray();
            foreach (Vector2 p in w.AsVector2Array())
            {
                flat.Add(Round(p.X));
                flat.Add(Round(p.Y));
            }
            walls.Add(flat);
        }
        var gates = new GArray();
        foreach (Variant g in sim.gates)
        {
            GArray ends = g.AsGodotArray();
            Vector2 a = ends[0].AsVector2();
            Vector2 b = ends[1].AsVector2();
            gates.Add(new GArray { Round(a.X), Round(a.Y), Round(b.X), Round(b.Y) });
        }
        var items = new GDict();
        for (int i = 0; i < stage.Cells.Length; i++)
        {
            string type = sim.item_in_cell(i);
            if (type != "") items[i.ToString()] = type;
        }
        var hp = new GArray();
        foreach (int v in sim.cell_max_hp) hp.Add(v);
        var solid = new GArray();
        foreach (byte v in sim.cell_solid) solid.Add((int)v);
        double paddleY = cfg["paddle_y"].AsDouble();
        GD.Print("DUMP " + Json.Stringify(new GDict
        {
            { "walls", walls }, { "gates", gates }, { "hp", hp }, { "solid", solid }, { "breakable", sim.breakable_count() }, { "items", items },
            { "paddle_y", paddleY }, { "paddle_width", sim.paddle_width() }, { "paddle_thickness", cfg["paddle_thickness"].AsDouble() },
            { "fall_y", paddleY - cfg["fall_margin"].AsDouble() }, { "river_width", cfg["river_width"].AsDouble() },
            { "ball_radius", sim.ball_radius }, { "ball_speed", cfg["ball_speed"].AsDouble() }, { "lives", sim.lives },
        }));
    }

    /// 첫 프레임에 끝낸다. _Initialize 안에서 바로 끝내면 엔진이 정리 도중에 비정상 종료한다.
    public override bool _Process(double delta)
    {
        Quit(_exit);
        return true;
    }

    private static double Round(float v) => Math.Round(v, 1);
}
