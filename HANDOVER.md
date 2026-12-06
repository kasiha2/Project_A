# Anathema 인수인계 (HANDOVER)

다른 도구(Claude Code, Gemini CLI, Antigravity 등)로 이어서 작업할 때 가장 먼저 읽는 문서다.
기획 전체와 작업 규칙은 `CLAUDE.md`에 있다. 이 문서는 **지금 어디까지 왔고 다음에 무엇을 할지**만 적는다.
세션을 마칠 때마다 맨 아래 "작업 기록"에 한 덩어리를 추가하고 "지금 상태"와 "다음 할 일"을 고친다.

마지막 갱신: 2026-12-06 저녁 (Claude Code, 다음은 Antigravity에서 이어감)

---

## 꼭 지킬 것 (요약, 자세한 것은 CLAUDE.md "작업 규칙")

- 사용자와는 **한국어**로 대화한다.
- 기획 결정(메커니즘, 수치, 설정)은 임의로 바꾸지 않는다. 정하지 않은 세부는 기존 기획에 맞춰 만들고 **"초안"**이라고 표시한다.
- 사용자 판단이 필요 없는 일은 묻지 않고 이어서 하고, 끝에 한 번에 보고한다 (사용자는 시간이 부족하다).
- **커밋·푸시** (12-06 재개): 제출 요건이 GitHub **Public** 저장소(빌드와 같은 버전)라서 작업 단위마다 커밋하고 `origin main`(github.com/kasiha2/Project_A)에 푸시한다. 날짜는 꾸미지 않는다. 메시지는 한국어, 끝에 `Co-Authored-By` 줄.
- 테스트: 새로 만든 테스트와 일부러 바꾼 동작의 테스트만 돌린다. 전체 테스트는 사용자가 요청할 때만.
- 실제 종교를 연상시키는 상징(십자가, 육각별, 메노라 등)은 쓰지 않는다. 교단 상징은 "원 안에 일곱 별을 지그재그로 이은 별자리"뿐.
- 최종 마무리는 **2026-12-08 전후**(정확한 마감은 사이버캠퍼스 확인). 제출물: 빌드 + GitHub Public 저장소 + 보고서(양식 5항목).

## 환경

- Unity 6.6 (6000.6.0f1), URP 2D. 프로젝트 `D:\Edu\Anathema`.
- Claude Code는 MCP for Unity로 에디터를 조작한다(`http://127.0.0.1:8080/mcp`). **MCP가 없는 도구**라면 아래 메뉴를 사용자에게 눌러 달라고 하거나, 스크립트만 고치고 Unity가 다시 컴파일하게 둔다.
- 플레이 버튼은 늘 타이틀(메인 메뉴)부터 시작한다. 스테이지를 바로 시험하려면 메뉴 `Anathema > Play From Title`을 끈다.
- 파이썬(그림 정리): numpy, Pillow, scipy, opencv 설치되어 있음.

### 자주 쓰는 Unity 메뉴

| 메뉴 | 하는 일 |
|---|---|
| `Anathema > Build All Scenes` | 모든 씬을 빌더 코드로 다시 만든다 (씬 파일은 빌더가 정본) |
| `Anathema > Build Stage N Scene` | 그 스테이지만 다시 만든다 |
| `Anathema > Art > Build Hero Sprites` | `Assets/Art/Hero` → `Resources/HeroSprites` |
| `Anathema > Art > Build Enemy Sprites` | `Assets/Art/...` → `Resources/EnemySprites/*`, `Resources/EnemySpriteLibrary` |
| `Anathema > Art > Build Stage Themes` | `Assets/Art/Terrain, BG, Props` → `Resources/StageThemes/*` |
| `Anathema > Play From Title` | 플레이를 타이틀부터 시작 켜기/끄기 |
| `Anathema > Build Windows Player` | 제출용 빌드 → `Builds/Anathema/Anathema.exe` |

### 그림 파이프라인

