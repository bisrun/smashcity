using System;
using System.Collections.Generic;
using Godot;
using SmashCity.Render;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity;

/// 장면을 차리는 일: 빛, 카메라, 패들의 탈것, 공과 아이템의 모습.
public partial class Main
{
    /// 카메라가 내려다보는 각도
    private const float ElevationDeg = 58.0f;
    /// 조작 띠 때문에 판을 눕혀 볼 때의 한도
    private const float ElevationMinDeg = 45.0f;
    private const float CameraDistance = 4200.0f;
    /// 화면 위쪽에서 HUD가 쓰는 비율
    private const float HudShare = 0.13f;
    /// 패들로 쓰는 배 모델, 판정 두께에 대한 배의 폭, 높이를 누르는 비율
    private const string ShipModel = "watercraft/ship-ocean-liner";
    private const float ShipBeam = 1.35f;
    private const float ShipHeight = 0.8f;
    private static readonly Color Sky = new("BFE6F2");

    private Camera3D _camera;
    private Vector3 _cameraHome;
    private Node3D _paddle;
    private float _river;
    private readonly Dictionary<int, MeshInstance3D> _ballNodes = new();
    private readonly Dictionary<int, Node3D> _itemNodes = new();
    private SphereMesh _ballMesh;
    private SphereMesh _outlineMesh;
    private SphereMesh _trailMesh;
    private StandardMaterial3D _ballMat;
    private StandardMaterial3D _outlineMat;

    private Vector3 ToScene(Vector2 p, float height) => new(p.X - (float)_stage.Width / 2.0f, height, (float)_stage.Height / 2.0f - p.Y);

    private void SyncPaddle()
    {
        _paddle.Position = new Vector3((float)(_sim.PaddleX - _stage.Width / 2.0), _paddle.Position.Y, _paddle.Position.Z);
        if (_camera != null && _hud != null) _hud.MoveKnob(_camera.UnprojectPosition(_paddle.Position).X);
        _paddle.Scale = new Vector3((float)(_sim.PaddleWidth() / Cfg("paddle_width")), 1.0f, 1.0f);
    }

    private void SyncBalls()
    {
        // 공의 색은 지금의 힘을 알린다: 주황 불공, 쇳빛 레킹볼, 노랑 달아오른 공, 흰 보통 공
        _ballMat.AlbedoColor = _sim.FireLeft > 0.0 ? Fire : (_sim.WreckLeft > 0.0 ? Wreck : (_sim.AnyFever() ? Hot : Colors.White));
        var seen = new HashSet<int>();
        float radius = (float)_sim.BallRadius;
        foreach (SimBall b in _sim.BallList)
        {
            seen.Add(b.Id);
            if (!_ballNodes.TryGetValue(b.Id, out MeshInstance3D node))
            {
                node = new MeshInstance3D { Mesh = _outlineMesh };
                var core = new MeshInstance3D { Name = "Core", Mesh = _ballMesh };
                if (b.Temporary)
                {
                    // 덤 공은 저마다의 재질을 가져, 튕길수록 옅어진다
                    node.MaterialOverride = SeeThrough(Ink, 5);
                    core.MaterialOverride = SeeThrough(new Color("BFEFFF"), 6);
                }
                else
                {
                    node.MaterialOverride = _outlineMat;
                    core.MaterialOverride = _ballMat;
                    node.AddChild(MakeTrail());
                }
                node.AddChild(core);
                AddChild(node);
                _ballNodes[b.Id] = node;
            }
            node.Position = ToScene(b.Pos, radius);
            node.Visible = b.State != Sim.Sunk;
            if (!b.Temporary) continue;
            float left = Math.Clamp(b.BouncesLeft / Cfg("lake_extra_bounces"), 0.0f, 1.0f);
            float alpha = Mathf.Lerp(0.18f, 0.95f, left);
            Fade((StandardMaterial3D)node.MaterialOverride, alpha * 0.8f);
            Fade((StandardMaterial3D)node.GetNode<MeshInstance3D>("Core").MaterialOverride, alpha);
        }
        foreach (int id in new List<int>(_ballNodes.Keys))
        {
            if (seen.Contains(id)) continue;
            _ballNodes[id].QueueFree();
            _ballNodes.Remove(id);
        }
    }

