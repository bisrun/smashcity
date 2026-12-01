# SmashCity

실제 도시의 지도를 뼈대로 삼아 상상으로 꾸민 도시에서, 도로를 따라 공을 튕겨 건물을 부수는 2.5D 벽돌깨기 게임.
Godot 4(.NET판)와 C#으로 만들며 안드로이드를 먼저 내고 이후 아이폰을 지원한다.

기획서는 [docs/README.md](docs/README.md)에서 시작한다.

## 지금 상태

잠실 한 판을 플레이할 수 있다. 공이 통로를 따라 튀며 벽돌(작은 길로 둘러싸인 구획)을 부수고, 롯데월드타워가 선 벽돌을 부수면 클리어다. 공이 패들 뒤로 넘어가면 하나를 잃고, 셋을 다 잃으면 게임 오버다. 호수에 빠진 공은 둘이 되어 튀어 오르고, 덤으로 나온 공은 열 번 튕기면 사라진다. 아이템은 멀티볼, 넓은 패들, 공 폭풍, 공 +1 네 가지가 있다. 달아오른 공의 연쇄 폭발과 깨지지 않는 벽이 있다. 터짐은 아직 없다.

## 폴더 구조

```
smashcity/
├─ project.godot            Godot 프로젝트 설정
├─ export_presets.cfg       안드로이드 내보내기 설정
├─ scenes/
│  └─ main.tscn             첫 장면
├─ SmashCity.csproj / .sln   C# 프로젝트
├─ src/cs/
│  ├─ Main*.cs              첫 장면. 판의 진행, 공간 전환, 장면 구성
│  ├─ Sim.cs                2D 판정. 장면에 의존하지 않는다
│  ├─ StageData.cs  Balance.cs   스테이지 파일과 밸런스 값 읽기. 장면에 의존하지 않는다
│  ├─ SaveData.cs  SettingsData.cs  Progression.cs   기록, 설정, 성장 규칙
│  ├─ Session.cs            장면을 다시 불러도 남는 상태
│  ├─ Sfx.cs                효과음
│  ├─ render/               2.5D 화면 표현과 연출 (BoardView). 상태를 읽기만 한다
│  └─ ui/                   공간별 화면과 플레이 중 표시
├─ assets/
│  ├─ stages/<city>/<stage>/  map.json (OSM 가공) + design.json (수작업 기획과 상상)
│  ├─ balance.json          속도, 폭, 점수 같은 밸런스 값
│  ├─ stages/stages.json    도시와 스테이지의 차례
│  ├─ models/kenney/        가져온 3D 모델 (CC0)
│  ├─ fonts/                Jua 글꼴 (OFL)
│  ├─ textures/  audio/
├─ tests/
│  └─ RunTests*.cs          화면 없이 도는 테스트
├─ tools/
│  ├─ check_docs.py         기획서 점검
│  └─ stage_baker/          OSM → 스테이지 파일 변환 (지금은 실험 스크립트)
└─ docs/                    기획서
```

구조의 핵심 규칙은 두 가지다.

- 판정(`Sim.cs`)과 데이터(`StageData.cs` 등)는 장면 노드에 의존하지 않는다. 그래야 봇이 화면 없이 수천 판을 돌려 스테이지를 검증할 수 있다.
- 스테이지 데이터는 `map.json`(OSM에서 가공, ODbL 적용)과 `design.json`(아이템, 상상으로 더한 것 등 수작업)으로 나눈다. 이유는 [docs/13_data_pipeline.md](docs/13_data_pipeline.md)에 있다.

## 실행

```
godot --path .                                     # PC에서 실행. 마우스를 누른 채 움직이면 패들이 따라온다
SMASHCITY_AUTOPLAY=1 godot --path .                # 패들이 공을 따라다니는 자동 플레이
dotnet build                                       # C# 빌드
godot --headless --path . -s tests/RunTests.cs     # 테스트
```

안드로이드 단말기에서 실행하려면 Godot 내보내기 템플릿이 필요하다. 에디터의 "편집기 → 내보내기 템플릿 관리"에서 받는다.

```
godot --headless --path . --export-debug Android build/smashcity.apk
adb install -r build/smashcity.apk
```

## 데이터와 에셋의 출처

지도 데이터 © OpenStreetMap contributors, ODbL. `assets/stages/` 아래의 `map.json`은 OpenStreetMap 데이터를 가공한 것이다.

나무, 덤불, 꽃, 바위, 카누, 수련, 조각상, 파라솔, 차, 가로등 모델은 Kenney(www.kenney.nl)의 Nature Kit, City Kit (Commercial), City Kit (Roads), Car Kit, Watercraft Kit에서 가져왔다. 모두 CC0.

글꼴은 Jua다. SIL Open Font License 1.1 (`assets/fonts/OFL.txt`).

## 맵 에디터

스테이지를 눈으로 보고 기획(`design.json`)을 고치는 PC용 도구다.

```
python3 tools/map_editor/server.py     # 브라우저에서 http://127.0.0.1:8765
```

쓰는 법은 `docs/13_data_pipeline.md`에 있다.