1. 사용자가 Gemini(Nano Banana)로 뽑은 시트를 `ClaudeWorkingSpace/`에 넣는다 (받은 이름 그대로 → 번호_내용_버전으로 이름을 바꾼다).
2. `python Tools/sprite_pipeline.py <작업이름>` (예: `hero`, `bandit`, `forest`, `kingdom`, `props`). 칸 자르기, 마젠타 배경 지우기, 워터마크 지우기, 축소(1칸=32px), 발 기준 배치.
3. Unity가 가져오면 `Assets/Editor/ArtImporter.cs`가 설정을 맞춘다 (PPU 32, Point, 피벗).
4. 위의 `Anathema > Art > ...` 메뉴로 런타임 에셋을 채운다.
- 프롬프트 요령과 웹/안티그래비티 차이는 CLAUDE.md "스프라이트 제작".

---

## 다른 도구(Antigravity 등)로 이어갈 때 먼저 볼 것

- 사용자는 Claude Code 토큰이 모자라서 12-06 저녁부터 **Antigravity**에서 이어간다. 이 문서와 `CLAUDE.md`(기획·규칙 전체)를 먼저 읽는다.
- **제출에 필요한 것은 다 되어 있다.** 남은 것은 사용자가 직접 할 제출과 "시간이 남으면" 목록뿐이다. 큰 구조 변경은 하지 않는다(마감 직전).
- 코드를 고쳤다면 순서: 고친 기능 관련 테스트만 실행 → 커밋 → 푸시 → **빌드 다시**(빌드와 저장소 버전이 같아야 한다는 제출 요건).
- Unity 에디터 연결 도구(MCP for Unity)가 없으면 아래 "Unity를 명령줄로 다룰 때"대로 배치 모드를 쓴다. 이때 Unity 에디터는 꺼져 있어야 한다.
- 씬 파일(`Assets/Scenes/*.unity`)은 손으로 고치지 않는다. 빌더 코드(`Assets/Editor/Stage*Builder.cs`, `SceneKit.cs`)를 고친 뒤 `GameScenesMenu.BuildAll`로 다시 만든다.
- 커밋에 넣지 않는 것: `Assets/Settings/UniversalRP.asset`, `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset`, `ProjectSettings/UnityConnectSettings.asset`(에디터가 저절로 바꾼 것, 12-06 이전부터 수정 상태로 남아 있음), 강의 문서와 보고서(`*.docx`, .gitignore에 있음), `Builds/`.

## 지금 상태 (2026-12-06 저녁)

게임 내용, 그림, 소리(초안), 제출용 빌드, README, 보고서까지 다 있다. 사용자가 플레이 테스트를 해서 **전부 문제없다**고 했다(12-06). 컴파일 오류 없음. GitHub에 모두 푸시됨.

### 제출물
- **빌드**: `Builds/Anathema/Anathema.exe`(162 MB, Windows 64비트, `Builds/`는 git에서 뺌). 마지막 커밋과 같은 버전. 폴더를 통째로 압축해 낸다(exe만 내면 안 됨).
  - 만드는 법: 메뉴 `Anathema > Build Windows Player`, 또는 배치 모드 `-executeMethod BuildGame.Windows`.
- **저장소**: https://github.com/kasiha2/Project_A (Public, 기본 브랜치 main).
- **보고서**: `ClaudeWorkingSpace/04_기말프로젝트_최종보고서_윤문.docx`(양식 02 기반, 3쪽). 03은 그 전 초안. 04는 humanize-korean으로 문장을 다듬고 키보드로 칠 수 없는 특수문자(·, →, ①, — 등)를 모두 뺀 것. **사용자가 할 일: 제목줄 학번 칸에 이름(김수빈)이 잘못 들어가 있어 학번으로 고치기.** 강의 문서 두 개(`01_...평가안내.docx`, `02_...양식.docx`)는 프로젝트 최상위에 있고 저장소에는 넣지 않는다.
- **README.md**: 실행 방법, 빌드 방법, 조작, 폴더 구조, AI 활용과 외부 자료.
- 제작진 화면 이름: 김수빈(`TitleScreen.DrawCredits`).
- 마감: 강의 문서에 날짜가 없다. 사용자가 사이버캠퍼스에서 확인(15주차, 2026-12-08 전후로 예상).

