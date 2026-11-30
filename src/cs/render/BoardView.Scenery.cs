using System;
using Godot;
using GDict = Godot.Collections.Dictionary;

namespace SmashCity.Render;

/// 나무와 소품, 상상으로 더한 구조물, 물보라, 판을 둘러싼 풍경.
public partial class BoardView
{
    /// 나무 한 그루. 가져온 모델을 쓰고, 모델을 읽지 못하면 직접 만든 모양으로 대신한다. 잎은 t.Color 로 물들인다.
    private void AddTree(SurfaceTool st, TreeSpec t)
    {
        Vector2 at = t.At;
        float s = t.Size;
        float b = t.Base;
        Color leaf = t.Color;
        int seed = Hash((int)at.X, (int)at.Y, 3);
        Model model = ModelLibrary.Pick(t.Round ? ModelLibrary.RoundTrees : ModelLibrary.PointedTrees, seed);
        if (model != null)
        {
            // 가져온 나무의 잎은 민트색이라 이 판의 풀빛과 어긋난다. 잎을 이 판의 색으로 물들인다.
            AddModel(st, model, at, b, (t.Round ? 42.0f : 46.0f) * s, seed, leaf);
            return;
        }
        AddLathe(st, at, new[] { new Vector2(2.3f * s, b), new Vector2(2.0f * s, b + 8.0f * s) }, 5, new[] { Trunk });
        if (t.Round)
        {
            AddLathe(st, at, new[] { new Vector2(0.0f, b + 5.0f * s), new Vector2(10.5f * s, b + 14.0f * s), new Vector2(7.5f * s, b + 22.0f * s), new Vector2(0.0f, b + 26.0f * s) },
                7, new[] { leaf.Darkened(0.1f), leaf, leaf.Lightened(0.14f) });
            return;
        }
        AddLathe(st, at, new[] { new Vector2(9.5f * s, b + 4.0f * s), new Vector2(0.0f, b + 22.0f * s) }, 6, new[] { leaf });
        AddLathe(st, at, new[] { new Vector2(6.5f * s, b + 14.0f * s), new Vector2(0.0f, b + 30.0f * s) }, 6, new[] { leaf.Lightened(0.12f) });
    }

    /// 가져온 모델 하나를 메시에 구워 넣는다. height 는 세웠을 때의 높이(m), seed 는 돌려 놓는 각도를 정한다.
    /// leafTint 를 주면 초록 잎 부분을 그 색으로 바꾼다.
    private void AddModel(SurfaceTool st, Model model, Vector2 at, float baseY, float height, int seed, Color? leafTint)
    {
        Vector3 origin = At(at, baseY);
        float yaw = seed % 628 / 100.0f;
        float cy = Mathf.Cos(yaw);
        float sy = Mathf.Sin(yaw);
        for (int i = 0; i < model.Points.Length; i++)
        {
            Color c = model.Colors[i];
            // 초록이나 청록인 부분이 잎이다. 줄기는 붉은 기가 더 세다.
            if (leafTint.HasValue && c.G > c.R * 1.15f) c = leafTint.Value.Darkened(Math.Clamp(0.8f - c.G, 0.0f, 0.22f));
            st.SetColor(c);
            Vector3 v = model.Points[i] * height;
            st.AddVertex(origin + new Vector3(v.X * cy - v.Z * sy, v.Y, v.X * sy + v.Z * cy));
        }
    }

    /// 가져온 모델 중 하나를 골라 놓는다. 읽을 수 있는 모델이 없으면 아무것도 하지 않고 false 를 돌려준다.
    private bool AddProp(SurfaceTool st, string[] names, Vector2 at, float baseY, float height, int seed)
    {
        Model model = ModelLibrary.Pick(names, seed);
        if (model == null) return false;
        AddModel(st, model, at, baseY, height, seed, null);
        return true;
    }

    /// 상상으로 더한 구조물. 지도에는 없는 것들이다(docs/05_items.md 의 상상 아이템).
    private void AddProps()
    {
        AddIslandWheel();
        AddBalloons();
        AddRainbowGate();
        AddLighthouse();
        // 목표 건물 꼭대기의 빛. 목표 건물이 선 블록 위에 붙인다.
        for (int ci = 0; ci < _stage.Cells.Length; ci++)
        {
            if (!_stage.Cells[ci].Landmark) continue;
            foreach (StageBuilding b in _stage.Buildings)
            {
                if (!b.Landmark) continue;
                Prim(_tops[ci], Sphere(17.0f), new Color("FFF6C2"), At(Center(b.Points), DisplayHeight(b.Levels, true) + 20.0f), true);
                break;
            }
            break;
        }
    }

