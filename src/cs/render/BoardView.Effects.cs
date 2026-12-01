using System;
using Godot;
using GArray = Godot.Collections.Array;

namespace SmashCity.Render;

/// 숫자 표지, 깨지지 않는 벽, 그리고 터짐·번개·충격파 같은 연출.
public partial class BoardView
{
    /// 지붕 위의 숫자 표지 하나.
    private sealed class Badge
    {
        public Node3D Node;
        public Label3D Label;
        /// 숫자 뒤에 받친 색 원의 재질. 원이 없으면 null.
        public StandardMaterial3D Fill;
    }

    /// 깨지지 않는 셀에 공이 튕겼을 때. 출렁이고 조각이 흩날린다.
    public void ShowThud(int cell, Vector2 mapPos)
    {
        Node3D node = CellNodes[cell];
        if (node == null) return;
        Tween tween = node.CreateTween();
        tween.TweenProperty(node, "scale", new Vector3(1.03f, 0.9f, 1.03f), 0.06);
        tween.TweenProperty(node, "scale", new Vector3(0.99f, 1.05f, 0.99f), 0.08);
        tween.TweenProperty(node, "scale", Vector3.One, 0.08);
        ShowDebris(mapPos, _kind[cell] == KindHeritage ? Stone : Leaf[cell % Leaf.Length], false, 7);
    }