### 테스트
- 12-06 전체 테스트(84개): 83 통과, 1 실패(`DebuffTests.Thief_FleesThenCowersAtTheDeadEnd`: 도둑이 시작 전에 움직여 찾는 범위를 벗어남 → 테스트만 고쳐 통과). 그 뒤 바꾼 것은 관련 테스트만 돌려 통과(Stage1~4 23개, 방패 6개, 도둑).

### Unity를 명령줄로 다룰 때 (12-06은 MCP가 내내 안 됐다)
- Unity 경로 `D:\Edu\Unity Hub\Hub\Editor\6000.6.0f1\Editor\Unity.exe`. **에디터를 끈 상태**에서, 한 번에 하나만 돌린다.
  - 컴파일 + 씬 다시 만들기: `-batchmode -quit -projectPath "D:\Edu\Anathema" -executeMethod GameScenesMenu.BuildAll -logFile x.log` → 로그에서 `error CS` 검색.
  - 빌드: `-batchmode -quit -projectPath "D:\Edu\Anathema" -executeMethod BuildGame.Windows -logFile build.log` → 로그에 `[Anathema] Build Succeeded`.
  - 테스트: `-batchmode -runTests -testPlatform PlayMode -testFilter "Class;Class.Method" -testResults r.xml -logFile x.log` (`-quit` 없이). 결과는 r.xml의 `<test-run ... passed= failed=>`.
- 배치 모드가 `ProjectSettings/ProjectSettings.asset`의 정의 기호를 바꿔 놓는다 → 끝나면 `git checkout -- ProjectSettings/ProjectSettings.asset`.
- PowerShell에서 실행: `Start-Process -FilePath $unity -ArgumentList @(...) -PassThru -Wait`.

### 소리 (12-06, 초안)
- `Tools/sfx_gen.py`(numpy, scipy)로 합성 → `Assets/Resources/Sfx`(29종), `Assets/Resources/Music`(title, field, boss). 다시 만들려면 `python Tools/sfx_gen.py`.
- `Sfx.Play("이름", 음량)`(`Assets/Scripts/Core/Sfx.cs`). 배경음은 씬 이름으로(`Sfx.MusicFor`). AudioListener도 이 오브젝트가 가진다(씬 카메라에는 없음, 이것 때문에 처음에 소리가 안 났다).
- 소리 크기를 바꾸려면 호출하는 곳의 음량 인자, 음색은 `sfx_gen.py`의 해당 함수.

### 알려진 문제 (작음, 안 고쳐도 제출 가능)
- 숲 배경 가까운 층(나무줄기)이 큼, 보물 더미·독서대 가장자리의 옅은 보랏빛, 작살 밧줄은 도형, 손에 든 도끼 위치.
- 빌드를 960x540 창 모드 인자로 한 번 실행했다. 작은 창으로 뜨면 게임 설정에서 화면 모드·해상도를 바꾼다.
- 마감 전에는 안 하기로 한 정리(위험): 수장 공통 함수 합치기, 투사체·금화 풀링, Debuff<T> 제네릭, 이름으로 자식 찾기 등.

## 다음 할 일

1. (사용자) 보고서 학번 고치기 → 마감 확인 → 빌드 폴더 압축, 저장소 주소, 보고서 제출.
2. (시간이 남으면, 모두 선택) 연출(수장 등장·처치, 클리어 화면), 손에 든 도끼 위치, 숲 배경 나무줄기 크기, 작살 밧줄 그림, 소리 크기·음색 조정. 하나 끝낼 때마다 테스트 → 커밋 → 푸시 → 빌드.

사용자가 아직 답하지 않은 것(제출과 무관): 검 글귀(지금 추천안 IUSTITIA ULTRA LEGEM이 들어가 있음), 헌금함 설정, 바이킹 스테이지, 대검 무기화, 패링 0.3초가 너무 쉬운지.

