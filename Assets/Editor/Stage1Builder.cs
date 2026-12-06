using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static SceneKit;

/// <summary>
/// 메뉴 Anathema > Build Stage 1 Scene : 스테이지 1 "무법자의 숲" (산적 + 도적, 일반 필드). 수장 3인은 스테이지 2 (Stage2Builder).
/// 기술을 처음 쓰는 순서대로 이어진다: 이동·평타 → 관성 돌진(가벽) → 몰려오는 산적과 압사·벽 오르기 → 도끼 E(협곡)
/// → 슈퍼 점프·내려찍기(소굴 입구) → 디버프 엘리트와 도둑(소굴) → 방패병(앞마당) → 헌금함 → 소굴 깊은 곳 입구(클리어).
/// 높이 기준은 시험 필드와 같다: 올라가는 곳은 4.5칸 미만, 넘으면 안 되는 벽은 5칸 이상. 배치와 수치는 초안.
/// 적은 다시 나타나지 않는다 (스테이지용 수치 에셋 S1_*, 시험 필드 에셋을 바탕으로 만든다).
/// 주인공의 정체는 스테이지 1에서는 수배서로만 암시한다 (범죄자 수배서와 석방 도장).
/// 돌진 구간은 "적 3명 + 그 뒤의 가벽이나 오를 벽"으로 보여 준다: 도움닫기가 넉넉하면 관성 돌진, 모자라면(가벽은 속도 7 이상에서만 부서진다) Q 도끼 돌진.
/// 뒤로 갈수록 셋 가운데 하나가 방패병이라 관성 돌진만으로는 뚫기 어렵다.
/// 배치 원칙(2026-11-24 사용자 결정): 잡몹은 넘어야 할 지형 앞뒤에만 3~6명씩 촘촘히, 디버프 엘리트는 무리마다 하나 이상
/// 띄엄띄엄 두거나 닿기 어려운 곳(발판 위, 바위 위)에 둔다. 스테이지 컨셉(산적, 도적)의 디버프(족쇄 덫, 연막, 약탈)를 주로 쓰고,
/// 컨셉과 상관없는 디버프(무장 봉쇄, 현상금 표식)는 하나씩만. 스테이지 1은 프롤로그라 디버프가 2개 넘게 겹치지 않게 떨어뜨려 두고(중압 없음),
/// 수장전에서 처음으로 봉인 위험을 느끼게 한다. 수장 아레나 앞에는 쉬어 가는 헌금함 구간이 있다.
/// </summary>
public static class Stage1Builder
{
    const string BanditPrefabPath = "Assets/Prefabs/S1_Bandit.prefab";

    internal static readonly Color Sky = new(0.11f, 0.09f, 0.1f);
    internal static readonly Color TreeColor = new(0.11f, 0.15f, 0.12f);
    static readonly Color TentColor = new(0.33f, 0.24f, 0.17f);
    internal static readonly Color CaveColor = new(0.07f, 0.06f, 0.07f);
    static readonly Color PaperColor = new(0.78f, 0.7f, 0.55f);

    internal class StageData
    {
        public EnemyData bandit, archer, archerShackle, brute, smoke, shackle, bind, bounty, thief, shield, hunter;
        public EnemyData greed, alchemist, assassin;
        public FieldData debuffs;
        public GameObject banditPrefab;
    }