    /// 셀이 부서졌을 때. 납작하게 꺼뜨린 뒤 없앤다.
    public void ShowDestroyed(int cell)
    {
        Node3D node = CellNodes[cell];
        if (node == null) return;
        CellNodes[cell] = null;
        LeaveTrace(cell);
        Tween tween = node.CreateTween();
        tween.TweenProperty(node, "scale:y", 0.02, 0.22).SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(node.QueueFree));
    }

    /// 숫자 표지. 앞으로 몇 번 맞아야 부서지는지를 지붕 위에 큰 숫자로 보여 준다. 한 번 남은 블록에는 띄우지 않는다.
    /// 숫자의 크기는 블록의 크기를 따른다. BadgeStyle 에 따라 숫자 뒤에 색 원을 받칠 수 있다.
    private Badge AddBadge(int ci, Node3D tops, int hp)
    {
        if (float.IsPositiveInfinity(_labelAt[ci].X)) return null;
        var node = new Node3D();
        tops.AddChild(node);
        Vector3 at = _labelAt[ci];
        node.Position = At(new Vector2(at.X, at.Z), at.Y);
        // 글자의 높이 (m). 작은 블록에서도 읽히고 큰 블록에서는 더 크게.
        float tall = Math.Clamp(MathF.Sqrt(Area(_outline[ci])) * 0.5f, 34.0f, 64.0f);
        StandardMaterial3D fillMat = null;
        bool plain = BadgeStyle == "none";
        if (!plain)
        {
            float radius = tall * 0.62f;
            if (BadgeStyle == "rim")
            {
                var rimMat = new StandardMaterial3D
                {
                    AlbedoColor = Colors.White,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    NoDepthTest = true,
                    RenderPriority = 1,
                };
                node.AddChild(new MeshInstance3D { Mesh = Sphere(radius + 4.0f), MaterialOverride = rimMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            }
            fillMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, NoDepthTest = true, RenderPriority = 2 };
            node.AddChild(new MeshInstance3D { Mesh = Sphere(radius), MaterialOverride = fillMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        var label = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            RenderPriority = 3,
            Shaded = false,
            Font = BadgeFont(),
            FontSize = 96,
            OutlineSize = plain ? 34 : 0,
            PixelSize = tall / 96.0f * (plain ? 1.0f : 0.8f),
            Modulate = Colors.White,
        };
        node.AddChild(label);
        var badge = new Badge { Node = node, Label = label, Fill = fillMat };
        SetBadge(badge, hp);
        return badge;
    }

    private static void SetBadge(Badge badge, int hp)
    {
        if (badge == null) return;
        badge.Node.Visible = hp >= 2;
        badge.Label.Text = hp.ToString();
        Color color = BadgeColors[Math.Clamp(hp - 2, 0, BadgeColors.Length - 1)];
        if (badge.Fill != null) badge.Fill.AlbedoColor = color;
        // 원이 없을 때는 흰 숫자에 HP 색의 굵은 테두리를 두른다
        else badge.Label.OutlineModulate = color.Darkened(0.25f);
    }

    private Font BadgeFont() => _font ??= GD.Load<Font>("res://assets/fonts/Jua-Regular.ttf");

    /// 깨지지 않는 벽과 그 구멍의 문기둥을 세운다. walls 의 원소는 얇은 사각형, gates 의 원소는 구멍의 양 끝이다.
    public void AddWalls(GArray walls, GArray gates)
    {
        if (walls.Count == 0) return;
        SurfaceTool st = Begin();
        foreach (Variant w in walls) AddPrism(st, w.AsVector2Array(), 0.0f, 30.0f, WallTop, WallSide, 0.0f);
        foreach (Variant g in gates)
        {
            foreach (Variant post in g.AsGodotArray())
            {
                AddLathe(st, post.AsVector2(), new[] { new Vector2(15.0f, 0.0f), new Vector2(15.0f, 46.0f), new Vector2(18.0f, 46.0f), new Vector2(18.0f, 52.0f), new Vector2(0.0f, 72.0f) }, 10,
                    new[] { WallSide, WallTop, WallTop, CoralTip });
            }
        }
        AddMesh(st, true);
    }

    /// 그 셀의 한가운데와 대표 색. 이펙트를 낼 때 쓴다.
    public Vector2 CellCenter(int cell) => Center(_outline[cell]);

    public Color CellColor(int cell) => _kind[cell] == KindPark ? _grass[cell % _grass.Length] : _roofTint[cell];

    /// 번개. 하늘에서 그 자리로 꺾이며 내려꽂힌다.
    public void ShowBolt(Vector2 mapPos)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 foot = At(mapPos, 6.0f);
        int seed = Hash((int)mapPos.X, (int)mapPos.Y, 9);
        Vector3 prev = foot;
        const float top = 1100.0f;
        const int steps = 7;
        for (int k = 1; k <= steps; k++)
        {
            Vector3 jag = k < steps ? new Vector3((seed >> (k * 3)) % 90 - 45.0f, 0.0f, 0.0f) : Vector3.Zero;
            Vector3 next = foot + new Vector3(0, top * k / steps, 0) + jag;
            var half = new Vector3(Mathf.Lerp(9.0f, 20.0f, (float)k / steps), 0, 0);
            foreach (Vector3 v in new[] { prev - half, prev + half, next + half, prev - half, next + half, next - half }) st.AddVertex(v);
            prev = next;
        }
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color("FFF7B0"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            NoDepthTest = true,
        };
        var bolt = new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(bolt);
        MeshInstance3D flash = Prim(this, Sphere(46.0f), new Color("FFFDE0"), foot + new Vector3(0, 24, 0), true);
        flash.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        Tween tween = bolt.CreateTween();
        tween.TweenProperty(mat, "albedo_color:a", 0.0, 0.28).SetEase(Tween.EaseType.In);
        tween.Parallel().TweenProperty(flash, "scale", Vector3.One * 2.2f, 0.2);
        tween.TweenCallback(Callable.From(bolt.QueueFree));
        tween.TweenCallback(Callable.From(flash.QueueFree));
    }

    /// 바닥을 따라 퍼지는 충격파 고리.
    public void ShowShockwave(Vector2 mapPos, float reach, Color color)
    {
        var mat = new StandardMaterial3D
        {
            AlbedoColor = color,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            NoDepthTest = true,
        };
        var ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 22.0f, OuterRadius = 30.0f },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(ring);
        ring.Position = At(mapPos, 8.0f);
        float grow = reach / 26.0f;
        Tween tween = ring.CreateTween();
        tween.TweenProperty(ring, "scale", new Vector3(grow, 1.0f, grow), 0.5).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(mat, "albedo_color:a", 0.0, 0.5);
        tween.TweenCallback(Callable.From(ring.QueueFree));
    }

    public void ShowDebris(Vector2 mapPos, Color color, bool big) => ShowDebris(mapPos, color, big, 0);

    /// 부서지는 조각. 셀이 부서질 때 그 자리에서 튀어 오른다. count 가 0이면 크기에 맞는 수를 쓴다.
    public void ShowDebris(Vector2 mapPos, Color color, bool big, int count)
    {
        var bit = new BoxMesh { Size = Vector3.One * (big ? 11.0f : 8.0f), Material = new StandardMaterial3D { AlbedoColor = color, Roughness = 1.0f } };
        var bits = new CpuParticles3D
        {
            Mesh = bit,
            OneShot = true,
            Explosiveness = 1.0f,
            Amount = count > 0 ? count : (big ? 26 : 14),
            Lifetime = 0.75,
            Direction = Vector3.Up,
            Spread = 65.0f,
            InitialVelocityMin = 140.0f,
            InitialVelocityMax = big ? 420.0f : 300.0f,
            AngularVelocityMin = -400.0f,
            AngularVelocityMax = 400.0f,
            Gravity = new Vector3(0, -900, 0),
            ScaleAmountMin = 0.4f,
            ScaleAmountMax = 1.1f,
        };
        AddChild(bits);
        bits.Position = At(mapPos, 20.0f);
        bits.Emitting = true;
        if (IsInsideTree()) GetTree().CreateTimer(1.3).Timeout += bits.QueueFree;
    }

    /// 떠오르며 사라지는 글자. 얻은 점수 같은 것을 보여 준다.
    public void ShowPopup(Vector2 mapPos, string text, Color color)
    {
        var label = new Label3D
        {
            Text = text,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            RenderPriority = 4,
            Shaded = false,
            Font = BadgeFont(),
            FontSize = 96,
            OutlineSize = 26,
            PixelSize = 0.36f,
            Modulate = color,
            OutlineModulate = new Color("14213D"),
        };
        AddChild(label);
        label.Position = At(mapPos, 70.0f);
        Tween tween = label.CreateTween();
        tween.TweenProperty(label, "position:y", 190.0, 0.7).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(label, "modulate:a", 0.0, 0.7).SetEase(Tween.EaseType.In);
        tween.Parallel().TweenProperty(label, "outline_modulate:a", 0.0, 0.7).SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(label.QueueFree));
    }

    /// 떨어지는 아이템 하나의 모습. 종류마다 색과 글자가 다르다.
    public static Node3D MakeItemNode(string type, float radius)
    {
        (Color color, string mark) = type switch
        {
            "shield" => (new Color("5AC8E0"), "U"),
            "wreck" => (new Color("8A78D6"), "x2"),
            "multi" => (new Color("6FB8FF"), "x3"),
            "wide" => (new Color("7CD992"), "<>"),
            "storm" => (new Color("FF8A5B"), "x10"),
            "life" => (new Color("FF6FA3"), "+1"),
            "bolt" => (new Color("FFD23F"), "⚡"),
            "narrow" => (new Color("6B5B95"), "><"),
            _ => (Colors.White, "?"),
        };
        var node = new Node3D();
        node.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2.0f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
        });
        node.AddChild(new Label3D
        {
            Text = mark,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Shaded = false,
            FontSize = 80,
            OutlineSize = 22,
            PixelSize = radius * 0.016f,
            OutlineModulate = new Color("14213D"),
        });
        return node;
    }
}