---

## 작업 기록

### 2026-12-06 (Claude Code)
- 강의 문서 두 개 확인: 제출은 빌드 + GitHub Public 저장소(빌드와 같은 버전) + 보고서. 평가는 수행과 이해 20, 완성도 70, 보고서 10. AI 사용 가능, 빌린 것과 직접 바꾼 것을 구분해 밝힌다.
- GitHub CLI 설치(사용자가 로그인). 11-24 이후 작업을 주제별 5개 커밋으로 사후 정리(날짜 그대로, 메시지에 원래 작업 날짜). 저장소 Public, 기본 브랜치 main.
- /simplify, /code-review로 게임 로직 점검 → 고친 것: 족쇄 사슬이 굵은 띠로 보임(가운데 고리 하나만, `HeroSprites.ChainLink`), 사슬 테두리 잔상, 도끼를 회수한 뒤 Q가 허공에서 벽 충돌, 땅 위 벽에서 사슬이 관절 없이 통과(`AxeChain.PickCorner`), 해상도를 번호로 저장, 테두리 중복, 등불 순서, 죽은 코드, 매 프레임 할당(OnGUI 글자·스타일, 조작 설명, 구간 안내, 금화 글자).
- 스테이지 배치 초안: 문 가벽 폭 2.2칸(`SceneKit.DoorWidth`), 스테이지 3 끝 성 정문(`S3_CastleGate`, 폭 3)을 부숴야 돌파, 동굴 안 땅은 동굴 무늬·성벽과 망루는 성벽 무늬(`StageSkin`), 단장 2페이즈 봉인진을 굵은 띠 + 차오르는 빛의 벽으로(`RitualCircle`).
- 소리 초안: `Tools/sfx_gen.py`로 효과음 29종·배경음 3곡 합성 → `Resources/Sfx`, `Resources/Music`. `Sfx.Play(이름)`, 배경음은 씬 이름으로(`Sfx.MusicFor`). 붙인 곳은 커밋 26d92a5 메시지 참고.
- 스테이지 카메라 세로 17칸(`SceneKit.StageOrthoSize` 8.5), 시험 필드는 14칸 그대로.
- 빌드 메뉴(`BuildGame`), README, 보고서 초안.
- 사용자 플레이 테스트에서 소리가 전혀 안 남 → 모든 씬에 AudioListener가 없었다(씬 빌더가 카메라를 코드로 만들며 안 붙임). `Sfx` 오브젝트에 붙여 해결.
- 사용자가 플레이 테스트 전부 문제없음을 확인.
- 보고서: 사용자가 노란 칸과 표현을 손본 03을 humanize-korean(light 경로, 변경률 3.2%)으로 다듬고 특수문자를 모두 키보드 문자로 바꿔 04로 저장. 학번 칸에 이름이 들어가 있어 사용자에게 알림.
- 제작진 화면 이름을 "제작자"에서 "김수빈"으로. 빌드 다시 함(오류 0).
- 사용자가 토큰 부족으로 이후 작업은 Antigravity에서 이어가기로 함 → 이 문서 맨 위 "다른 도구로 이어갈 때" 작성.