    [MenuItem("Anathema/Build Stage 1 Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        PrepareCommon();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var d = LoadStageData(); // 새 씬을 연 뒤에 읽는다 (씬을 바꾸면 쓰지 않는 에셋이 내려간다)
        var rig = CreateCameraAndLight(Sky);
        var root = new GameObject("Stage1").transform;
        var sections = new List<FieldGuide.Section>();

        BuildForest(root, d, sections);
        BuildCanyon(root, d, sections);
        BuildHideout(root, d, sections);
        var exit = BuildYard(root, d, sections);

        var player = CreatePlayer(new Vector2(3f, 0f));
        var axe = CreateAxe(player);
        player.axe = axe;
        rig.target = player;
        exit.player = player;

        var guide = new GameObject("FieldGuide").AddComponent<FieldGuide>();
        guide.sections = sections.ToArray();
        var flow = new GameObject("StageFlow").AddComponent<StageFlow>();
        flow.player = player;
        flow.stageName = "STAGE 1";
        flow.stageTitle = "무법자의 숲";
        flow.clearTitle = "돌파";
        flow.nextScene = GameScenes.Stage2;
        var hud = new GameObject("StageHud").AddComponent<StageHud>();
        hud.player = player;
        hud.guide = guide;

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, GameScenesMenu.Stage1Path);
        GameScenesMenu.RegisterBuildScenes();
        Debug.Log("[Anathema] Stage 1 scene built: " + GameScenesMenu.Stage1Path);
    }

    // ───────────────────────── 수치 에셋 ─────────────────────────
    internal static StageData LoadStageData()
    {
        var f = LoadData(); // 시험 필드의 디버프와 적 에셋 (E)
        var barks = EnsureBarks("S1_Bandit", b =>
        {
            b.notice = new[]
            {
                "저, 저놈이다…!", "걸어다니는 성벽이 온다!", "도망쳐! 저건 사람이 아니야!",
                "옥살이면 끝이라며…!", "잡히면 감옥이 아니라 무덤이야!", "두목한테 알려!",
            };
            b.hurt = new[] { "끄윽…!", "살려 줘…!", "이, 이건 말이 안 돼…!" };
            b.chance = 0.45f;
        });
        var d = new StageData { debuffs = f };
        d.bandit = EnsureVariant("S1_Bandit", E.grunt, x =>
        {
            x.respawns = false; x.barks = barks; x.color = new Color(0.62f, 0.42f, 0.28f);
            x.detectRange = 12f; x.loseRange = 30f;
        });
        d.archer = EnsureVariant("S1_Archer", E.ranged, x =>
        {
            x.respawns = false; x.barks = barks; x.color = new Color(0.55f, 0.4f, 0.3f);
            x.range = 12f; x.detectRange = 12f; x.projectileColor = new Color(0.9f, 0.85f, 0.7f); x.projectileArt = "arrow";
        });
        // 족쇄 화살을 쏘는 궁수 (베테랑에 섞은 약한 디버프): 덫 사슬이 달린 화살
        d.archerShackle = EnsureVariant("S1_Archer_Shackle", E.ranged, x =>
        {
            x.respawns = false; x.barks = barks; x.color = new Color(0.6f, 0.32f, 0.28f);
            x.range = 10f; x.detectRange = 11f; x.cooldown = 3f;
            x.projectileColor = new Color(0.9f, 0.25f, 0.25f); x.payload = f.shackle; x.projectileArt = "arrow";
        });
        d.bind = EnsureVariant("S1_Caster_Bind", E.casterBind, x => { x.respawns = false; x.barks = barks; });
        d.bounty = EnsureVariant("S1_Caster_Bounty", E.casterBounty, x => { x.respawns = false; x.barks = barks; });
        d.brute = EnsureVariant("S1_Brute", E.melee, x => { x.respawns = false; x.barks = barks; x.color = new Color(0.55f, 0.3f, 0.22f); });
        d.smoke = EnsureVariant("S1_Caster_Smoke", E.casterSmoke, x => { x.respawns = false; x.barks = barks; });
        d.shackle = EnsureVariant("S1_Caster_Shackle", E.casterShackle, x => { x.respawns = false; x.barks = barks; });
        // 사냥꾼 산적: 작살(바이킹 디버프를 미리 숲에 둔 것)을 던져 끌어당긴다
        d.hunter = EnsureVariant("S1_Caster_Harpoon", E.casterHarpoon, x => { x.respawns = false; x.barks = barks; });
        d.thief = EnsureVariant("S1_Thief", E.thief, x => { x.respawns = false; });
        d.shield = EnsureVariant("S1_ShieldBearer", E.shieldBearer, x => { x.respawns = false; x.barks = barks; });
        d.greed = BossData("Boss_Greed", new Color(0.85f, 0.65f, 0.2f));
        d.alchemist = BossData("Boss_Alchemist", new Color(0.38f, 0.55f, 0.35f));
        d.assassin = BossData("Boss_Assassin", new Color(0.3f, 0.26f, 0.36f));
        d.banditPrefab = SaveAlertedEnemyPrefab(d.bandit, BanditPrefabPath);
        return d;
    }

