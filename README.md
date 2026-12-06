# Anathema

Unity 2D 사이드뷰 액션 플랫포머. 강남대학교 게임프로그래밍 기말 프로젝트(개인).

> "게임 속 주인공은 왜 늘 가볍고 날렵하게 공격을 피해야 하는가?"
> 주인공은 피하지 않는다. 무겁고 느린 중갑 기사가 압도적인 방어력으로 밀고 들어가 적을 부순다.

- 주인공에게는 **체력이 없다**. 맞으면 몸에 **봉인 디버프**(족쇄, 무장 봉쇄, 중압, 현상금 표식, 실명, 약탈, 작살, 서리)가 붙고, 디버프마다 풀어내는 전투 행동이 다르다. 발밑 봉인진이 완성되면(전신 결박 / 이동 제약 3중첩 / 디버프 5개) 게임 오버.
- 관성 돌진으로 적을 더미째 밀어 벽에 압사시키고, 사슬 달린 도끼를 던져 조종하고, 벽에 박힌 도끼로 튕겨 오르거나 돌진한다.
- 스테이지 4개: 무법자의 숲 → 소굴의 주인들(수장 3인) → 왕국 성하 → 성좌의 전당(기사단장).

## 실행 방법

### 빌드로 실행
1. 제출한 빌드 폴더를 통째로 원하는 곳에 둔다(폴더 안의 `Anathema_Data` 등을 함께 둬야 한다).
2. `Anathema.exe`를 실행한다.
3. 메인 메뉴에서 **새 게임** → 스테이지 1부터 진행. **시험 필드**는 기술을 하나씩 연습하는 곳(숫자 키 1~9로 구간 이동).

### 에디터에서 실행
1. Unity **6000.6.0f1** (Unity 6.6)로 프로젝트 폴더를 연다. 패키지는 처음 열 때 자동으로 받는다.
2. 아무 씬이나 연 상태에서 Play → 항상 타이틀(`Assets/Scenes/Title.unity`)부터 시작한다(메뉴 `Anathema > Play From Title`로 끄면 열린 씬에서 바로 시작).
3. 씬 파일은 빌더 코드가 정본이다. 메뉴 `Anathema > Build All Scenes`로 모든 씬을 다시 만들 수 있다.
4. 빌드: 메뉴 `Anathema > Build Windows Player` → `Builds/Anathema/Anathema.exe` (Windows 64비트).

## 조작 (기본값, 메뉴 → 설정 → 키 설정에서 변경 가능)

| 키 | 동작 |
|---|---|
| A / D | 이동 |
| Space | 점프 (서서 길게 눌렀다 떼면 슈퍼 점프) |
| Shift + 이동 | 관성 돌진 |
| 공중에서 S | 내려찍기 |
| 좌클릭 | 공격 (마우스 방향, 3타 콤보) / 길게 누르면 차지 내리찍기 |
| Ctrl | 조준 모드 |
| Ctrl + 좌클릭 누르고 있기 | 도끼 던지기 (마우스로 궤도 조종, 떼면 회수) |
| F | 도끼 회수 / 상호작용(헌금함) |
| E | 벽에 박힌 도끼로 튕겨 올라 발판에 서기 |
| Q | 박힌 도끼로 돌진 |
| R | 방패 등 ↔ 손 |
| 우클릭 | 패링 (짧게) / 가드 (누르고 있기) |
| G | 정화 부적 (디버프 일괄 해제) |
| Esc / F1 | 일시정지 / 도움말 |

## 폴더 구조

| 경로 | 내용 |
|---|---|
| `Assets/Scripts/Player` | 주인공: 상태 머신(`PlayerController`), 이동·돌진·평타·내려찍기·도끼 기술·방패 등 기능별 컴포넌트, 도끼(`Axe`, `AxeChain`) |
| `Assets/Scripts/Enemy` | 적: 몸(`Enemy`), 이동·체력·외형·AI(`EnemyBrain`)·공격(`EnemyAttacker`), 방패병, 도둑 |
| `Assets/Scripts/Boss` | 수장: 공용 `BossBase`, 수장 4명, 공격 차례(`BossGroup`), 아레나 |
| `Assets/Scripts/Debuff` | 봉인 디버프: `XxxDef`(ScriptableObject) + 실행 객체, `DebuffManager`, 봉인진 |
| `Assets/Scripts/Core`, `Combat` | 공용: 물리 질의 버퍼(`Phys`), 이펙트 풀(`Effects`), 카메라, 키 설정 |
| `Assets/Scripts/Game`, `Level` | 타이틀, 스테이지 흐름, 설정, 저장, UI(`UiKit`), 지형 그림(`StageSkin`), 헌금함 |
| `Assets/Editor` | 씬 빌더(`Stage1Builder`~`Stage4Builder`), 그림 가져오기(`ArtImporter`, `ArtBuilder`) |
| `Assets/Tests` | PlayMode 자동 테스트 (Window > General > Test Runner) |
| `Assets/Settings/Data` | 적·디버프·공격 수치(ScriptableObject) |
| `Tools/sprite_pipeline.py` | 생성한 스프라이트 시트를 게임용으로 정리하는 스크립트 |
| `Tools/sfx_gen.py` | 효과음·배경음 합성 스크립트 (`Assets/Resources/Sfx`, `Music`) |
| `CLAUDE.md`, `HANDOVER.md` | 기획과 결정 기록, 작업 기록 |

## AI 활용과 외부 자료

- **코드**: Claude Code(Anthropic)로 구현했다. 컨셉·핵심 메커니즘·세계관·수치 선택과 플레이 테스트, 버그 발견은 제작자가 했다. 제작자의 결정은 `CLAUDE.md`에 날짜와 "사용자 결정"으로 표시되어 있다.
- **그림**: Google Gemini(Nano Banana)로 생성하고 제작자가 선별했다. 정리 스크립트(`Tools/sprite_pipeline.py`)로 잘라 게임에 넣었다.
- **글꼴**: 운영체제 글꼴(맑은 고딕)을 실행 시 불러온다. 프로젝트에 포함하지 않는다.
- **소리**: 외부 소리 에셋을 쓰지 않았다. 효과음 29종과 배경음 3곡을 `Tools/sfx_gen.py`(Claude Code가 작성)로 직접 합성했다.
- 개발 중 에디터 연결에 MCP for Unity(CoplayDev, `com.coplaydev.unity-mcp`)를 썼다. 게임 실행에는 필요 없다.
