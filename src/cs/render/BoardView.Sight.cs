using System;
using System.Collections.Generic;
using Godot;

namespace SmashCity.Render;

/// 명소의 모양과 이름표.
public partial class BoardView
{
    /// 명소의 이름표. 모형 위에 늘 화면을 보고 뜬다.
    private void AddSightLabel(Node3D parent)
    {
        var label = new Label3D
        {
            Text = _sight.ContainsKey("name") ? _sight["name"].AsString() : "",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            RenderPriority = 4,
            Shaded = false,
            Font = BadgeFont(),
            FontSize = 64,
            PixelSize = 0.72f,
            OutlineSize = 26,
            Modulate = Colors.White,
            OutlineModulate = new Color("14213D"),
            Position = At(new Vector2(_sightTop.X, _sightTop.Z), _sightTop.Y + 76.0f),
        };
        parent.AddChild(label);
    }

    /// 명소의 모형을 세우고 꼭대기 높이를 돌려준다. r 은 바닥의 반지름, b 는 바닥의 높이다.
    /// 모양은 design.json 의 sight.kind 로 고른다. 실제 건물을 본뜬 것이 아니라 그 종류의 건물을 단순하게 그린 것이다.
    private float AddSight(SurfaceTool st, Vector2 at, float r, float b = 2.5f)
    {
        string kind = _sight.ContainsKey("kind") ? _sight["kind"].AsString() : "tower";
        var c = new Color(_sight.ContainsKey("color") ? _sight["color"].AsString() : "DCEEFB");
        Color d = c.Darkened(0.2f);
        Color l = c.Lightened(0.25f);
        Vector2 x = Vector2.Right;
        Vector2 y = Vector2.Up;
        float hh = SightHeight;
        // 위에서 내려다보는 화면에서는 가는 모양이 실처럼 보인다. 실제 비례보다 두 배쯤 통통하게 그린다.
        r *= 2.0f;

        // (반지름의 몫, 높이의 몫)으로 단면의 한 점을 적는다
        Vector2 P(float radius, float height) => new(r * radius, b + hh * height);
        void Box(Vector2 center, float halfW, float halfD, float y0, float y1, Color top, Color wall, float apex = 0.0f) =>
            AddBox(st, center, x, y, r * halfW, r * halfD, b + hh * y0, b + hh * y1, top, wall, hh * apex);

        switch (kind)
        {
            case "needle":
                // 가는 기둥 위에 전망대와 안테나
                AddLathe(st, at, new[] { P(0.5f, 0), P(0.34f, 0.08f), P(0.17f, 0.14f), P(0.14f, 0.66f), P(0.42f, 0.7f), P(0.46f, 0.78f), P(0.26f, 0.84f), P(0.08f, 0.86f), P(0.05f, 1.12f), P(0, 1.16f) },
                    12, new[] { d, c, c, l, GlassDeep, d, c, CoralTip, CoralTip });
                return b + hh * 1.16f;
            case "lattice":
                // 네 다리가 벌어진 철탑
                AddLathe(st, at, new[] { P(1.05f, 0), P(0.56f, 0.24f), P(0.62f, 0.25f), P(0.62f, 0.29f), P(0.3f, 0.52f), P(0.36f, 0.53f), P(0.36f, 0.56f), P(0.1f, 0.98f), P(0.14f, 0.99f), P(0.14f, 1.03f), P(0, 1.2f) },
                    4, new[] { c, d, l, c, d, l, c, d, l, c });
                return b + hh * 1.2f;
            case "taper":
                // 위로 갈수록 가늘어지는 마천루
                AddLathe(st, at, new[] { P(0.62f, 0), P(0.56f, 0.45f), P(0.4f, 0.85f), P(0.16f, 1.05f), P(0.04f, 1.1f), P(0, 1.32f) }, 4, new[] { GlassDeep, c, GlassDeep, l, d });
                return b + hh * 1.32f;
            case "egg":
                // 둥글게 부푼 유리 건물
                AddLathe(st, at, new[] { P(0.42f, 0), P(0.58f, 0.3f), P(0.56f, 0.55f), P(0.4f, 0.78f), P(0.16f, 0.92f), P(0, 0.96f) }, 10, new[] { c, GlassDeep, c, GlassDeep, l });
                return b + hh * 0.96f;
            case "blob":
                // 낮고 둥근 지붕
                AddLathe(st, at, new[] { P(1.0f, 0), P(1.08f, 0.07f), P(0.9f, 0.15f), P(0.5f, 0.2f), P(0, 0.22f) }, 14, new[] { d, c, l, l });
                return b + hh * 0.22f;
            case "arch":
            case "frame":
            {
                // 두 기둥과 그 위의 보. frame 은 훨씬 높고 가늘다.
                bool frame = kind == "frame";
                float tall = frame ? 1.05f : 0.5f;
                float pier = frame ? 0.16f : 0.3f;
                float beam = frame ? 0.08f : 0.16f;
                foreach (float sx in new[] { -1.0f, 1.0f })
                    Box(at + x * sx * r * (1.0f - pier), pier, 0.42f, 0, tall, l, sx < 0.0f ? c : d);
                Box(at, 1.0f, 0.42f, tall, tall + beam, l, c);
                return b + hh * (tall + beam);
            }
            case "dome":
                // 넓은 몸통 위의 북통과 둥근 지붕
                Box(at, 1.0f, 0.72f, 0, 0.2f, l, c);
                AddLathe(st, at, new[] { P(0.5f, 0.2f), P(0.5f, 0.32f), P(0.54f, 0.33f), P(0.48f, 0.43f), P(0.34f, 0.51f), P(0.14f, 0.56f), P(0.05f, 0.57f), P(0.04f, 0.66f), P(0, 0.68f) },
                    12, new[] { c, l, d, d, d, d, Gold, Gold });
                return b + hh * 0.68f;
            case "palace":
            {
                // 돌 기단 위의 붉은 전각과 두 겹의 기와지붕. 넓은 면이 화면을 본다.
                var tile = new Color("7E97A6");
                Box(at, 1.05f, 0.66f, 0, 0.06f, Stone, Stone.Darkened(0.12f));
                Box(at, 0.82f, 0.46f, 0.06f, 0.26f, c.Lightened(0.1f), c);
                // 처마: 벽보다 넓게 나온 얇은 판과 그 위의 지붕
                Box(at, 1.02f, 0.62f, 0.26f, 0.285f, tile.Lightened(0.25f), Gold);
                Box(at, 0.9f, 0.52f, 0.285f, 0.3f, tile, tile.Darkened(0.1f), 0.07f);
                Box(at, 0.5f, 0.28f, 0.3f, 0.44f, c.Lightened(0.1f), c);
                Box(at, 0.7f, 0.42f, 0.44f, 0.465f, tile.Lightened(0.25f), Gold);
                Box(at, 0.6f, 0.34f, 0.465f, 0.48f, tile, tile.Darkened(0.1f), 0.09f);
                return b + hh * 0.57f;
            }
            case "pagoda":
            case "rotunda":
            {
                // 층층이 처마가 나온 동아시아 탑. pagoda 는 네모나고 높게, rotunda 는 둥글게.
                bool round = kind == "rotunda";
                int tiers = round ? 3 : 5;
                float wide = r * 0.72f;
                float step = hh * 0.15f;
                Color roofColor = round ? c : new Color("5F7480");
                Color wallColor = round ? new Color("B5483A") : c;
                var profile = new List<Vector2> { new(wide * 1.05f, b), new(wide * 1.05f, b + hh * 0.05f) };
                var colors = new List<Color> { Stone };
                float top = b + hh * 0.05f;
                for (int k = 0; k < tiers; k++)
                {
                    float w = wide * (1.0f - 0.62f * k / tiers);
                    profile.Add(new Vector2(w * 0.72f, top));
                    colors.Add(Stone);
                    profile.Add(new Vector2(w * 0.72f, top + step * 0.55f));
                    colors.Add(wallColor);
                    profile.Add(new Vector2(w * 1.02f, top + step * 0.6f));
                    colors.Add(roofColor.Darkened(0.15f));
                    profile.Add(new Vector2(w * 0.5f, top + step));
                    colors.Add(roofColor);
                    top += step;
                }
                profile.Add(new Vector2(0, top + hh * 0.07f));
                colors.Add(Gold);
                AddLathe(st, at, profile.ToArray(), round ? 16 : 4, colors.ToArray());
                return top + hh * 0.07f;
            }
            case "stadium":
                // 가운데가 낮고 둘레가 높은 그릇
                AddLathe(st, at, new[] { P(0, 0.03f), P(0.55f, 0.03f), P(1.05f, 0.2f), P(1.15f, 0.2f), P(1.15f, 0) }, 18, new[] { GrassPitch, l, d, c });
                return b + hh * 0.2f;
            case "fort":
                // 둥근 성채
                AddLathe(st, at, new[] { P(1.0f, 0), P(1.0f, 0.2f), P(1.06f, 0.2f), P(1.06f, 0.25f), P(0.6f, 0.25f), P(0.6f, 0.36f), P(0.66f, 0.36f), P(0.66f, 0.4f), P(0, 0.4f) },
                    14, new[] { c, d, l, l, c, d, l, l });
                return b + hh * 0.4f;
            case "leaning":
            {
                // 둥근 탑이 한쪽으로 기운다
                float top = b;
                for (int k = 0; k < 7; k++)
                {
                    Vector2 center = at + x * (k * r * 0.07f);
                    AddLathe(st, center, new[] { new Vector2(r * 0.4f, top), new Vector2(r * 0.4f, top + hh * 0.1f), new Vector2(r * 0.44f, top + hh * 0.1f), new Vector2(r * 0.44f, top + hh * 0.115f), new Vector2(0, top + hh * 0.115f) },
                        12, new[] { c, d, l, l });
                    top += hh * 0.115f;
                }
                return top;
            }
            case "clock":
                // 네모난 탑 위에 시계 층과 뾰족지붕
                Box(at, 0.36f, 0.36f, 0, 0.72f, l, c);
                Box(at, 0.42f, 0.42f, 0.72f, 0.86f, l, new Color("FFF6DC"));
                Box(at, 0.3f, 0.3f, 0.86f, 0.9f, d, d, 0.24f);
                return b + hh * 1.14f;
            case "bridge":
                // 두 탑과 그 사이의 다리
                foreach (float sx in new[] { -1.0f, 1.0f })
                    Box(at + x * sx * r * 0.8f, 0.2f, 0.26f, 0, 0.5f, c, sx < 0.0f ? c : d, 0.12f);
                Box(at, 1.6f, 0.2f, 0.08f, 0.12f, l, d);
                Box(at, 0.8f, 0.12f, 0.36f, 0.4f, l, c);
                return b + hh * 0.62f;
            case "pyramid":
                AddBox(st, at, x, y, r * 0.95f, r * 0.95f, b, b + 1.0f, c, c, hh * 0.34f);
                return b + hh * 0.34f;
            case "spires":
            {
                // 몸통 위로 솟은 여러 개의 뾰족탑
                Box(at, 0.9f, 0.6f, 0, 0.28f, l, c, 0.1f);
                Vector2[] spots = { new(-0.55f, -0.3f), new(0.55f, -0.3f), new(-0.2f, 0.3f), new(0.2f, 0.3f) };
                for (int k = 0; k < spots.Length; k++)
                {
                    float tall = hh * (k < 2 ? 0.78f : 1.0f);
                    AddLathe(st, at + spots[k] * r, new[] { new Vector2(r * 0.2f, b), new Vector2(r * 0.17f, b + tall * 0.62f), new Vector2(r * 0.08f, b + tall * 0.9f), new Vector2(0, b + tall) }, 8, new[] { c, d, l });
                }
                return b + hh;
            }
            case "temple":
                // 기둥이 늘어선 고전 양식 건물
                Box(at, 1.05f, 0.7f, 0, 0.04f, Stone, Stone.Darkened(0.1f));
                Box(at + y * r * 0.12f, 0.86f, 0.46f, 0.04f, 0.24f, l, c);
                for (int k = 0; k < 6; k++)
                    Box(at + x * (-0.85f + 0.34f * k) * r - y * r * 0.48f, 0.06f, 0.06f, 0.04f, 0.24f, l, l);
                Box(at, 1.0f, 0.64f, 0.24f, 0.28f, l, d, 0.1f);
                return b + hh * 0.38f;
            case "obelisk":
                Box(at, 0.5f, 0.5f, 0, 0.06f, Stone, Stone.Darkened(0.12f));
                AddLathe(st, at, new[] { P(0.2f, 0.06f), P(0.13f, 0.56f), P(0.2f, 0.57f), P(0.2f, 0.6f), P(0, 0.72f) }, 4, new[] { c, l, d, Gold });
                return b + hh * 0.72f;
            case "fountain":
                AddLathe(st, at, new[] { P(1.0f, 0), P(1.0f, 0.04f), P(0.88f, 0.04f), P(0.88f, 0.025f), P(0, 0.025f) }, 16, new[] { c, l, d, Water });
                Box(at + y * r * 0.7f, 0.8f, 0.16f, 0, 0.26f, l, c, 0.05f);
                AddLathe(st, at, new[] { P(0.2f, 0), P(0.1f, 0.12f), P(0.3f, 0.13f), P(0, 0.2f) }, 10, new[] { c, l, Water });
                return b + hh * 0.31f;
            case "wheel":
                return AddWheel(st, at, r, b, c, d);
            case "wedge":
            {
                // 세모난 땅에 선 건물
                Vector2[] tri = { at + x * r * 0.9f - y * r * 0.2f, at - x * r * 0.7f + y * r * 0.5f, at - x * r * 0.7f - y * r * 0.5f };
                AddPrism(st, tri, b, b + hh * 0.75f, l, c, 0.0f);
                AddPrism(st, Inset(tri, -3.0f), b + hh * 0.75f, b + hh * 0.79f, d, d, 0.0f);
                return b + hh * 0.79f;
            }
        }
        // tower: 반듯한 고층 건물
        Box(at, 0.55f, 0.5f, 0, 0.9f, l, c);
        Box(at, 0.58f, 0.53f, 0.3f, 0.33f, GlassDeep, GlassDeep);
        Box(at, 0.58f, 0.53f, 0.6f, 0.63f, GlassDeep, GlassDeep);
        Box(at, 0.4f, 0.36f, 0.9f, 0.97f, d, d);
        return b + hh * 0.97f;
    }