    /// <summary>수장 (네임드): 주인공과 비슷한 키, 한 방에 쓰러지지 않는다. 행동은 BossBase 쪽 컴포넌트가 맡는다 (attacks = false).</summary>
    internal static EnemyData BossData(string name, Color color) => EnsureVariant(name, E.melee, x =>
    {
        x.grade = EnemyGrade.Named;
        x.size = new Vector2(0.85f, 1.75f);
        x.color = color;
        x.maxHp = 28;
        x.respawns = false;
        x.hitStunTime = 0.15f;
        x.attacks = false;
        x.crushDamage = 8;
        x.maxHitDamage = 8;
        x.knockbackScale = 0.35f;
        x.barks = null;
    });

    // ───────────────────────── 1. 숲길과 야영지 (x 0~88, 땅 0) ─────────────────────────
    static void BuildForest(Transform root, StageData d, List<FieldGuide.Section> s)
    {
        var f = Group(root, "A 숲길과 야영지");
        Wall(f, "S1_Wall_Left", -1f, 0f, -6f, 12f);
        Ground(f, "S1_Ground_A", 0f, 88f, 0f);
        foreach (var x in new[] { 2f, 13f, 24f, 33f, 51f, 66f, 76f }) Decor(f, "Tree", new Vector2(x, 3f), new Vector2(0.9f, 6f), TreeColor, -12);

        Poster(f, 7f, 0f, "현상수배 — '붉은 손' 산적단", "마을 습격, 방화, 납치.\n생사 불문.", "");
        Poster(f, 10.5f, 0f, "현상수배 — 산적 고르반", "강도 열두 건.", "석방 — 증거 불충분");

        var enemies = Group(f, "A_Enemies");
        // 무리 1: 쓰러진 통나무(1.2) 앞뒤의 산적, 나무 위 발판(3.5, 슈퍼 점프)의 족쇄 화살 궁수
        foreach (var x in new[] { 12.6f, 13.5f, 14.4f }) PlaceEnemy(enemies, d.bandit, x, 0f);
        Solid(f, "S1_Log", 16f, 18f, 0f, 1.2f, new Color(0.3f, 0.22f, 0.15f));
        foreach (var x in new[] { 19.6f, 20.5f, 21.4f }) PlaceEnemy(enemies, d.bandit, x, 0f);
        OneWay(f, "S1_ArcherPerch", 24.8f, 27.2f, 3.5f);
        Hold(PlaceEnemy(enemies, d.archerShackle, 26f, 3.5f));

        // 무리 2: 가벽 앞의 산적 (도움닫기가 넉넉하다: 관성 돌진으로 휩쓸어 가벽째), 가벽 너머 산적과 연막 엘리트
        foreach (var x in new[] { 42.5f, 43.7f, 44.9f }) Hold(PlaceEnemy(enemies, d.bandit, x, 0f));
        Barricade(f, "S1_Barricade", 48f, 0f, 3f);
        foreach (var x in new[] { 50.6f, 51.5f, 52.4f, 53.3f }) PlaceEnemy(enemies, d.bandit, x, 0f);
        PlaceEnemy(enemies, d.smoke, 58f, 0f);

        // 야영지: 근접 베테랑 (패링 연습)
        Decor(f, "Tent", new Vector2(60f, 1f), new Vector2(3.2f, 2f), TentColor, -11);
        Decor(f, "Tent", new Vector2(70f, 1f), new Vector2(3.2f, 2f), TentColor, -11);
        PlaceEnemy(enemies, d.brute, 64f, 0f);

        // 무리 3: 낮은 벽(2.2) 앞의 산적 (압사하고 박힌 채 꼭대기를 잡고 오른다), 벽 너머 산적, 바위 발판(3) 위의 현상금 표식 엘리트
        OneWay(f, "S1_RockPerch", 71.8f, 74.2f, 3f);
        Hold(PlaceEnemy(enemies, d.bounty, 73f, 3f));
        foreach (var x in new[] { 77.6f, 78.8f, 80f }) Hold(PlaceEnemy(enemies, d.bandit, x, 0f));
        Wall(f, "S1_LowWall", 82f, 84f, 0f, 2.2f);
        foreach (var x in new[] { 85.4f, 86.3f, 87.2f }) PlaceEnemy(enemies, d.bandit, x, 0f);
        Checkpoints(f, new Vector2(3f, 0f), new Vector2(36f, 0f), new Vector2(49.2f, 0f), new Vector2(84.6f, 0f));

        Hint(s, 0f, 34f, "숲길", "A/D 이동, Space 점프. 좌클릭으로 공격한다 (마우스 쪽으로). 산적은 도끼 한 방이면 쓰러진다. 나무 위의 궁수는 슈퍼 점프(Space 길게)로.");
        Hint(s, 34f, 50f, "가벽", "Shift를 누른 채 달리면 관성 돌진. 가속이 붙으면 앞의 적을 휩쓸어 밀고 가벽째 부수며 나아간다. 가벽은 충분히 빨라야 부서진다.");
        Hint(s, 50f, 88f, "야영지", "근접 공격은 R로 방패를 들고 우클릭으로 패링 (적 앞의 괄호가 노랗게 번쩍일 때). 낮은 벽 앞으로 몰아 관성 돌진으로 한꺼번에 압사시키고, 벽에 박히면 벽 쪽 키로 올라가라.");
    }

