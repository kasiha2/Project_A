using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static SceneKit;
using static Stage1Builder;

/// <summary>
/// 메뉴 Anathema > Build Stage 3 Scene : 스테이지 3 "왕국 성하" (일반 필드, 왕국 기사단).
/// 잡몹은 근거리·원거리 일반 기사, 봉인을 시도하는 엘리트는 성기사. 처음에는 기사만 즐비하고, 성에 가까워질수록 성기사가 나온다.
/// 흐름: 마을길(시장 좌판, 낮은 벽, 수레 가벽, 지붕) → 해자(E)와 성벽 → 성벽 위 망루에서 약한 바닥 내려찍기 → 안뜰(Q 가벽, 방패 기사, 성기사)
/// → 봉인 의식 준비 흔적 → 낮은 벽 → 성문 앞 헌금함 → 성 안으로(클리어).
/// 디버프: 컨셉(성기사: 중압, 무장 봉쇄, 서리, 현상금 표식)을 주로, 컨셉과 상관없는 디버프(족쇄, 연막)는 하나씩.
/// 스테이지 2부터는 방심하면 봉인되게 짠다 (디버프 엘리트끼리 조금 더 가깝다). 환경 단서: 찢어진 수배서 사이의 주인공 수배서, 봉인 의식 준비 흔적.
/// 이름·배치·수치는 모두 초안.
/// </summary>
public static class Stage3Builder
{
    static readonly Color Sky3 = new(0.1f, 0.1f, 0.13f);
    static readonly Color StoneColor = new(0.32f, 0.31f, 0.33f);
    static readonly Color HouseColor = new(0.3f, 0.24f, 0.2f);
    static readonly Color StallColor = new(0.5f, 0.3f, 0.2f);
    static readonly Color RitualColor = new(0.55f, 0.35f, 0.85f);

    internal class KingdomData
    {
        public EnemyData knight, crossbow, shieldKnight;
        public EnemyData paladinWeight, paladinBind, paladinFrost, paladinBounty;
        public EnemyData shackle, smoke;
        public EnemyData bountyKnight; // 현상금 표식으로 몰려오는 기사 (스테이지 1의 산적 대신)
    }

    [MenuItem("Anathema/Build Stage 3 Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        PrepareCommon();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        LoadStageData(); // 공용 에셋 (디버프, 시험 필드 적)
        var k = LoadKingdomData();
        var rig = CreateCameraAndLight(Sky3);
        var root = new GameObject("Stage3").transform;
        var sections = new List<FieldGuide.Section>();

        BuildTown(root, k, sections);
        BuildRampart(root, k, sections);
        var exit = BuildCourtyard(root, k, sections);

        var player = CreatePlayer(new Vector2(3f, 0f));
        var axe = CreateAxe(player);
        player.axe = axe;
        rig.target = player;
        exit.player = player;

        var guide = new GameObject("FieldGuide").AddComponent<FieldGuide>();
        guide.sections = sections.ToArray();
        var flow = new GameObject("StageFlow").AddComponent<StageFlow>();
        flow.bountyGrunt = k.bountyKnight;
        flow.player = player;
        flow.stageName = "STAGE 3";
        flow.stageTitle = "왕국 성하";
        flow.clearTitle = "돌파";
        flow.nextScene = GameScenes.Stage4;
        var hud = new GameObject("StageHud").AddComponent<StageHud>();
        hud.player = player;
        hud.guide = guide;

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, GameScenesMenu.Stage3Path);
        GameScenesMenu.RegisterBuildScenes();
        Debug.Log("[Anathema] Stage 3 scene built: " + GameScenesMenu.Stage3Path);
    }