    private static void Fade(StandardMaterial3D mat, float alpha)
    {
        Color c = mat.AlbedoColor;
        mat.AlbedoColor = new Color(c.R, c.G, c.B, alpha);
    }

    private static StandardMaterial3D SeeThrough(Color color, int priority)
    {
        StandardMaterial3D mat = Flat(color, true);
        mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        mat.NoDepthTest = true;
        mat.RenderPriority = priority;
        if (priority == 5) mat.CullMode = BaseMaterial3D.CullModeEnum.Front;
        return mat;
    }

    /// 공 뒤에 남는 꼬리.
    private CpuParticles3D MakeTrail()
    {
        var shrink = new Curve();
        shrink.AddPoint(new Vector2(0.0f, 1.0f));
        shrink.AddPoint(new Vector2(1.0f, 0.0f));
        return new CpuParticles3D
        {
            Mesh = _trailMesh,
            LocalCoords = false,
            Amount = 16,
            Lifetime = 0.2,
            Gravity = Vector3.Zero,
            InitialVelocityMin = 0.0f,
            InitialVelocityMax = 0.0f,
            ScaleAmountCurve = shrink,
        };
    }

    private void SyncItems()
    {
        var seen = new HashSet<int>();
        float radius = (float)_sim.BallRadius;
        foreach (Variant v in _sim.Items)
        {
            GDict it = v.AsGodotDictionary();
            int id = it["id"].AsInt32();
            seen.Add(id);
            if (!_itemNodes.TryGetValue(id, out Node3D node))
            {
                node = BoardView.MakeItemNode(it["type"].AsString(), radius * 1.5f);
                AddChild(node);
                _itemNodes[id] = node;
            }
            node.Position = ToScene(it["pos"].AsVector2(), radius * 2.6f);
        }
        foreach (int id in new List<int>(_itemNodes.Keys))
        {
            if (seen.Contains(id)) continue;
            _itemNodes[id].QueueFree();
            _itemNodes.Remove(id);
        }
    }

