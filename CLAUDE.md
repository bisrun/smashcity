# SmashCity 작업 규약

OSM 지도를 뼈대로 삼아 상상으로 꾸민 도시에서 하는 2.5D 벽돌깨기 게임이다. 도로가 공의 통로이고 건물이 벽돌이다. 이 파일은 이 저장소에서 작업하는 AI와 사람이 따르는 규약의 단일 출처다.

## 먼저 읽을 것

- 기획서 목차: `docs/README.md`
- 무엇이 정해졌고 무엇이 열려 있는지: `docs/90_decision_log.md`
- 용어: `docs/91_glossary.md`

작업과 관련된 기획 문서를 읽고 시작한다. 기획서에 없는 규칙을 코드에서 새로 만들지 않는다. 필요하면 기획서에 [제안]으로 먼저 적는다.

## 기획 상태를 지킨다

기획서의 모든 항목에는 상태가 붙어 있다.

- **[확정]**: 그대로 구현한다. 바꿔야 할 이유가 보이면 구현하지 말고 사용자에게 알린다.
- **[제안]**: 구현해도 되지만 값과 동작을 바꾸기 쉽게 만든다. 숫자는 데이터 파일에 둔다.
- **[미결정]**: 한쪽으로 정해진 것처럼 구현하지 않는다. 프로토타입에서 비교해야 하는 항목이면 양쪽을 전환할 수 있게 만들고, 아니면 사용자에게 묻는다.

사용자가 무언가를 정하면 `/decide`로 기록한다. 해당 문서의 상태 표기와 결정 기록을 함께 고쳐야 하기 때문이다. 사용자의 결정과 AI의 의견을 섞어 적지 않는다. 사용자가 말한 것만 [확정]이다.

## 구조 규칙

폴더 구조는 `README.md`에 있다. 구조에서 지켜야 하는 규칙은 다음과 같다.

- **판정과 렌더를 나눈다.** 판정(`src/cs/Sim.cs`)과 데이터(`src/cs/StageData.cs`, `Balance.cs`, `SaveData.cs` 등)는 장면에 의존하지 않는다. `RefCounted`를 상속하고 `Node`, 장면 트리, 렌더링과 입력 API를 쓰지 않는다. 판정 결과에 영향을 주는 계산(충돌, 점수, 아이템 효과, 터짐 판정)은 판정 쪽에 둔다. 그리는 쪽(`src/cs/render`, `src/cs/ui`)은 상태를 읽고 이벤트를 받아 그리기만 한다. 봇 검증과 리플레이가 이 분리에 의존한다.
- **판정은 결정적이다.** 같은 입력이면 같은 결과가 나와야 한다. sim 안에서 실제 시각이나 시드 없는 난수를 쓰지 않는다.
- **밸런스 값은 데이터에 둔다.** 속도, HP, 점수, 지속 시간을 코드에 숫자로 쓰지 않는다.
- **스테이지 데이터는 두 파일이다.** `map.json`은 OSM에서 자동 생성하고 손으로 고치지 않는다. 수작업 내용은 `design.json`에만 쓴다. OSM 라이선스(ODbL)의 공개 의무가 수작업 부분으로 번지지 않게 하려는 것이다.
- **뼈대는 실제, 그 위는 상상이다.** 큰 도로, 물, 랜드마크의 자리는 실제 지도를 따른다. 색, 건물 모양, 숲, 지도에 없는 도시 아이템은 지어내도 된다(`docs/03_map_conversion.md`). 지어낸 것은 `design.json`에만 두고 `map.json`에는 넣지 않는다.
- **보호하는 시설은 없다.** 종교시설, 추모시설, 병원, 문화재도 부술 수 있다(2026-11-25 사용자 결정, `docs/03_map_conversion.md`). 굽는 도구의 `PROTECT`를 꺼 둔 상태다.

엔진은 Godot 4의 .NET판(개발 PC는 4.7.2, `/Applications/Godot_mono.app`)이다. 일반판으로는 이 프로젝트를 돌릴 수 없다. `godot` 명령은 .NET판을 가리킨다.

언어는 C#이다(2026-11-30 사용자 결정으로 GDScript에서 옮겼다). GDScript 파일은 남아 있지 않다.