### 2026-12-01 (Claude Code)
- 타이틀: 주인공을 왼쪽(화면 폭 20%)으로 옮김. 숲 배경의 나무줄기 층은 그림 위쪽이 잘려 있어서, 위 끝이 화면 밖(-12%)으로 나가게 키움(`TitleScreen.DrawBackground`).
- 새 그림 19 로고(`19_title_logo.png`), 20 UI 시트(`20_ui_kit.png`) → `python Tools/sprite_pipeline.py ui` → `Assets/Resources/UI/*` (UI는 그림 1픽셀 = 1080p 3픽셀, 로고는 2픽셀).
- UI 그림 적용(`UiKit.Art/Frame/Icon/Panel/Highlight/Header/Bar`, 9-slice 테두리는 `UiKit.Border`): 메뉴 버튼(쇠판, 고르면 붉은 빛 + 양옆 도끼), 창(조작법·제작진·설정·키 변경·구간 안내 상자), 확인 창·일시정지 창(dialog), 창 제목 판, 키 입력 대기 틀, 수장 체력 막대. 그림이 없으면 예전 사각형.
- 소품 그림을 `Assets/Art/Props` → `Assets/Resources/Props`로 옮김(.meta째, GUID 유지. `ArtBuilder.Art`도 맞춤). `PropArt`로 이름으로 불러 씀: 금화(돌며 반짝임, 예전 마름모가 사슬 관절처럼 보이던 것), 보따리(도둑·바르텔·떨어진 보따리), 투사체(`EnemyData.projectileArt`: 궁수·석궁 화살, 사냥꾼 작살, 연막 엘리트·도둑 연막탄, 세룬 약병, 바르텔 동전. 마법 구체는 그대로), 중압 돌판(등에 비스듬히), 작살 머리, 처형인의 대검.
- 컴파일 오류 없음. 타이틀, 설정, 구간 안내 상자(글 길이에 맞춰 높이), 금화, 투사체, 수장 체력 막대를 화면으로 확인함. 일시정지·확인 창·대검·돌판·작살 머리는 화면 확인 안 함.
- 소품을 옮긴 뒤 내용이 같은 그림은 다시 가져오지 않아 피벗이 안 바뀌었다 → Props, UI 폴더를 강제로 다시 가져옴. 새 그림을 넣을 때도 피벗이 이상하면 다시 가져오기.
- 사용자 피드백(`ClaudeWorkingSpace/feedback`) 반영: ① 스테이지 3 성 외벽이 땅 끝(200) 밖으로 걸쳐 있던 것 → 성문 앞 땅을 214까지 ② 왕국에서 현상금 표식으로 산적이 몰려오던 것 → `StageFlow.bountyGrunt`(스테이지 3·4는 `S3_BountyKnight`), `BountyDebuff.SpawnGrunt`가 Awake 전에 데이터를 바꿔 끼움 ③ 키 변경 목록이 창 밖으로, 제작진 글이 창 밖으로 → 줄 수·창 크기·왼쪽 정렬 ④ 해상도 목록이 주사율마다 겹쳐 있던 것 → `GameSettings.Resolutions`(크기별 하나) ⑤ 기본 도형이던 디버프·투사체 → 21번 그림.
- 21 디버프 그림 → `python Tools/sprite_pipeline.py debuff_fx` → `Resources/Props/fx_*`. 현상금 밀랍 봉인, 봉쇄 띠(Tiled로 몸 너비만큼 + 매듭), 족쇄 말뚝·발목 고리, 족쇄 사슬은 주인공 사슬 고리를 붉게, 등불, 연기(`Effects.SmokePuffs`), 마법 투사체는 도는 문양(`fx_rune`, 단장 봉인 선고는 `fx_rune2`), 봉인진 문양. 서리는 얼음 조각 사각형 4개 중 1개만 숨기던 버그 → 모두 숨김(얼음 도끼 그림).
- 설정: 화면 모드·해상도는 빌드에서만 적용(에디터에서는 일부러 안 함, `#if !UNITY_EDITOR`). 수직 동기화·전체 음량·흔들림·안내는 어디서나. 빌드해서 확인은 아직.
- 공격 판정 상자(빨간 상자 등)는 숨김: `Effects.Hitbox`는 `Effects.ShowHitboxes`(기본 false)일 때만 그린다. 적 근접 공격과 방패·주먹 공격은 대신 짧은 베기 자국.
- 패링: 창 0.18 → 0.3초, 패링 중에는 뒤에서 온 공격도 그쪽으로 돌아 받아친다(마우스 쪽을 보다 붙은 적을 등지던 문제). Build All Scenes로 씬 값 갱신. 새 테스트 + 패링·가드 테스트 3개 통과.
- 테스트가 시작되지 않던 원인: `PlayFromTitle`이 테스트 실행기의 플레이까지 타이틀로 덮었다 → 열린 씬이 테스트 임시 씬이면 덮지 않음. 테스트가 "did not start"로 실패하면 에디터가 플레이 중에 멈춰 있는지 보고 Stop 후 다시.
- 도끼가 지형에 끼어 돌아오지 못하던 버그(스테이지 3 망루가 성벽 위에 얹힌 이음매): `AxeChain`이 두 지형의 모서리를 번갈아 프레임마다 관절로 추가해 수천 개가 되고, 회수 때 그걸 한 프레임 8개씩 되밟느라 멈춰 보였다. 관절 6개 상한·중복 금지·지형 속 모서리 금지. `Axe` 안전장치(박힌 곳 사라짐/지형 속 묻힘 → 회수, 2초 넘게 돌아오는 중 → 손으로). 테스트 `AxeTerrainProbeTests` 2개(고치기 전엔 실패, 고친 뒤 통과) + 도끼·관절 테스트 7개 통과.
- 어두운 배경에서 화살·사슬이 묻히던 것: `PropArt.Outline`(조명을 받지 않는 재질 `Resources/Materials/SpriteUnlit` + 흰 실루엣 `<이름>_sil`을 1픽셀씩 네 방향으로 깔아 밝은 테두리). 실루엣은 `python Tools/sprite_pipeline.py silhouettes`. 투사체 전부, 족쇄 사슬(붉은 테두리)·말뚝·발목 고리, 등불에 씀. 동굴에서 화면으로 확인함.
- 21 디버프 그림(`21_debuff_fx.png`) 정리 기록: 쓸 칸: 현상금 표식, 봉쇄 띠(곧은 조각·매듭, 문양이 R처럼 보여 덮을 것), 족쇄 고리(R 문양 덮기)·말뚝, 붉은 사슬 고리, 밧줄, 등불, 연기 둘, 문양 B·C. 버릴 칸: 얼음(이미 `Hero/axe_frost` 있음, 서리 디버프가 아직 사각형이라 이걸로), 빛기둥(번짐), 문양 A(X 모양), 일곱 별(시계처럼 보임 → UI 구분선의 것을 씀).
- 코드 점검(최적화·확장성·객체지향)만 하고 바꾸지 않음. 결과는 위 "코드 점검 결과". 커밋 정리 방식과 AI 활용 범위 문서는 제안만 하고 사용자 결정 대기.