    private void SetupLight()
    {
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = Sky,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = Colors.White,
                AmbientLightEnergy = 0.56f,
                TonemapMode = Godot.Environment.ToneMapper.Linear,
            },
        });
        var sun = new DirectionalLight3D
        {
            LightColor = new Color("FFF3DC"),
            LightEnergy = 0.62f,
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal,
            DirectionalShadowMaxDistance = CameraDistance * 2.2f,
            ShadowBias = 0.6f,
            ShadowNormalBias = 3.0f,
        };
        AddChild(sun);
        sun.LookAtFromPosition(new Vector3(-0.5f, 1.0f, 0.55f) * 1000.0f, Vector3.Zero, Vector3.Up);
    }

    private void SetupCamera()
    {
        _camera = new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal,
            KeepAspect = Camera3D.KeepAspectEnum.Width,
            Near = 10.0f,
            Far = CameraDistance * 3.0f,
        };
        AddChild(_camera);
        _camera.MakeCurrent();
        FrameCamera();
    }

    /// 판과 강이 모두 보이게 맞춘다. 위쪽에는 HUD 자리를, 아래쪽에는 엄지를 올려 둘 조작 띠를 남긴다(CameraFrame).
    private void FrameCamera()
    {
        if (_camera == null) return;
        Vector2 view = GetViewport().GetVisibleRect().Size;
        if (view.X <= 0.0f || view.Y <= 0.0f) return;
        float thumb = (float)_settings.Values["thumb_zone"].AsDouble();
        float e = CameraFrame.FitElevation((float)_stage.Width, (float)_stage.Height, _river, view.Y / view.X, HudShare, thumb, Mathf.DegToRad(ElevationMinDeg), Mathf.DegToRad(ElevationDeg));
        CameraFrame.Result frame = CameraFrame.Compute((float)_stage.Width, (float)_stage.Height, _river, view.Y / view.X, HudShare, thumb, e);
        _camera.Size = frame.Size;
        var target = new Vector3(0.0f, 0.0f, frame.TargetZ);
        _camera.LookAtFromPosition(target + new Vector3(0.0f, Mathf.Sin(e), Mathf.Cos(e)) * CameraDistance, target, Vector3.Up);
        _cameraHome = _camera.Position;
    }

    private void SetupPaddleAndBall()
    {
        float width = Cfg("paddle_width");
        float thick = Cfg("paddle_thickness");
        _paddle = new Node3D { Position = new Vector3(0.0f, 0.0f, (float)_stage.Height / 2.0f - Cfg("paddle_y")) };
        AddChild(_paddle);
        if (_base == "road")
        {
            // 패들이 큰 도로를 다니는 판에서는 배가 아니라 버스다
            _paddle.AddChild(Bus(width, thick, new Color(_prog.Cosmetic("bus", _save.Profile["bus"].AsString())["color"].AsString())));
        }
        else
        {
            _paddle.AddChild(Ship(width, thick) ?? Boat(width, thick));
        }

        float r = (float)_sim.BallRadius;
        _outlineMesh = new SphereMesh { Radius = r + 5.0f, Height = (r + 5.0f) * 2.0f };
        // 공은 높은 건물에 가려도 보이게 그린다
        _outlineMat = Flat(Ink, true);
        _outlineMat.CullMode = BaseMaterial3D.CullModeEnum.Front;
        _outlineMat.NoDepthTest = true;
        _outlineMat.RenderPriority = 5;
        _ballMesh = new SphereMesh { Radius = r, Height = r * 2.0f };
        _ballMat = Flat(Colors.White, true);
        _ballMat.NoDepthTest = true;
        _ballMat.RenderPriority = 6;
        // 고른 자취 색. 고르지 않았으면 공의 색을 따라간다.
        string trail = _prog.Cosmetic("trail", _save.Profile["trail"].AsString())["color"].AsString();
        _trailMesh = new SphereMesh
        {
            Radius = r * 0.8f,
            Height = r * 1.6f,
            RadialSegments = 8,
            Rings = 4,
            Material = trail != "" ? Flat(new Color(trail), true) : _ballMat,
        };
    }

    private static SurfaceTool BeginMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(uint.MaxValue);
        return st;
    }

    private static MeshInstance3D CommitMesh(SurfaceTool st)
    {
        st.GenerateNormals();
        return new MeshInstance3D
        {
            Mesh = st.Commit(),
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                VertexColorIsSrgb = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                Roughness = 1.0f,
            },
        };
    }

    /// 패들로 쓰는 배. Kenney Watercraft Kit 의 여객선 모델이다(CC0). 길이가 패들의 폭이다.
    /// 모델을 못 읽으면 null 을 돌려주고, 그때는 직접 만든 배(Boat)를 쓴다.
    private static MeshInstance3D Ship(float length, float beam)
    {
        Model model = ModelLibrary.Get(ShipModel);
        if (model == null) return null;
        // 모델은 z 쪽으로 길다. 눕혀서 x 쪽으로 길게 놓고 패들의 폭에 맞춘다.
        float along = length / (2.0f * model.Half.Y);
        float across = Math.Max(beam * ShipBeam, along * model.Half.X * 2.0f * 0.8f) / (2.0f * model.Half.X);
        SurfaceTool st = BeginMesh();
        for (int i = 0; i < model.Points.Length; i++)
        {
            Vector3 p = model.Points[i];
            st.SetColor(model.Colors[i]);
            st.AddVertex(new Vector3(p.Z * along, p.Y * along * ShipHeight, -p.X * across));
        }
        return CommitMesh(st);
    }

    /// 패들로 쓰는 버스. 길이가 패들의 폭이다. 두 칸을 이은 굴절 버스 모양이다.
    private static MeshInstance3D Bus(float length, float beam, Color body)
    {
        SurfaceTool st = BeginMesh();
        float hl = length / 2.0f;
        float hb = beam * 0.62f;
        Color trim = Colors.White;
        var glass = new Color("BFE6FA");
        var dark = new Color("2B3445");
        // 바퀴
        foreach (float wx in new[] { -hl * 0.72f, -hl * 0.3f, hl * 0.3f, hl * 0.72f })
            foreach (float wz in new[] { -hb, hb })
                Slab(st, Box2(wx, wz, 13.0f, 4.0f), 0.0f, 20.0f, dark, dark);
        // 두 칸의 몸통과 그 사이의 주름
        foreach (float sign in new[] { -1.0f, 1.0f })
        {
            float cx = sign * (hl * 0.5f + 3.0f);
            float half = hl * 0.5f - 5.0f;
            Slab(st, Box2(cx, 0.0f, half, hb), 8.0f, 30.0f, body, body.Darkened(0.1f));
            Slab(st, Box2(cx, 0.0f, half - 3.0f, hb + 0.6f), 30.0f, 50.0f, glass, glass);
            for (int k = 0; k < 5; k++)
                Slab(st, Box2(cx - half + 6.0f + k * (half * 2.0f - 12.0f) / 4.0f, 0.0f, 2.2f, hb + 1.0f), 30.0f, 50.0f, body, body);
            Slab(st, Box2(cx, 0.0f, half, hb), 50.0f, 56.0f, trim, trim.Darkened(0.08f));
            Slab(st, Box2(cx, 0.0f, half * 0.5f, hb * 0.5f), 56.0f, 61.0f, new Color("DDE6EE"), new Color("C3CED8"));
        }
        Slab(st, Box2(0.0f, 0.0f, 9.0f, hb * 0.9f), 10.0f, 52.0f, dark.Lightened(0.15f), dark.Lightened(0.1f));
        // 앞의 전조등과 뒤의 후미등
        var lamp = new Color("FFE9A8");
        var tail = new Color("F0645A");
        Slab(st, Box2(hl - 0.5f, 0.0f, 1.5f, hb * 0.8f), 12.0f, 20.0f, lamp, lamp);
        Slab(st, Box2(-hl + 0.5f, 0.0f, 1.5f, hb * 0.8f), 12.0f, 20.0f, tail, tail);
        return CommitMesh(st);
    }

    /// 직접 만든 배. 모델을 못 읽을 때만 쓴다. 앞뒤가 뾰족한 선체에 갑판, 선실, 굴뚝, 깃발을 얹는다. 길이가 패들의 폭이다.
    private static MeshInstance3D Boat(float length, float beam)
    {
        SurfaceTool st = BeginMesh();
        float hl = length / 2.0f;
        float hb = beam / 2.0f + 6.0f;
        float nose = Math.Min(46.0f, hl * 0.32f);
        var coral = new Color("F0645A");
        // 선체: 위에서 보면 양 끝이 뾰족하다. 물에 잠기는 아래쪽은 조금 좁다.
        Vector2[] deckLine = { new(-hl, 0), new(-hl + nose, -hb), new(hl - nose, -hb), new(hl, 0), new(hl - nose, hb), new(-hl + nose, hb) };
        var keel = new Vector2[deckLine.Length];
        var floorLine = new Vector2[deckLine.Length];
        for (int i = 0; i < deckLine.Length; i++)
        {
            keel[i] = new Vector2(deckLine[i].X * 0.93f, deckLine[i].Y * 0.72f);
            floorLine[i] = new Vector2(deckLine[i].X * 0.94f, deckLine[i].Y * 0.8f);
        }
        Hull(st, keel, deckLine, 0.0f, 18.0f, Ink, Ink.Lightened(0.12f));
        Slab(st, deckLine, 18.0f, 21.0f, coral, coral.Darkened(0.15f));
        Slab(st, floorLine, 21.0f, 22.5f, new Color("FFF4E3"), new Color("E8D9C0"));
        // 선실과 지붕
        float cabinHalf = Math.Min(hl * 0.36f, 52.0f);
        var window = new Color("8CCBF2");
        Slab(st, Box2(-cabinHalf * 0.2f, 0.0f, cabinHalf, hb * 0.55f), 22.5f, 42.0f, Colors.White, new Color("F7FAFC"));
        Slab(st, Box2(-cabinHalf * 0.2f, 0.0f, cabinHalf * 0.88f, hb * 0.56f), 30.0f, 37.0f, window, window);
        Slab(st, Box2(-cabinHalf * 0.2f, 0.0f, cabinHalf + 5.0f, hb * 0.62f), 42.0f, 45.0f, coral, coral.Darkened(0.15f));
        // 굴뚝
        var funnel = new Color("FFD23F");
        Slab(st, Box2(-cabinHalf * 0.55f, 0.0f, 9.0f, 8.0f), 45.0f, 66.0f, funnel, funnel.Darkened(0.12f));
        Slab(st, Box2(-cabinHalf * 0.55f, 0.0f, 10.5f, 9.5f), 60.0f, 66.0f, Ink, Ink);
        // 뱃머리의 깃대와 깃발
        var flag = new Color("6FB8FF");
        Slab(st, Box2(hl - nose * 0.9f, 0.0f, 1.6f, 1.6f), 21.0f, 52.0f, Colors.White, Colors.White);
        Slab(st, Box2(hl - nose * 0.9f - 9.0f, 0.0f, 9.0f, 1.2f), 42.0f, 52.0f, flag, flag);
        return CommitMesh(st);
    }

    /// 탈것 안에서 쓰는 네모. (x, z)가 가운데이고 halfX, halfZ 가 반폭이다.
    private static Vector2[] Box2(float x, float z, float halfX, float halfZ) =>
        new[] { new Vector2(x - halfX, z - halfZ), new Vector2(x + halfX, z - halfZ), new Vector2(x + halfX, z + halfZ), new Vector2(x - halfX, z + halfZ) };

    /// (x, z) 윤곽을 y0 에서 y1 까지 올린 덩어리.
    private static void Slab(SurfaceTool st, Vector2[] ring, float y0, float y1, Color top, Color side) => Hull(st, ring, ring, y0, y1, side, top);

    /// 아래 윤곽과 위 윤곽을 이은 덩어리. 두 윤곽의 점 수는 같아야 한다.
    private static void Hull(SurfaceTool st, Vector2[] low, Vector2[] high, float y0, float y1, Color side, Color top)
    {
        int n = low.Length;
        st.SetColor(side);
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            var a = new Vector3(low[i].X, y0, low[i].Y);
            var b = new Vector3(low[j].X, y0, low[j].Y);
            var c = new Vector3(high[j].X, y1, high[j].Y);
            var d = new Vector3(high[i].X, y1, high[i].Y);
            foreach (Vector3 v in new[] { a, b, c, a, c, d }) st.AddVertex(v);
        }
        st.SetColor(top);
        foreach (int idx in Geometry2D.TriangulatePolygon(high)) st.AddVertex(new Vector3(high[idx].X, y1, high[idx].Y));
    }

    private static StandardMaterial3D Flat(Color color, bool unshaded)
    {
        var mat = new StandardMaterial3D { AlbedoColor = color, Roughness = 1.0f };
        if (unshaded) mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        return mat;
    }
}