- 코드는 `src/cs/` 아래에 둔다. 네임스페이스는 `SmashCity`이고 화면은 `SmashCity.Ui`, 그리는 쪽은 `SmashCity.Render`다.
- 편집은 Rider, 빌드는 `dotnet build`(.NET SDK 8 이상, 안드로이드 내보내기는 9)다.
- 이름은 C# 관례를 따른다. 공개 멤버는 `PascalCase`, 비공개 필드는 `_camelCase`.
- 긴 클래스는 `partial`로 파일을 나눈다(`BoardView.*.cs`, `Main.*.cs`).
- 화면 없이 도는 도구(`tests/RunTests.cs`, `tools/difficulty/Measure.cs`)는 `_Initialize` 안에서 `Quit`을 부르지 않는다. 엔진이 정리 도중에 비정상 종료한다. 첫 `_Process`에서 끝낸다.

## 검증

작업을 마쳤다고 말하기 전에 `/verify`를 실행한다. 아래 네 가지를 돌린다.

```
dotnet build
godot --headless --path . --import
godot --headless --path . -s tests/RunTests.cs
python3 tools/check_docs.py
```

- 첫 줄은 C#을 빌드한다. 경고와 오류가 없어야 한다. 둘째 줄은 스크립트 오류를 잡는다. 출력에 `ERROR`나 `SCRIPT ERROR`가 없어야 한다.
- 코드를 바꿨으면 테스트를 붙인다. `tests/RunTests.*.cs`에 메서드를 더하고 `tests/RunTests.cs`의 목록에 넣는다.
- 화면이 바뀌는 변경이면 직접 본다. `SMASHCITY_SHOT=<저장할 경로.png> godot --path . --resolution 540x1200`을 실행하면 창이 잠깐 떴다가 화면을 저장하고 닫힌다. 앞에 `SMASHCITY_SCREEN=<title, login, nickname, menu, regions, map, ready, pause, crew, trophies, ranking, settings, dev>`을 붙이면 그 공간을 띄운다.
- 단말기 확인은 `godot --headless --path . --export-debug Android build/smashcity.apk` 뒤 `adb install -r build/smashcity.apk`로 한다. 내보내기 템플릿이 설치되어 있어야 한다. Gradle 빌드를 쓴다. `android/build/`가 없으면(저장소를 새로 받았을 때) 내보내기 명령에 `--install-android-build-template`를 붙여 한 번 만든다. 그 폴더와 그 안의 `google-services.json`은 커밋하지 않는다.
- 문서만 바꿨어도 `check_docs.py`는 돌린다. 스테이지 번호나 파일 이름을 바꾸면 다른 문서의 링크와 표가 낡는다.
- 실패하면 원인을 조사한다. 테스트를 끄거나 건너뛰어 통과시키지 않는다.
- 실제 지도 데이터나 기기에서 확인하지 않은 숫자는 문서에 "확인 전"이라고 적는다.

## Git

- 원격: `https://github.com/bisrun/smashcity.git`
- `main`에 직접 커밋하지 않는다. `feat/`, `docs/`, `chore/` 접두어를 붙인 브랜치에서 작업한다.
- `main`에 합치는 일은 사용자의 허락을 받고 한다(2026-11-24 사용자 지시). 작업이 끝나면 브랜치를 올리고, 합쳐도 되는지 묻는다.
- 커밋은 작게 나누고, 메시지는 영어 접두어와 한국어 요지로 쓴다. 예: `docs: 판 크기 기준 변경`.
- 키와 토큰은 `.env`에만 둔다. `.env.example`만 커밋한다.
- OSM 원본 추출본은 커밋하지 않는다(`tools/stage_baker/.cache/`).

## 하네스 구성

`.claude/` 아래에 이 프로젝트 전용 도구가 있다. 범용 도구는 두지 않고, 이 게임에서 반복되는 일만 담는다.

| 종류 | 이름 | 언제 쓰나 |
|---|---|---|
| 스킬 | `/decide` | 사용자가 미결정 항목을 정했을 때 |
| 스킬 | `/new-stage` | 새 스테이지 기획서를 만들 때 |
| 스킬 | `/verify` | 작업을 마치기 전 |
| 에이전트 | `doc-keeper` | 기획서를 여러 개 고친 뒤 문서 간 어긋남을 찾을 때 |
| 에이전트 | `stage-designer` | 스테이지 기획서 초안을 쓰거나 검토할 때 |
| 에이전트 | `rule-reviewer` | 게임 코드 변경이 기획과 구조 규칙에 맞는지 볼 때 |

새 도구는 같은 일을 세 번쯤 손으로 한 뒤에 추가한다.