    // ───────────────────────── 수치 에셋 ─────────────────────────
    internal static KingdomData LoadKingdomData()
    {
        var knightBarks = EnsureBarks("S3_Knight", b =>
        {
            b.notice = new[]
            {
                "파문자다! 대열을 갖춰라!", "걸어다니는 성벽이… 성하까지…!", "물러서지 마라! 성하를 지켜라!",
                "저 도끼… 정말 그자인가…", "종을 울려라! 성기사님들께 알려!",
            };
            b.hurt = new[] { "크윽, 갑옷째…!", "이런 힘이…!", "방패가… 소용없어…!" };
            b.chance = 0.45f;
        });
        var paladinBarks = EnsureBarks("S3_Paladin", b =>
        {
            b.notice = new[]
            {
                "봉인하라! 신의 이름으로 봉인하라!", "죽일 수 없다면 묶어 두면 그만.", "성좌께서 너를 버리셨다.",
                "모든 것은 성좌의 뜻이다!", "돌아오지 못할 길을 골랐구나.",
            };
            b.hurt = new[] { "신이여…!", "이 불경한…!", "아직… 의식은 끝나지 않았다…!" };
            b.chance = 0.55f;
        });
        var steel = new Color(0.55f, 0.58f, 0.64f);
        var paladin = new Color(0.86f, 0.82f, 0.66f);
        var k = new KingdomData();
        k.knight = EnsureVariant("S3_Knight", E.grunt, x =>
        {
            x.respawns = false; x.barks = knightBarks; x.color = steel;
            x.detectRange = 12f; x.loseRange = 30f;
        });
        // 원거리 일반 기사 (석궁): 잡몹이라 한 방에 쓰러진다
        k.crossbow = EnsureVariant("S3_Crossbow", E.ranged, x =>
        {
            x.grade = EnemyGrade.Grunt; x.size = GruntSize; x.maxHp = 1;
            x.respawns = false; x.barks = knightBarks; x.color = new Color(0.48f, 0.5f, 0.56f);
            x.range = 11f; x.detectRange = 11f; x.cooldown = 2.6f;
            x.projectileColor = new Color(0.8f, 0.82f, 0.86f); x.projectileArt = "arrow";
        });
        k.shieldKnight = EnsureVariant("S3_ShieldKnight", E.shieldBearer, x => { x.respawns = false; x.barks = knightBarks; x.color = new Color(0.45f, 0.48f, 0.55f); });
        k.paladinWeight = EnsureVariant("S3_Paladin_Weight", E.casterWeight, x => { x.respawns = false; x.barks = paladinBarks; x.color = Color.Lerp(paladin, new Color(0.55f, 0.5f, 0.45f), 0.35f); });
        k.paladinBind = EnsureVariant("S3_Paladin_Bind", E.casterBind, x => { x.respawns = false; x.barks = paladinBarks; x.color = Color.Lerp(paladin, new Color(0.7f, 0.35f, 1f), 0.35f); });
        k.paladinFrost = EnsureVariant("S3_Paladin_Frost", E.casterFrost, x => { x.respawns = false; x.barks = paladinBarks; x.color = Color.Lerp(paladin, new Color(0.7f, 0.88f, 1f), 0.35f); });
        k.paladinBounty = EnsureVariant("S3_Paladin_Bounty", E.casterBounty, x => { x.respawns = false; x.barks = paladinBarks; x.color = Color.Lerp(paladin, new Color(0.95f, 0.4f, 0.1f), 0.35f); });
        k.shackle = EnsureVariant("S3_Caster_Shackle", E.casterShackle, x => { x.respawns = false; x.barks = knightBarks; });
        k.smoke = EnsureVariant("S3_Caster_Smoke", E.casterSmoke, x => { x.respawns = false; x.barks = knightBarks; });
        k.bountyKnight = EnsureVariant("S3_BountyKnight", E.bountyGrunt, x => { x.respawns = false; x.barks = knightBarks; x.color = steel; });
        return k;
    }