    /// 서 있는 큰 바퀴. 화면을 보고 선다. 꼭대기 높이를 돌려준다.
    private float AddWheel(SurfaceTool st, Vector2 at, float r, float b, Color c, Color d)
    {
        Vector2 x = Vector2.Right;
        Vector2 y = Vector2.Up;
        float hh = SightHeight;
        float cy = b + hh * 0.6f;
        float ro = hh * 0.5f;
        float ri = ro * 0.8f;
        const int n = 28;
        Vector3 Rim(float angle, float radius) => At(at + x * Mathf.Cos(angle) * radius, cy + Mathf.Sin(angle) * radius);
        for (int k = 0; k < n; k++)
        {
            float a0 = Mathf.Tau * k / n;
            float a1 = Mathf.Tau * (k + 1) / n;
            Vector3 o0 = Rim(a0, ro);
            Vector3 o1 = Rim(a1, ro);
            Vector3 i0 = Rim(a0, ri);
            Vector3 i1 = Rim(a1, ri);
            st.SetColor(k % 2 == 0 ? c : CoralTip);
            foreach (Vector3 v in new[] { o0, o1, i1, o0, i1, i0 }) st.AddVertex(v);
            if (k % 2 != 0) continue;
            // 바퀴살
            Vector3 hub0 = Rim(a0 + 0.03f, 4.0f);
            Vector3 hub1 = Rim(a0 - 0.03f, 4.0f);
            Vector3 rim0 = Rim(a0 + 0.03f, ri);
            Vector3 rim1 = Rim(a0 - 0.03f, ri);
            st.SetColor(d);
            foreach (Vector3 v in new[] { hub0, rim0, rim1, hub0, rim1, hub1 }) st.AddVertex(v);
        }
        foreach (float sx in new[] { -1.0f, 1.0f })
            AddBox(st, at + x * sx * r * 0.5f + y * r * 0.2f, x, y, r * 0.08f, r * 0.08f, b, cy, d, d, 0.0f);
        return cy + ro;
    }
}
