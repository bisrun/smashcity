using System;
using System.Collections.Generic;
using Godot;

namespace SmashCity.Render;

/// 호수의 꾸밈과 길 위를 달리는 차. 모두 그림일 뿐이고 판정과는 무관하다.
public partial class BoardView
{
    /// 길 위를 달리는 차 한 대.
    private sealed class Car
    {
        public CarRoad Road;
        /// 길의 처음부터 온 거리
        public float D;
        public float Speed;
        /// 가는 방향. 1 또는 -1
        public float Way;
        /// 차 모델의 번호와, 그 모델 묶음 안에서의 자리
        public int Kind;
        public int Slot;
    }

    private readonly List<Car> _cars = new();
    private readonly List<MultiMeshInstance3D> _carBatches = new();

    /// 호수를 꾸민다. 물가 가까이에 수련을 띄우고 물 한가운데에 카누를 몇 척 둔다. 통로가 지나는 자리는 비운다.
    private void BuildLakeDecor()
    {
        SurfaceTool st = Begin();
        int lily = 0;
        int canoe = 0;
        for (int li = 0; li < _stage.Lakes.Length; li++)
        {
            Vector2[] ring = _stage.Lakes[li];
            Rect2 box = Bounds(ring);
            for (int i = 0; i < 900; i++)
            {
                int h = Hash(li * 977 + i, 13, 57);
                Vector2 at = box.Position + new Vector2(h % 1000 / 1000.0f, (h >> 10) % 1000 / 1000.0f) * box.Size;
                if (!Geometry2D.IsPointInPolygon(at, ring) || CellAt(at) >= 0) continue;
                bool onRoad = false;
                foreach (Vector2[] c in _stage.Corridors)
                    if (Geometry2D.IsPointInPolygon(at, c)) onRoad = true;
                if (onRoad) continue;
                float shore = ClosestOnRing(ring, at).DistanceTo(at);
                if (shore > 14.0f && shore < 46.0f && lily < 46)
                {
                    Model model = ModelLibrary.Pick(ModelLibrary.Lilies, h >> 5);
                    if (model == null) continue;
                    AddModelWide(st, model, at, 0.7f, 13.0f + (h >> 7) % 8, h);
                    lily++;
                }
                else if (shore > 60.0f && canoe < 5 && (h >> 3) % 9 == 0)
                {
                    Model model = ModelLibrary.Pick(ModelLibrary.Canoes, h);
                    if (model == null) continue;
                    AddModelWide(st, model, at, 0.7f, 34.0f, h);
                    canoe++;
                }
            }
        }
        AddMesh(st, true);
    }

    /// 차 모델을 한 번에 여러 대 그릴 수 있는 메시로 바꾼다. 길이가 length 가 되게 하고 앞뒤가 Z축을 따르게 한다.
    private ArrayMesh CarMesh(Model model, float length)
    {
        bool turn = model.Half.X > model.Half.Y; // 길이가 X축을 따르는 모델은 돌려 놓는다
        float scale = length / Math.Max(0.0001f, 2.0f * Math.Max(model.Half.X, model.Half.Y));
        SurfaceTool st = Begin();
        for (int i = 0; i < model.Points.Length; i++)
        {
            st.SetColor(model.Colors[i]);
            Vector3 v = model.Points[i] * scale;
            st.AddVertex(turn ? new Vector3(-v.Z, v.Y, v.X) : v);
        }
        st.GenerateNormals();
        return st.Commit();
    }

    /// 차를 길 위에 흩어 놓는다. 차 모델마다 한 묶음으로 만들어 한 번에 그린다.
    private void SpawnCars()
    {
        _cars.Clear();
        _carBatches.Clear();
        if (_carRoads.Count == 0) return;
        var meshes = new List<Mesh>();
        foreach (string name in ModelLibrary.Cars)
        {
            Model model = ModelLibrary.Get(name);
            if (model != null) meshes.Add(CarMesh(model, 21.0f));
        }
        // 모델을 읽지 못하면 상자로 대신한다
        if (meshes.Count == 0) meshes.Add(new BoxMesh { Size = new Vector3(9.0f, 6.0f, 17.0f) });
        var counts = new int[meshes.Count];
        for (int i = 0; i < CarCount; i++)
        {
            int h = Hash(i, 71, 5);
            CarRoad road = _carRoads[h % _carRoads.Count];
            int kind = (h >> 19) % meshes.Count;
            _cars.Add(new Car
            {
                Road = road,
                D = (h >> 4) % 1000 / 1000.0f * road.Total,
                Speed = 55.0f + (h >> 9) % 60,
                Way = (h >> 15) % 2 == 0 ? 1.0f : -1.0f,
                Kind = kind,
                Slot = counts[kind]++,
            });
        }
        for (int k = 0; k < meshes.Count; k++)
        {
            var node = new MultiMeshInstance3D
            {
                Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = meshes[k], InstanceCount = counts[k] },
                MaterialOverride = new StandardMaterial3D
                {
                    VertexColorUseAsAlbedo = true,
                    VertexColorIsSrgb = true,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    Roughness = 1.0f,
                },
            };
            AddChild(node);
            _carBatches.Add(node);
        }
        MoveCars(0.0f);
    }

    public override void _Process(double delta)
    {
        if (_cars.Count > 0) MoveCars((float)delta);
    }

    /// 차를 길을 따라 움직인다. 끝에 닿으면 반대 차선으로 돌아온다.
    private void MoveCars(float delta)
    {
        foreach (Car car in _cars)
        {
            CarRoad road = car.Road;
            float d = car.D + car.Speed * car.Way * delta;
            if (d > road.Total - 6.0f || d < 6.0f)
            {
                car.Way = -car.Way;
                d = Math.Clamp(d, 6.0f, road.Total - 6.0f);
            }
            car.D = d;
            Vector2 p = Along(road.Points, road.Lengths, d);
            Vector2 dir = (Along(road.Points, road.Lengths, d + 3.0f * car.Way) - p).Normalized();
            if (dir == Vector2.Zero) continue;
            Vector2 at = p + new Vector2(dir.Y, -dir.X) * road.Lane;
            // 지도 좌표의 방향을 장면 좌표로 옮긴다
            Basis basis = Basis.LookingAt(new Vector3(dir.X, 0.0f, -dir.Y), Vector3.Up);
            _carBatches[car.Kind].Multimesh.SetInstanceTransform(car.Slot, new Transform3D(basis, At(at, RoadLift + 0.4f)));
        }
    }
}