    // ───────────────────────── 2. 협곡과 높은 바위 (x 88~112) ─────────────────────────
    static void BuildCanyon(Transform root, StageData d, List<FieldGuide.Section> s)
    {
        var f = Group(root, "B 협곡");
        // 구덩이 x 88~96: 건너편 절벽 옆면에 도끼를 박고 E
        Solid(f, "S1_Cliff", 96f, 108f, -10f, 1.8f, GroundColor);
        Solid(f, "S1_HighRock", 102f, 108f, 1.8f, 5.6f, WallColor);     // 높이 3.8: 슈퍼 점프로 오른다
        WeakFloor(f, "S1_WeakFloor (Slam 3+)", 108f, 112f, 1.8f);        // 바위(5.6)에서 떨어지며 내려찍기 (3.8칸)

        var enemies = Group(f, "B_Enemies");
        // 구덩이 너머 절벽 위의 산적, 높은 바위 위의 무장 봉쇄 엘리트 (바위에 올라야 닿는다)
        foreach (var x in new[] { 97.6f, 98.5f, 99.4f, 100.3f }) PlaceEnemy(enemies, d.bandit, x, 1.8f);
        Hold(PlaceEnemy(enemies, d.bind, 106.4f, 5.6f));
        Checkpoints(f, new Vector2(96.6f, 1.8f));

        Hint(s, 88f, 100f, "협곡", "Ctrl을 누른 채 좌클릭을 누르고 있으면 도끼가 날아간다 (마우스로 조종, F로 회수). 건너편 절벽 옆면에 박고 E로 튕겨 올라 도끼 위에 선 뒤 점프.");
        Hint(s, 100f, 112f, "높은 바위", "서서 Space를 길게 눌렀다 떼면 슈퍼 점프. 바위 위에서 갈라진 바닥으로 떨어지며 S로 내려찍어 부숴라 (3칸 이상 높이).");
    }