    // ───────────────────────── 1. 마을길 (x 0~70, 땅 0) ─────────────────────────
    static void BuildTown(Transform root, KingdomData k, List<FieldGuide.Section> s)
    {
        var f = Group(root, "A 마을길");
        Wall(f, "S3_Wall_Left", -1f, 0f, -6f, 12f);
        Ground(f, "S3_Ground_A", 0f, 70f, 0f);
        foreach (var x in new[] { 10f, 30f, 45f }) Decor(f, "House", new Vector2(x, 2.5f), new Vector2(5f, 5f), HouseColor * 0.7f, -13);

        // 찢어진 수배서 사이의 주인공 수배서 (정체는 아직 말하지 않는다)
        Poster(f, 6f, 0f, "현상수배 — '붉은 손' 산적단", "마을 습격, 방화, 납치.", "토벌됨 — 파문자에 의해");
        Poster(f, 8.2f, 0f, "현상수배 — 파문자", "갑옷 차림의 거한. 도끼를 쓴다.\n죽이려 하지 말 것. 발견 즉시 교단에 알릴 것.", "생포 — 봉인 대상");
        Poster(f, 10.4f, 0f, "현상수배 — (찢겨 나감)", "…", "");

        var enemies = Group(f, "A_Enemies");
        // 무리 1: 시장 좌판(발판 2) 앞뒤의 기사, 좌판 위의 석궁 기사
        foreach (var x in new[] { 14f, 15f, 16f, 17f }) PlaceEnemy(enemies, k.knight, x, 0f);
        Decor(f, "StallRoof", new Vector2(22f, 2.6f), new Vector2(4.4f, 0.3f), StallColor, -8);
        OneWay(f, "S3_Stall", 20f, 24f, 2f);
        Hold(PlaceEnemy(enemies, k.crossbow, 21.2f, 2f));
        Hold(PlaceEnemy(enemies, k.crossbow, 22.8f, 2f));
        foreach (var x in new[] { 26f, 27f, 28f }) PlaceEnemy(enemies, k.knight, x, 0f);

        // 무리 2: 낮은 벽(2.2) 앞의 기사 셋 (압사하고 박힌 채 오른다), 벽 너머 기사
        foreach (var x in new[] { 31f, 32.2f, 33.4f }) Hold(PlaceEnemy(enemies, k.knight, x, 0f));
        Wall(f, "S3_LowWall", 35f, 37f, 0f, 2.2f);
        foreach (var x in new[] { 38.6f, 39.5f, 40.4f }) PlaceEnemy(enemies, k.knight, x, 0f);

        // 무리 3: 수레 가벽 앞의 기사 셋 (도움닫기가 넉넉하다: 관성 돌진), 가벽 너머 방패 기사가 섞인 무리
        foreach (var x in new[] { 52f, 53.2f, 54.4f }) Hold(PlaceEnemy(enemies, k.knight, x, 0f));
        Barricade(f, "S3_CartBarricade", 57f, 0f, 3f);
        PlaceEnemy(enemies, k.knight, 59.4f, 0f);
        var sk = PlaceEnemy(enemies, k.shieldKnight, 60.6f, 0f);
        sk.AddComponent<EnemyShield>();
        sk.AddComponent<ChargeBlocker>();
        PlaceEnemy(enemies, k.knight, 61.8f, 0f);
        // 지붕(3) 위의 연막 기사 (컨셉과 상관없는 디버프 하나): 슈퍼 점프로 올라야 닿는다
        Solid(f, "S3_Roof", 64f, 69f, 0f, 3f, HouseColor);
        Hold(PlaceEnemy(enemies, k.smoke, 67.5f, 3f));
        Checkpoints(f, new Vector2(3f, 0f), new Vector2(42f, 0f));

        Hint(s, 0f, 30f, "마을길", "기사는 산적보다 단단해 보여도 도끼 한 방이면 쓰러진다. 좌판 위의 석궁 기사는 던진 도끼로.");
        Hint(s, 30f, 50f, "낮은 벽", "벽 앞의 기사 셋을 관성 돌진으로 벽에 몰아 압사시키고, 박힌 채 꼭대기를 잡고 올라라.");
        Hint(s, 50f, 70f, "수레 가벽", "가벽 너머 방패 기사는 정면을 막는다. 던진 도끼를 방패에 박고 Q로 들이받거나, 차지 내리찍기로 방패를 가른다. 지붕 위의 연막 기사는 슈퍼 점프로.");
    }