### 2026-11-30 (Claude Code)
- 스프라이트 진행 방식 확정: Claude가 Nano Banana 프롬프트를 하나씩 주고, 사용자가 뽑아 `ClaudeWorkingSpace`에 넣으면 확인. 17장 + 걷기·달리기 1장.
- 그림 정리 파이프라인(`Tools/sprite_pipeline.py`), 가져오기 설정(`ArtImporter`), 런타임 에셋 빌더(`ArtBuilder`).
- 주인공·적·수장·스테이지에 그림 적용, 등급 크기 반영 후 씬 재생성.
- 실수와 교훈: 가져오기 설정이 기존 흰 사각형(`Assets/Art/Placeholder`)까지 바꿔 지형이 깨졌다 → 제외함. 다리만 좌우로 뒤집은 짜깁기는 하반신이 반대를 봐서 버림. 테스트 명령이 플레이 전 편집 씬의 적을 꺼 버린 일(저장 안 됨, 되돌림) → 실행 중 확인(`Application.isPlaying`)을 넣고 돌린다.
- 피드백 반영: 내려찍기 갇힘, 다리 속도 늦춤(걷기 0.42칸, 돌진 0.65칸마다 한 장), 수레 통째로, 헌금함 메뉴, 사슬 그림, 성 외벽을 땅에 붙이고 성문 가운데, 의식 흔적 봉인진.
- 인터페이스: 메인 메뉴, 설정, 이어하기, 일시정지, 플레이를 타이틀부터.