    // ───────────────────────── 3. 도적 소굴 (x 108~160, 바닥 -3) ─────────────────────────
    static void BuildHideout(Transform root, StageData d, List<FieldGuide.Section> s)
    {
        var f = Group(root, "C 도적 소굴");
        Ground(f, "S1_CaveCeiling", 112f, 150f, 1.8f, 0.5f);
        Wall(f, "S1_CaveBlocker", 150f, 151f, 1.3f, 12f);   // 천장 위로 건너뛰지 못하게
        Ground(f, "S1_CaveFloor", 108f, 160f, -3f);
        Decor(f, "CaveBack", new Vector2(131f, -0.85f), new Vector2(46f, 4.3f), CaveColor, -14);
        Wall(f, "S1_CaveExit", 158f, 160f, -3f, -0.8f);     // 높이 2.2: 도둑의 막다른 길, 박힌 채 오른다
        Solid(f, "S1_CaveLedge", 130f, 138f, -3f, -2f, WallColor); // 동굴 안의 턱 (높이 1)

        var enemies = Group(f, "C_Enemies");
        // 떨어진 자리 바로 앞의 산적 셋과 가벽: 도움닫기가 모자라 관성 돌진으로는 못 부순다. 가벽에 도끼를 박고 Q로 셋째 들이받기
        foreach (var x in new[] { 112.6f, 113.8f, 115f }) Hold(PlaceEnemy(enemies, d.bandit, x, -3f));
        Barricade(f, "S1_CaveBarricade", 116.6f, -3f, 4.3f, DoorWidth);
        foreach (var x in new[] { 118.4f, 119.3f, 120.2f }) PlaceEnemy(enemies, d.bandit, x, -3f);
        PlaceEnemy(enemies, d.smoke, 124f, -3f);
        // 턱 앞뒤의 산적, 턱 위의 족쇄 엘리트
        foreach (var x in new[] { 126.6f, 127.5f, 128.4f }) PlaceEnemy(enemies, d.bandit, x, -3f);
        Hold(PlaceEnemy(enemies, d.shackle, 134f, -2f));
        foreach (var x in new[] { 139.5f, 140.4f, 141.3f }) PlaceEnemy(enemies, d.bandit, x, -3f);
        var thief = PlaceEnemy(enemies, d.thief, 147f, -3f, brain: false);
        thief.AddComponent<EnemyThief>().smokeDef = d.debuffs.blind;
        Checkpoints(f, new Vector2(110.5f, -3f), new Vector2(143f, -3f));

        Hint(s, 112f, 118f, "소굴 입구", "도움닫기가 모자라면 가벽은 부서지지 않는다. Ctrl+좌클릭으로 도끼를 가벽에 박고 Q: 앞의 산적을 모아 가벽째 압사시킨다 (차지 내리찍기로도 가벽이 부서진다).");
        Hint(s, 118f, 142f, "도적 소굴", "구체에 맞으면 봉인 디버프가 붙는다. 붉은 족쇄는 사슬을 도끼로 베어 끊고, 검은 연기(실명)는 연막을 던진 적(등불)을 처치하면 걷힌다.");
        Hint(s, 142f, 160f, "도둑", "도둑이 장비를 훔쳐 달아난다. 막다른 벽까지 몰아 처치하고 보따리를 주워라. 끝의 벽에 박히면 꼭대기를 잡고 올라간다.");
    }