    // ───────────────────────── 2. 해자와 성벽 (x 70~104, 성벽 위 1.8) ─────────────────────────
    static void BuildRampart(Transform root, KingdomData k, List<FieldGuide.Section> s)
    {
        var f = Group(root, "B 해자와 성벽");
        // 해자 x 70~78: 건너편 성벽 옆면에 도끼를 박고 E
        Decor(f, "MoatWater", new Vector2(74f, -9f), new Vector2(8f, 2f), new Color(0.12f, 0.16f, 0.22f), -6); // 떨어지면 체크포인트로
        Solid(f, "S3_OuterWall", 78f, 100f, -10f, 1.8f, StoneColor);
        Solid(f, "S3_Watchtower", 94f, 100f, 1.8f, 5.6f, WallColor);        // 높이 3.8: 슈퍼 점프로 오른다
        WeakFloor(f, "S3_WeakFloor (Slam 3+)", 100f, 104f, 1.8f);            // 망루(5.6)에서 떨어지며 내려찍기
        Wall(f, "S3_InnerWall", 104f, 105f, 1.8f, 12f);                       // 약한 바닥을 깨야 안뜰로 내려간다

        var enemies = Group(f, "B_Enemies");
        foreach (var x in new[] { 80f, 81f, 82f, 83f }) PlaceEnemy(enemies, k.knight, x, 1.8f);
        // 성벽 위 망루 발판의 성기사 (중압): 여기서부터 성기사가 나온다
        OneWay(f, "S3_RampartPerch", 87.8f, 90.2f, 5.3f);
        Hold(PlaceEnemy(enemies, k.paladinWeight, 89f, 5.3f));
        foreach (var x in new[] { 91f, 92f }) PlaceEnemy(enemies, k.knight, x, 1.8f);
        Hold(PlaceEnemy(enemies, k.crossbow, 96f, 5.6f));
        Hold(PlaceEnemy(enemies, k.crossbow, 98.5f, 5.6f));
        Checkpoints(f, new Vector2(79f, 1.8f));

        Hint(s, 70f, 86f, "해자", "건너편 성벽 옆면에 도끼를 박고 E로 튕겨 올라라.");
        Hint(s, 86f, 104f, "성벽", "성기사는 봉인을 건다. 돌판(중압)이 얹히면 벽에 도끼를 박고 Q로 들이받아 깨라. 망루 위에서 갈라진 바닥으로 떨어지며 내려찍어 안뜰로.");
    }