    /// 대관람차: 호수 안의 섬에 세운다. 섬 블록 위에 붙여 블록과 함께 움직이게 한다.
    private void AddIslandWheel()
    {
        int island = -1;
        float islandArea = 0.0f;
        for (int ci = 0; ci < _stage.Cells.Length; ci++)
        {
            Vector2[] pts = _stage.Cells[ci].Points;
            foreach (Vector2[] lake in _stage.Lakes)
            {
                bool surrounded = true;
                foreach (Vector2 p in pts)
                {
                    if (Geometry2D.IsPointInPolygon(p, lake)) continue;
                    surrounded = false;
                    break;
                }
                if (surrounded && Area(pts) > islandArea)
                {
                    island = ci;
                    islandArea = Area(pts);
                }
            }
        }
        if (island < 0) return;
        var wheel = new Node3D();
        _tops[island].AddChild(wheel);
        wheel.Position = At(Center(_stage.Cells[island].Points), 0.0f);
        const float radius = 64.0f;
        const float cy = radius + 22.0f;
        Prim(wheel, new TorusMesh { InnerRadius = radius - 4.5f, OuterRadius = radius + 4.5f }, new Color("FF6FA3"), new Vector3(0, cy, 0)).Rotation = new Vector3(Mathf.Pi / 2.0f, 0, 0);
        for (int i = 0; i < 6; i++)
            Prim(wheel, new BoxMesh { Size = new Vector3(radius * 2.0f, 2.5f, 2.5f) }, Colors.White, new Vector3(0, cy, 0)).Rotation = new Vector3(0, 0, i * Mathf.Pi / 6.0f);
        Color[] cabins = { new("FFD24A"), new("6FB8FF"), new("7CD992"), new("FF8A5B"), new("B58CF0") };
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.Tau * i / 10.0f;
            Prim(wheel, Sphere(8.5f), cabins[i % 5], new Vector3(Mathf.Cos(a) * radius, cy + Mathf.Sin(a) * radius, 0));
        }
        foreach (float sx in new[] { -1.0f, 1.0f })
            Prim(wheel, new BoxMesh { Size = new Vector3(5, cy + 4.0f, 5) }, Colors.White, new Vector3(sx * 20.0f, cy / 2.0f, 0)).Rotation = new Vector3(0, 0, -sx * 0.24f);
    }

    /// 열기구: 멀티볼 아이템이 든 블록 위에 띄운다. 블록에 붙여 블록이 부서지면 함께 사라지게 한다.
    private void AddBalloons()
    {
        if (!_design.ContainsKey("items")) return;
        Color[] hues = { new("FF8A5B"), new("6FB8FF"), new("FFD24A"), new("B58CF0") };
        int n = 0;
        foreach (Variant item in _design["items"].AsGodotArray())
        {
            GDict it = item.AsGodotDictionary();
            if (it["type"].AsString() != "multi") continue;
            var at = it["at"].AsGodotArray();
            var spot = new Vector2((float)at[0].AsDouble(), (float)at[1].AsDouble());
            int ci = CellAt(spot);
            Node3D parent = ci >= 0 ? _tops[ci] : this;
            if (ci >= 0 && !float.IsPositiveInfinity(_labelAt[ci].X)) spot = new Vector2(_labelAt[ci].X, _labelAt[ci].Z);
            Vector3 foot = At(spot, 0.0f);
            Prim(parent, Sphere(30.0f), hues[n % hues.Length], foot + new Vector3(0, 190, 0)).Scale = new Vector3(1.0f, 1.18f, 1.0f);
            Prim(parent, new CylinderMesh { TopRadius = 17.0f, BottomRadius = 7.0f, Height = 18.0f }, Colors.White, foot + new Vector3(0, 158, 0));
            Prim(parent, new BoxMesh { Size = new Vector3(12, 10, 12) }, new Color("A8744B"), foot + new Vector3(0, 140, 0));
            n++;
        }
    }

    /// 무지개 문: 큰 도로를 가로지른다.
    private void AddRainbowGate()
    {
        (Vector2 gateAt, Vector2 along) = _stage.NearestRoadSegment(new[] { "primary" }, new Vector2(_w * 0.72f, _h * 0.5f));
        var across = new Vector2(-along.Y, along.X);
        Color[] bands = { new("FF7A8A"), new("FFD24A"), new("6FD3A8"), new("6FB8FF") };
        SurfaceTool arch = Begin();
        Vector3 Arc(float angle, float radius) => At(gateAt + across * Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius + 2.0f);
        for (int bi = 0; bi < bands.Length; bi++)
        {
            arch.SetColor(bands[bi]);
            float rOut = 68.0f - bi * 8.0f;
            float rIn = rOut - 8.0f;
            for (int k = 0; k < 20; k++)
            {
                float a0 = Mathf.Pi * k / 20.0f;
                float a1 = Mathf.Pi * (k + 1) / 20.0f;
                Vector3 o0 = Arc(a0, rOut);
                Vector3 o1 = Arc(a1, rOut);
                Vector3 i0 = Arc(a0, rIn);
                Vector3 i1 = Arc(a1, rIn);
                foreach (Vector3 v in new[] { o0, o1, i1, o0, i1, i0 }) arch.AddVertex(v);
            }
        }
        AddMesh(arch, true);
    }

    /// 등대: 강가.
    private void AddLighthouse()
    {
        Vector3 foot = At(new Vector2(_w * 0.1f, -36.0f), 0.0f);
        var coral = new Color("F0645A");
        Prim(this, new CylinderMesh { TopRadius = 11.0f, BottomRadius = 16.0f, Height = 70.0f }, Colors.White, foot + new Vector3(0, 35, 0));
        Prim(this, new CylinderMesh { TopRadius = 13.2f, BottomRadius = 14.6f, Height = 16.0f }, coral, foot + new Vector3(0, 40, 0));
        Prim(this, new CylinderMesh { TopRadius = 9.0f, BottomRadius = 9.0f, Height = 12.0f }, new Color("FFF2A8"), foot + new Vector3(0, 76, 0), true);
        Prim(this, new CylinderMesh { TopRadius = 0.0f, BottomRadius = 13.0f, Height = 14.0f }, coral, foot + new Vector3(0, 89, 0));
    }

    /// 물보라. 공이 물에 빠질 때와 튀어 오를 때 그 자리에 낸다. big이면 더 크게.
    public void ShowSplash(Vector2 mapPos, bool big)
    {
        Vector3 at = At(mapPos, 1.5f);
        var ringMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1, 1, 1, 0.95f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        var ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 16.0f, OuterRadius = 21.0f },
            MaterialOverride = ringMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(ring);
        ring.Position = at;
        float grow = big ? 4.6f : 3.0f;
        Tween tween = ring.CreateTween();
        tween.TweenProperty(ring, "scale", new Vector3(grow, 1.0f, grow), 0.55).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(ringMat, "albedo_color:a", 0.0, 0.55);
        tween.TweenCallback(Callable.From(ring.QueueFree));

        float dropRadius = big ? 5.0f : 3.6f;
        var drops = new CpuParticles3D
        {
            Mesh = new SphereMesh
            {
                Radius = dropRadius,
                Height = dropRadius * 2.0f,
                RadialSegments = 8,
                Rings = 4,
                Material = new StandardMaterial3D { AlbedoColor = new Color("E9FBFD"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
            },
            OneShot = true,
            Explosiveness = 1.0f,
            Amount = big ? 34 : 18,
            Lifetime = 0.8,
            Direction = Vector3.Up,
            Spread = 48.0f,
            InitialVelocityMin = big ? 150.0f : 90.0f,
            InitialVelocityMax = big ? 330.0f : 190.0f,
            Gravity = new Vector3(0, -780, 0),
            ScaleAmountMin = 0.5f,
            ScaleAmountMax = 1.2f,
        };
        AddChild(drops);
        drops.Position = at;
        drops.Emitting = true;
        if (IsInsideTree()) GetTree().CreateTimer(1.4).Timeout += drops.QueueFree;
    }

    /// 손끝이 닿은 자리의 물결. 강에서는 흰 물결이, 큰 도로에서는 옅은 먼지 고리가 퍼진다. tap 이면 조금 더 크다.
    public void ShowRipple(Vector2 mapPos, bool tap)
    {
        bool road = _base == "road";
        var mat = new StandardMaterial3D
        {
            AlbedoColor = road ? new Color(0.36f, 0.34f, 0.42f, 0.5f) : new Color(1, 1, 1, 0.85f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        var ring = new MeshInstance3D
        {
            Mesh = RippleMesh,
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = At(mapPos, 1.2f),
        };
        AddChild(ring);
        float grow = tap ? 4.2f : 2.8f;
        double time = tap ? 0.7 : 0.5;
        Tween tween = ring.CreateTween();
        tween.TweenProperty(ring, "scale", new Vector3(grow, 1.0f, grow), time).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(mat, "albedo_color:a", 0.0, time);
        tween.TweenCallback(Callable.From(ring.QueueFree));
    }

    private static readonly TorusMesh RippleMesh = new() { InnerRadius = 15.0f, OuterRadius = 19.0f, Rings = 24, RingSegments = 6 };

    /// 판을 둘러싼 풍경. 지도와 패들 사이를 강이나 큰 도로로 잇고, 판의 옆과 위는 풀밭과 언덕으로 감싼다.
    ///
    /// 강은 지도 쪽 강가(풀밭, 모래, 물거품)에서 시작해 깊어질수록 짙어지고, 화면 아래쪽 강가에서 끝난다.
    /// 강가의 선은 곧지 않고 굽이친다. 판정과는 무관한 그림이다.
    private void BuildSurroundings(float riverWidth, float nearBankY)
    {
        SurfaceTool st = Begin();
        bool road = _base == "road";
        float x0 = -Outside;
        float x1 = _w + Outside;
        float bottom = Math.Min(-riverWidth - Outside, nearBankY - 120.0f);
        float x = x0;
        while (x < x1)
        {
            float xa = x;
            float xb = Math.Min(x + 14.0f, x1);
            float sa = -FarShore(xa);
            float sb = -FarShore(xb);
            float na = NearShore(xa, nearBankY);
            float nb = NearShore(xb, nearBankY);
            Band(st, xa, xb, 0.0f, 0.0f, sa, sb, 0.5f, Bank, Bank);
            if (road)
            {
                // 큰 도로: 보도 사이에 찻길
                Band(st, xa, xb, sa, sb, sa - 12.5f, sb - 12.5f, 0.45f, Deck, Deck);
                Band(st, xa, xb, sa - 12.5f, sb - 12.5f, na + 3.5f, nb + 3.5f, 0.0f, Asphalt, Asphalt.Darkened(0.05f));
                Band(st, xa, xb, na + 3.5f, nb + 3.5f, na - 9.0f, nb - 9.0f, 0.45f, Deck, Deck);
            }
            else
            {
                Band(st, xa, xb, sa, sb, sa - 9.0f, sb - 9.0f, 0.45f, Sand, Sand);
                Band(st, xa, xb, sa - 9.0f, sb - 9.0f, sa - 12.5f, sb - 12.5f, 0.4f, Foam, Foam);
                Band(st, xa, xb, sa - 12.5f, sb - 12.5f, -130.0f, -130.0f, 0.0f, WaterNear, WaterMid);
                Band(st, xa, xb, -130.0f, -130.0f, na + 3.5f, nb + 3.5f, 0.0f, WaterMid, WaterFar);
                Band(st, xa, xb, na + 3.5f, nb + 3.5f, na, nb, 0.4f, Foam, Foam);
                Band(st, xa, xb, na, nb, na - 9.0f, nb - 9.0f, 0.45f, Sand, Sand);
            }
            Band(st, xa, xb, na - 9.0f, nb - 9.0f, bottom, bottom, 0.5f, Bank, Bank);
            x = xb;
        }
        // 판의 옆과 위를 감싸는 풀밭
        Band(st, x0, 0.0f, _h + Outside, _h + Outside, 0.0f, 0.0f, 0.3f, Bank, Bank);
        Band(st, _w, x1, _h + Outside, _h + Outside, 0.0f, 0.0f, 0.3f, Bank, Bank);
        Band(st, 0.0f, _w, _h + Outside, _h + Outside, _h, _h, 0.3f, Bank, Bank);
        if (road)
        {
            // 차선: 찻길을 따라 흰 점선 여러 줄
            for (float laneY = -150.0f; laneY > nearBankY + 60.0f; laneY -= 150.0f)
                for (float lx = x0; lx < x1; lx += 110.0f)
                    Band(st, lx, lx + 46.0f, laneY, laneY, laneY - 5.0f, laneY - 5.0f, 0.15f, Lane, Lane);
        }
        else
        {
            // 잔물결
            for (int i = 0; i < 170; i++)
            {
                int h = Hash(i, 31, 7);
                float rx = x0 + h % 4096 / 4096.0f * (x1 - x0);
                float ry = nearBankY + 30.0f + (h >> 12) % 1024 / 1024.0f * (-nearBankY - 60.0f);
                if (ry > -FarShore(rx) - 24.0f) continue;
                float length = 16.0f + h % 5 * 7.0f;
                Band(st, rx, rx + length, ry, ry, ry - 2.4f, ry - 2.4f, 0.15f, Ripple, Ripple);
            }
        }
        AddMesh(st, false);

        SurfaceTool green = Begin();
        for (x = x0; x < x1; x += 30.0f)
        {
            int h = Hash((int)x, 5, 11);
            if (h % 3 != 0)
            {
                float depth = FarShore(x) * (0.25f + (h >> 3) % 50 / 100.0f);
                Color[] palette = (h >> 13) % 3 == 0 ? BlossomColors : Leaf;
                AddTree(green, new TreeSpec { At = new Vector2(x + h % 17, -depth), Round = true, Size = 0.8f + (h >> 9) % 5 * 0.1f, Color = palette[(h >> 16) % 3] });
            }
            int g = Hash((int)x, 9, 3);
            AddTree(green, new TreeSpec
            {
                At = new Vector2(x + g % 19, NearShore(x, nearBankY) - 24.0f - (g >> 5) % 50),
                Round = (g >> 11) % 3 == 0,
                Size = 1.3f + (g >> 13) % 6 * 0.1f,
                Color = Pine[(g >> 17) % 3],
            });
        }
        // 둘레의 실제 지도를 그리는 스테이지에는 지어낸 나무와 언덕을 놓지 않는다
        for (int i = 0; i < (HasRim ? 0 : 220); i++)
        {
            int h = Hash(i, 77, 13);
            var at = new Vector2(h % 4096 / 4096.0f * _w, _h + 14.0f + (h >> 12) % 1024 / 1024.0f * (Outside - 40.0f));
            AddTree(green, new TreeSpec { At = at, Round = (h >> 3) % 5 == 0, Size = 1.0f + (h >> 6) % 6 * 0.12f, Color = Pine[(h >> 9) % 3] });
        }
        AddMesh(green, true);

        // 지도 위쪽 멀리 보이는 언덕
        for (int i = 0; i < (HasRim ? 0 : 7); i++)
        {
            int h = Hash(i, 3, 19);
            float radius = 210.0f + h % 5 * 40.0f;
            MeshInstance3D hill = Prim(this, Sphere(radius), Hills[i % 3], At(new Vector2(_w * (i + 0.5f) / 7.0f + h % 90 - 45.0f, _h + 250.0f + (h >> 4) % 160), -radius * 0.12f));
            hill.Scale = new Vector3(1.0f, 0.42f, 1.0f);
            hill.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }

    /// 지도 쪽 강가가 기준선에서 내려온 거리.
    private static float FarShore(float x) => 46.0f + 14.0f * Mathf.Sin(x / 97.0f) + 9.0f * Mathf.Sin(x / 41.0f + 1.3f) + 5.0f * Mathf.Sin(x / 19.0f + 0.4f);

    /// 화면 아래쪽 강가의 y.
    private static float NearShore(float x, float baseY) => baseY + 11.0f * Mathf.Sin(x / 53.0f + 2.0f) + 6.0f * Mathf.Sin(x / 23.0f);

    /// xa에서 xb까지, 위쪽 선(yaTop, ybTop)과 아래쪽 선(yaBot, ybBot) 사이를 채운다. 위아래 색을 달리 줄 수 있다.
    private void Band(SurfaceTool st, float xa, float xb, float yaTop, float ybTop, float yaBot, float ybBot, float height, Color top, Color bot)
    {
        Vector3 a = At(new Vector2(xa, yaTop), height);
        Vector3 b = At(new Vector2(xb, ybTop), height);
        Vector3 c = At(new Vector2(xb, ybBot), height);
        Vector3 d = At(new Vector2(xa, yaBot), height);
        st.SetColor(top);
        st.AddVertex(a);
        st.AddVertex(b);
        st.SetColor(bot);
        st.AddVertex(c);
        st.SetColor(top);
        st.AddVertex(a);
        st.SetColor(bot);
        st.AddVertex(c);
        st.AddVertex(d);
    }
}