    // ───────────────────────── 4. 앞마당과 헌금함 (x 160~219, 땅 -0.8) ─────────────────────────
    // 수장전은 스테이지 2 (Stage2Builder). 앞마당 끝의 소굴 깊은 곳 입구에 닿으면 스테이지 1 클리어
    static StageExit BuildYard(Transform root, StageData d, List<FieldGuide.Section> s)
    {
        var f = Group(root, "D 앞마당");
        Ground(f, "S1_Ground_B", 160f, 219f, -0.8f, 3f);
        foreach (var x in new[] { 166f, 186f, 208f }) Decor(f, "Tree", new Vector2(x, 2.2f), new Vector2(0.9f, 6f), TreeColor, -12);

        var enemies = Group(f, "D_Enemies");
        foreach (var x in new[] { 168f, 169.2f, 170.4f }) Hold(PlaceEnemy(enemies, d.bandit, x, -0.8f));
        Barricade(f, "S1_YardBarricade", 173.5f, -0.8f, 3f, DoorWidth);
        foreach (var x in new[] { 175.6f, 176.5f, 177.4f }) PlaceEnemy(enemies, d.bandit, x, -0.8f);
        OneWay(f, "S1_YardPerch", 177.8f, 180.2f, 2.4f); // 앞마당 망루 위의 족쇄 화살 궁수
        Hold(PlaceEnemy(enemies, d.archerShackle, 179f, 2.4f));
        // 셋 가운데 가운데가 방패병: 관성 돌진은 방패에 막힌다. 가벽에 도끼를 박고 Q로 방패째 들이받거나, 차지 내리찍기로 방패를 가른다
        Hold(PlaceEnemy(enemies, d.bandit, 181f, -0.8f));
        var shield = Hold(PlaceEnemy(enemies, d.shield, 182.3f, -0.8f));
        shield.AddComponent<EnemyShield>();
        shield.AddComponent<ChargeBlocker>();
        Hold(PlaceEnemy(enemies, d.bandit, 183.6f, -0.8f));
        Barricade(f, "S1_ShieldBarricade", 186f, -0.8f, 3f, DoorWidth);
        foreach (var x in new[] { 188.2f, 189.1f, 190f }) PlaceEnemy(enemies, d.bandit, x, -0.8f);
        // 가벽 너머의 사냥꾼: 작살로 산적들 쪽으로 끌어당긴다 (왼쪽으로 관성 돌진해 밧줄을 뜯는다)
        Hold(PlaceEnemy(enemies, d.hunter, 194f, -0.8f));

        // 쉬어 가는 곳: 헌금함 (금화를 넣고 정화 부적, 무기 강화, 신체 강화 중 하나를 받는다)
        var box = Decor(f, "DonationBox", new Vector2(204.5f, -0.3f), new Vector2(0.8f, 1f), new Color(0.45f, 0.33f, 0.2f), -6);
        Decor(box.transform.parent, "DonationSlot", new Vector2(204.5f, 0.12f), new Vector2(0.5f, 0.08f), new Color(0.1f, 0.08f, 0.06f), -5);
        var donation = box.gameObject.AddComponent<DonationBox>();
        donation.prompt = "헌금함";
        // 소굴 깊은 곳 입구 앞의 산적 몇
        foreach (var x in new[] { 208.6f, 209.5f, 210.4f }) PlaceEnemy(enemies, d.bandit, x, -0.8f);

        // 수장들의 수배서: 모두 풀려났다
        Poster(f, 197f, -0.8f, "현상수배 — '금니' 바르텔", "강도, 협박, 인신매매.", "석방 — 증거 불충분");
        Poster(f, 200f, -0.8f, "현상수배 — '독안개' 세룬", "독살 일곱 건.", "석방 — 증인 실종");
        Poster(f, 203f, -0.8f, "현상수배 — '무음' 카이로", "청부 살인.", "석방 — 감형");
        Checkpoints(f, new Vector2(162f, -0.8f), new Vector2(206f, -0.8f));

        // 소굴 깊은 곳 입구 (바위 사이의 어두운 굴)
        Decor(f, "DepthsMouth", new Vector2(215.5f, 1.4f), new Vector2(3f, 4.4f), CaveColor, -10);
        Wall(f, "S1_Wall_Right", 218f, 219f, -0.8f, 12f);
        var exit = new GameObject("StageExit").AddComponent<StageExit>();
        exit.transform.SetParent(f);
        exit.triggerX = 215f;
        exit.line = "…놈들의 소굴은 이 안쪽이다.";

        Hint(s, 160f, 190f, "앞마당", "방패병은 정면 공격을 막고 관성 돌진도 버틴다. 서서 좌클릭을 누르고 있다가 떼면 차지 내리찍기: 방패를 반으로 가른다. 던진 도끼는 방패에 박혀 방패병을 묶는다: 그대로 Q로 들이받으면 사이의 적이 압사한다. 작살에 끌려가면 반대쪽으로 관성 돌진해 밧줄을 뜯어라.");
        Hint(s, 190f, 200f, "수배서", "");
        Hint(s, 200f, 219f, "헌금함", "헌금함 앞에서 F: 모은 금화를 넣고 정화 부적(G로 쓴다, 봉인을 한꺼번에 푼다)이나 강화를 받는다.");
        return exit;
    }