    // ───────────────────────── 3. 안뜰과 성문 앞 (x 100~200, 바닥 -3 → -0.8) ─────────────────────────
    static StageExit BuildCourtyard(Transform root, KingdomData k, List<FieldGuide.Section> s)
    {
        var f = Group(root, "C 안뜰과 성문 앞");
        Ground(f, "S3_CourtyardFloor", 100f, 158f, -3f);
        Wall(f, "S3_CourtLowWall", 156f, 158f, -3f, -0.8f);                  // 높이 2.2: 압사하고 오른다
        Ground(f, "S3_GateGround", 158f, 214f, -0.8f, 3f); // 성 외벽(188.5~202.5)이 땅 위에 다 올라앉게 오른쪽 벽 너머까지
        Wall(f, "S3_Wall_Right", 199f, 200f, -0.8f, 12f);
        // 성 외벽: 땅(-0.8)에 딱 붙이고 성문(195.5)이 가운데 오게 (2026-11-30 사용자 피드백)
        Decor(f, "Keep", new Vector2(195.5f, -0.8f + 6.5f), new Vector2(14f, 13f), StoneColor * 0.6f, -14);

        var enemies = Group(f, "C_Enemies");
        // 떨어진 자리 바로 앞의 기사 셋과 가벽: 도움닫기가 모자라 Q (차지 내리찍기로도 부서진다)
        foreach (var x in new[] { 104.6f, 105.8f, 107f }) Hold(PlaceEnemy(enemies, k.knight, x, -3f));
        Barricade(f, "S3_CourtBarricade", 108.6f, -3f, 3f, DoorWidth);
        foreach (var x in new[] { 110.4f, 111.3f, 112.2f, 113.1f }) PlaceEnemy(enemies, k.knight, x, -3f);
        Hold(PlaceEnemy(enemies, k.paladinFrost, 118f, -3f));               // 서리 (차지로 깬다)

        // 방패 기사가 가운데 선 셋 + 가벽
        Hold(PlaceEnemy(enemies, k.knight, 121f, -3f));
        var sk = Hold(PlaceEnemy(enemies, k.shieldKnight, 122.3f, -3f));
        sk.AddComponent<EnemyShield>();
        sk.AddComponent<ChargeBlocker>();
        Hold(PlaceEnemy(enemies, k.knight, 123.6f, -3f));
        Barricade(f, "S3_ShieldBarricade", 126f, -3f, 3f, DoorWidth);
        foreach (var x in new[] { 128f, 129f, 130f }) PlaceEnemy(enemies, k.knight, x, -3f);
        OneWay(f, "S3_BalconyPerch", 134.8f, 137.2f, -0.5f);
        Hold(PlaceEnemy(enemies, k.paladinBounty, 136f, -0.5f));            // 현상금 표식 (패링으로 날린다)

        // 봉인 의식 준비 흔적: 바닥의 봉인진과 촛대, 의식 문서
        Decor(f, "RitualCircle", new Vector2(142f, -2.95f), new Vector2(5f, 0.12f), RitualColor, -6);
        foreach (var x in new[] { 139.6f, 144.4f }) Decor(f, "Candle", new Vector2(x, -2.6f), new Vector2(0.12f, 0.7f), new Color(0.9f, 0.85f, 0.6f), -6);
        Decor(f, "SealChains", new Vector2(142f, -1.6f), new Vector2(0.15f, 2.6f), new Color(0.45f, 0.45f, 0.5f), -7);
        Poster(f, 146.5f, -3f, "봉인 의식 — 준비", "파문자를 위한 봉인진.\n사슬 일곱, 성기사 일곱. 피를 흘리게 하지 말 것.", "교단 인장");

        Hold(PlaceEnemy(enemies, k.shackle, 149f, -3f));                    // 족쇄 (컨셉과 상관없는 디버프 하나)
        foreach (var x in new[] { 151.6f, 152.8f, 154f }) Hold(PlaceEnemy(enemies, k.knight, x, -3f));
        Hold(PlaceEnemy(enemies, k.paladinBind, 160.5f, -0.8f));            // 낮은 벽 위에서 기다리는 무장 봉쇄

        // 성문 앞: 쉬어 가는 헌금함 → 기사 몇 → 성 안으로
        var box = Decor(f, "DonationBox", new Vector2(176f, -0.3f), new Vector2(0.8f, 1f), new Color(0.45f, 0.33f, 0.2f), -6);
        Decor(box.transform.parent, "DonationSlot", new Vector2(176f, 0.12f), new Vector2(0.5f, 0.08f), new Color(0.1f, 0.08f, 0.06f), -5);
        box.gameObject.AddComponent<DonationBox>().prompt = "헌금함";
        foreach (var x in new[] { 184f, 185f, 186f }) PlaceEnemy(enemies, k.knight, x, -0.8f);
        // 성 정문: 닿기만 하던 출구 대신 관성 돌진(또는 Q, 차지 공격)으로 부수고 들어간다 (2026-12-06 초안, CLAUDE.md 스테이지 3 끝)
        Barricade(f, "S3_CastleGate", 195.5f, -0.8f, 4.4f, 3f);
        var exit = new GameObject("StageExit").AddComponent<StageExit>();
        exit.transform.SetParent(f);
        exit.triggerX = 197.6f; // 부순 성문 너머
        exit.line = "…성 안에서 기다리는 자가 있다.";
        Checkpoints(f, new Vector2(103f, -3f), new Vector2(138f, -3f), new Vector2(172f, -0.8f));

        Hint(s, 100f, 116f, "안뜰", "떨어진 자리는 도움닫기가 모자라다. 가벽에 도끼를 박고 Q로 기사째 압사시켜라.");
        Hint(s, 116f, 138f, "성기사", "얼음(서리)이 도끼에 끼면 차지 공격을 가득 모아 내리찍어 깨라. 현상금 표식은 패링 충격파로 날린다.");
        Hint(s, 138f, 158f, "봉인진", "");
        Hint(s, 158f, 200f, "성문 앞", "헌금함 앞에서 F. 성문을 관성 돌진으로 들이받아 부수고 들어가면 돌파.");
        return exit;
    }
}
