using System;
using System.Collections.Generic;
using Godot;

namespace SmashCity;

/// 조작 띠의 풍경: 선착장(도로 판에서는 차고지)과 구경꾼.
///
/// 패들 아래의 조작 띠는 엄지를 올려 두는 자리다. 빈 땅으로 두지 않고 게임 세계의 일부로 그린다.
/// 남은 목숨만큼 예비 배(버스)가 묶여 있고, 공을 잃으면 한 척이 떠난다. 구경꾼은 피버와 클리어에 뛴다.
/// 그림일 뿐이고 판정과는 무관하다.
public partial class Main
{
    private const int DockSlots = 3;
    private const int CrowdSize = 7;
    private static readonly Color DockWood = new("C89B6A");
    private static readonly Color DockWater = new("57BFD6");
    private static readonly Color DockAsphalt = new("CFCAD6");
    private static readonly Color[] CrowdColors = { new("F2645A"), new("FFB23E"), new("3FBF8F"), new("5AA9F2"), new("B58BE8"), new("FF8FB1"), new("FFE27A") };

    private readonly List<Node3D> _spares = new();
    private readonly List<Node3D> _crowd = new();
    private int _shownSpares = -1;

    /// 판의 아래쪽 강가 너머에 선착장을 짓는다. 지도 좌표로 y 가 강의 아래 끝보다 더 아래다.
    private void SetupDock()
    {
        _spares.Clear();
        _crowd.Clear();
        _shownSpares = -1;
        bool road = _base == "road";
        float w = (float)_stage.Width;
        float top = -_river - 46.0f;           // 강가의 나무 너머
        float depth = 150.0f;
        float left = w * 0.05f;
        float right = w * 0.58f;
        // 물이 들어온 선착장(또는 차고지 바닥)과 그 둘레의 나무 데크
        DockBox(new Vector2((left + right) / 2.0f, top - depth / 2.0f), new Vector2(right - left + 26.0f, depth + 26.0f), 1.0f, DockWood);
        DockBox(new Vector2((left + right) / 2.0f, top - depth / 2.0f), new Vector2(right - left, depth), 1.6f, road ? DockAsphalt : DockWater);
        float paddleWidth = Cfg("paddle_width");
        float thick = Cfg("paddle_thickness");
        float slot = (right - left) / DockSlots;
        for (int i = 0; i < DockSlots; i++)
        {
            // 말뚝
            DockBox(new Vector2(left + slot * i + 6.0f, top - 10.0f), new Vector2(9.0f, 9.0f), 16.0f, DockWood.Darkened(0.25f));
            Node3D spare = road
                ? Bus(paddleWidth, thick, new Color(_prog.Cosmetic("bus", _save.Profile["bus"].AsString())["color"].AsString()))
                : Ship(paddleWidth, thick) ?? Boat(paddleWidth, thick);
            var holder = new Node3D { Position = ToScene(new Vector2(left + slot * (i + 0.5f), top - depth / 2.0f), 1.6f), Scale = Vector3.One * 0.62f };
            holder.AddChild(spare);
            AddChild(holder);
            _spares.Add(holder);
        }
        // 구경꾼: 선착장 오른쪽 둑에 선다
        for (int i = 0; i < CrowdSize; i++)
        {
            float x = w * 0.64f + (w * 0.33f) * i / (CrowdSize - 1);
            float y = top - 50.0f - (i % 2) * 46.0f;
            var person = new Node3D { Position = ToScene(new Vector2(x, y), 0.5f) };
            Color shirt = CrowdColors[i % CrowdColors.Length];
            person.AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = 13.0f, Height = 44.0f }, MaterialOverride = Flat(shirt, false), Position = new Vector3(0.0f, 22.0f, 0.0f) });
            person.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 12.0f, Height = 24.0f }, MaterialOverride = Flat(new Color("FFE0C2"), false), Position = new Vector3(0.0f, 54.0f, 0.0f) });
            AddChild(person);
            _crowd.Add(person);
        }
    }

    private void DockBox(Vector2 mapCenter, Vector2 size, float height, Color color) =>
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(size.X, height, size.Y) },
            MaterialOverride = Flat(color, false),
            Position = ToScene(mapCenter, height / 2.0f),
        });

    /// 예비 배의 수를 남은 목숨에 맞춘다. 줄었으면 한 척이 강 쪽으로 떠나고, 늘었으면 한 척이 들어온다.
    private void SyncDock()
    {
        int spares = Math.Clamp(_sim.Lives - 1, 0, DockSlots);
        if (spares == _shownSpares) return;
        bool first = _shownSpares < 0;
        for (int i = 0; i < _spares.Count; i++)
        {
            Node3D s = _spares[i];
            bool want = i < spares;
            if (first)
            {
                s.Visible = want;
                continue;
            }
            if (want == s.Visible) continue;
            Vector3 home = s.Position;
            Tween tween = s.CreateTween();
            if (want)
            {
                s.Visible = true;
                s.Scale = Vector3.One * 0.01f;
                tween.TweenProperty(s, "scale", Vector3.One * 0.62f, 0.35).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            }
            else
            {
                // 강 쪽(화면 위)으로 떠나며 작아진다
                tween.TweenProperty(s, "position", home + new Vector3(0.0f, 0.0f, -170.0f), 0.5).SetEase(Tween.EaseType.In);
                tween.Parallel().TweenProperty(s, "scale", Vector3.One * 0.2f, 0.5);
                tween.TweenCallback(Callable.From(() =>
                {
                    s.Visible = false;
                    s.Position = home;
                    s.Scale = Vector3.One * 0.62f;
                }));
            }
        }
        _shownSpares = spares;
    }

    /// 구경꾼이 뛴다. times 번, 한 사람씩 조금 늦게.
    private void Cheer(int times)
    {
        for (int i = 0; i < _crowd.Count; i++)
        {
            Node3D p = _crowd[i];
            float ground = 0.5f;
            Tween tween = p.CreateTween();
            tween.TweenInterval(0.05 * i);
            for (int k = 0; k < times; k++)
            {
                tween.TweenProperty(p, "position:y", ground + 34.0f, 0.13).SetEase(Tween.EaseType.Out);
                tween.TweenProperty(p, "position:y", ground, 0.15).SetEase(Tween.EaseType.In);
            }
        }
    }

    /// 피버 게이지에 넣을 값. 날고 있는 공 중 콤보가 가장 높은 것을 피버가 켜지는 콤보로 나눈다. 판정 값을 읽기만 한다.
    private double FeverGauge()
    {
        int best = 0;
        foreach (SimBall b in _sim.BallList)
            if (b.State == Sim.Flying) best = Math.Max(best, b.Combo);
        return Math.Clamp(best / Math.Max(1.0, Cfg("fever_combo")), 0.0, 1.0);
    }
}