    // ───────────────────────── 도우미 ─────────────────────────
    internal static Transform Group(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent);
        return t;
    }

    /// <summary>나무 기둥에 붙은 수배서 (feet = 땅 높이).</summary>
    internal static void Poster(Transform p, float x, float feet, string title, string body, string stamp)
    {
        Decor(p, "Post", new Vector2(x, feet + 0.8f), new Vector2(0.15f, 1.6f), new Color(0.3f, 0.22f, 0.15f), -9);
        var paper = Decor(p, "WantedPoster", new Vector2(x, feet + 1.7f), new Vector2(0.75f, 0.95f), PaperColor, -8);
        Decor(paper.transform.parent, "Portrait", new Vector2(x, feet + 1.8f), new Vector2(0.45f, 0.4f), new Color(0.35f, 0.3f, 0.25f), -7);
        var w = paper.gameObject.AddComponent<WantedPoster>();
        w.title = title;
        w.body = body;
        w.stamp = stamp;
    }

    /// <summary>벽 앞을 지키는 적: 교전해도 다가오지 않는다 (적 3명 + 뒤의 벽이 그대로 보이게).</summary>
    internal static GameObject Hold(GameObject enemy)
    {
        if (enemy.TryGetComponent(out EnemyBrain brain)) brain.holdGround = true;
        return enemy;
    }

    /// <summary>아래에서 뚫고 올라가 설 수 있는 한쪽 방향 발판 (두께 0.35).</summary>
    internal static void OneWay(Transform p, string name, float x0, float x1, float top)
    {
        var go = Solid(p, name, x0, x1, top - 0.35f, top, new Color(0.36f, 0.27f, 0.18f));
        go.GetComponent<Collider2D>().usedByEffector = true;
        var eff = go.AddComponent<PlatformEffector2D>();
        eff.useOneWay = true;
        eff.surfaceArc = 160f;
    }

    static void Spawner(Transform p, GameObject prefab, float fromX, float toX, int side, int total, int maxAlive, float interval)
    {
        var go = new GameObject("EnemySpawner");
        go.transform.SetParent(p);
        go.transform.position = new Vector3((fromX + toX) * 0.5f, 0f, 0f);
        var sp = go.AddComponent<EnemySpawner>();
        sp.prefab = prefab;
        sp.fromX = fromX;
        sp.toX = toX;
        sp.side = side;
        sp.total = total;
        sp.maxAlive = maxAlive;
        sp.interval = interval;
    }

    internal static void Configure(BossBase b, string name, string epithet, string intro, string enrage, string death)
    {
        b.displayName = name;
        b.epithet = epithet;
        b.introLine = intro;
        b.enrageLine = enrage;
        b.deathLine = death;
    }
}
