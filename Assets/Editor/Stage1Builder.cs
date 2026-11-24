using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static SceneKit;

/// <summary>
/// 메뉴 Anathema > Build Stage 1 Scene : 스테이지 1 "무법자의 숲" (산적 + 도적, 수장 3인).
/// 기술을 처음 쓰는 순서대로 이어진다: 이동·평타 → 관성 돌진(가벽) → 몰려오는 산적과 압사·벽 오르기 → 도끼 E(협곡)
/// → 슈퍼 점프·내려찍기(소굴 입구) → 디버프 엘리트와 도둑(소굴) → 방패병(앞마당) → 수장전.
/// 높이 기준은 시험 필드와 같다: 올라가는 곳은 4.5칸 미만, 넘으면 안 되는 벽은 5칸 이상. 배치와 수치는 초안.
/// 적은 다시 나타나지 않는다 (스테이지용 수치 에셋 S1_*, 시험 필드 에셋을 바탕으로 만든다).
/// 주인공의 정체는 스테이지 1에서는 수배서로만 암시한다 (범죄자 수배서와 석방 도장).
/// </summary>
public static class Stage1Builder
{
    const string BanditPrefabPath = "Assets/Prefabs/S1_Bandit.prefab";

    static readonly Color Sky = new(0.11f, 0.09f, 0.1f);
    static readonly Color TreeColor = new(0.11f, 0.15f, 0.12f);
    static readonly Color TentColor = new(0.33f, 0.24f, 0.17f);
    static readonly Color CaveColor = new(0.07f, 0.06f, 0.07f);
    static readonly Color PaperColor = new(0.78f, 0.7f, 0.55f);

    class StageData
    {
        public EnemyData bandit, archer, brute, smoke, shackle, thief, shield;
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
        var arena = BuildYardAndArena(root, d, sections);

        var player = CreatePlayer(new Vector2(3f, 0f));
        var axe = CreateAxe(player);
        player.axe = axe;
        rig.target = player;

        var guide = new GameObject("FieldGuide").AddComponent<FieldGuide>();
        guide.sections = sections.ToArray();
        var flow = new GameObject("StageFlow").AddComponent<StageFlow>();
        flow.player = player;
        flow.stageName = "STAGE 1";
        flow.stageTitle = "무법자의 숲";
        var hud = new GameObject("StageHud").AddComponent<StageHud>();
        hud.player = player;
        hud.guide = guide;
        arena.name = "BossArena";

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, GameScenesMenu.Stage1Path);
        GameScenesMenu.RegisterBuildScenes();
        Debug.Log("[Anathema] Stage 1 scene built: " + GameScenesMenu.Stage1Path);
    }

    // ───────────────────────── 수치 에셋 ─────────────────────────
    static StageData LoadStageData()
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
            x.range = 12f; x.detectRange = 12f; x.projectileColor = new Color(0.9f, 0.85f, 0.7f);
        });
        d.brute = EnsureVariant("S1_Brute", E.melee, x => { x.respawns = false; x.barks = barks; x.color = new Color(0.55f, 0.3f, 0.22f); });
        d.smoke = EnsureVariant("S1_Caster_Smoke", E.casterSmoke, x => { x.respawns = false; x.barks = barks; });
        d.shackle = EnsureVariant("S1_Caster_Shackle", E.casterShackle, x => { x.respawns = false; x.barks = barks; });
        d.thief = EnsureVariant("S1_Thief", E.thief, x => { x.respawns = false; });
        d.shield = EnsureVariant("S1_ShieldBearer", E.shieldBearer, x => { x.respawns = false; x.barks = barks; });
        d.greed = BossData("Boss_Greed", new Color(0.85f, 0.65f, 0.2f));
        d.alchemist = BossData("Boss_Alchemist", new Color(0.38f, 0.55f, 0.35f));
        d.assassin = BossData("Boss_Assassin", new Color(0.3f, 0.26f, 0.36f));
        d.banditPrefab = SaveAlertedEnemyPrefab(d.bandit, BanditPrefabPath);
        return d;
    }

    /// <summary>수장 (네임드): 주인공과 비슷한 키, 한 방에 쓰러지지 않는다. 행동은 BossBase 쪽 컴포넌트가 맡는다 (attacks = false).</summary>
    static EnemyData BossData(string name, Color color) => EnsureVariant(name, E.melee, x =>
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
        foreach (var x in new[] { 18f, 19.2f, 20.4f }) PlaceEnemy(enemies, d.bandit, x, 0f);
        PlaceEnemy(enemies, d.archer, 31f, 0f);
        // 가벽 앞의 산적: 관성 돌진으로 휩쓸어 가벽째
        foreach (var x in new[] { 41.5f, 42.7f, 43.9f }) PlaceEnemy(enemies, d.bandit, x, 0f);
        Barricade(f, "S1_Barricade", 46f, 0f, 3f);
        // 야영지: 근접 베테랑 (패링 연습) + 끝없이 몰려오는 산적
        Decor(f, "Tent", new Vector2(60f, 1f), new Vector2(3.2f, 2f), TentColor, -11);
        Decor(f, "Tent", new Vector2(70f, 1f), new Vector2(3.2f, 2f), TentColor, -11);
        PlaceEnemy(enemies, d.brute, 55f, 0f);
        Spawner(f, d.banditPrefab, 56f, 80f, 1, 8, 3, 1.3f);
        // 낮은 벽(2.2) 앞의 산적: 압사하고 박힌 채 꼭대기를 잡고 오른다
        foreach (var x in new[] { 77.6f, 78.8f, 80f }) PlaceEnemy(enemies, d.bandit, x, 0f);
        Wall(f, "S1_LowWall", 82f, 84f, 0f, 2.2f);
        Checkpoints(f, new Vector2(3f, 0f), new Vector2(36f, 0f), new Vector2(50f, 0f), new Vector2(86f, 0f));

        Hint(s, 0f, 34f, "숲길", "A/D 이동, Space 점프. 좌클릭으로 공격한다 (마우스 쪽으로). 산적은 도끼 한 방이면 쓰러진다.");
        Hint(s, 34f, 50f, "가벽", "Shift를 누른 채 달리면 관성 돌진. 가속이 붙으면 앞의 적을 휩쓸어 밀고 가벽째 부수며 나아간다.");
        Hint(s, 50f, 88f, "야영지", "산적이 끝없이 몰려온다. 근접 공격은 R로 방패를 들고 우클릭으로 패링. 낮은 벽 앞으로 몰아 관성 돌진으로 한꺼번에 압사시키고, 벽에 박히면 벽 쪽 키로 올라가라.");
    }

    // ───────────────────────── 2. 협곡과 높은 바위 (x 88~112) ─────────────────────────
    static void BuildCanyon(Transform root, StageData d, List<FieldGuide.Section> s)
    {
        var f = Group(root, "B 협곡");
        // 구덩이 x 88~96: 건너편 절벽 옆면에 도끼를 박고 E
        Solid(f, "S1_Cliff", 96f, 108f, -10f, 1.8f, GroundColor);
        Solid(f, "S1_HighRock", 102f, 108f, 1.8f, 5.6f, WallColor);     // 높이 3.8: 슈퍼 점프로 오른다
        WeakFloor(f, "S1_WeakFloor (Slam 3+)", 108f, 112f, 1.8f);        // 바위(5.6)에서 떨어지며 내려찍기 (3.8칸)
        Checkpoints(f, new Vector2(98f, 1.8f));

        Hint(s, 88f, 100f, "협곡", "Ctrl을 누른 채 좌클릭을 누르고 있으면 도끼가 날아간다 (마우스로 조종). 건너편 절벽 옆면에 박고 E로 튕겨 올라 도끼 위에 선 뒤 점프.");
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

        var enemies = Group(f, "C_Enemies");
        foreach (var x in new[] { 117f, 118.2f }) PlaceEnemy(enemies, d.bandit, x, -3f);
        PlaceEnemy(enemies, d.smoke, 124f, -3f);
        PlaceEnemy(enemies, d.shackle, 134f, -3f);
        foreach (var x in new[] { 139f, 140.2f }) PlaceEnemy(enemies, d.bandit, x, -3f);
        var thief = PlaceEnemy(enemies, d.thief, 147f, -3f, brain: false);
        thief.AddComponent<EnemyThief>().smokeDef = d.debuffs.blind;
        Checkpoints(f, new Vector2(114f, -3f));

        Hint(s, 112f, 142f, "도적 소굴", "구체에 맞으면 봉인 디버프가 붙는다. 붉은 족쇄는 사슬을 도끼로 베어 끊고, 검은 연기(실명)는 연막을 던진 적(등불)을 처치하면 걷힌다.");
        Hint(s, 142f, 160f, "도둑", "도둑이 장비를 훔쳐 달아난다. 막다른 벽까지 몰아 처치하고 보따리를 주워라. 끝의 벽에 박히면 꼭대기를 잡고 올라간다.");
    }

    // ───────────────────────── 4. 앞마당과 수장전 (x 160~246, 땅 -0.8) ─────────────────────────
    static BossArena BuildYardAndArena(Transform root, StageData d, List<FieldGuide.Section> s)
    {
        var f = Group(root, "D 앞마당과 수장전");
        Ground(f, "S1_Ground_B", 160f, 246f, -0.8f, 3f);
        foreach (var x in new[] { 166f, 186f, 208f }) Decor(f, "Tree", new Vector2(x, 2.2f), new Vector2(0.9f, 6f), TreeColor, -12);

        var enemies = Group(f, "D_Enemies");
        foreach (var x in new[] { 170f, 171.2f, 172.4f }) PlaceEnemy(enemies, d.bandit, x, -0.8f);
        var shield = PlaceEnemy(enemies, d.shield, 181f, -0.8f);
        shield.AddComponent<EnemyShield>();
        shield.AddComponent<ChargeBlocker>();
        PlaceEnemy(enemies, d.archer, 192f, -0.8f);

        // 수장들의 수배서: 모두 풀려났다
        Poster(f, 197f, -0.8f, "현상수배 — '금니' 바르텔", "강도, 협박, 인신매매.", "석방 — 증거 불충분");
        Poster(f, 200f, -0.8f, "현상수배 — '독안개' 세룬", "독살 일곱 건.", "석방 — 증인 실종");
        Poster(f, 203f, -0.8f, "현상수배 — '무음' 카이로", "청부 살인.", "석방 — 감형");
        Checkpoints(f, new Vector2(162f, -0.8f), new Vector2(206f, -0.8f), new Vector2(215f, -0.8f));

        // 아레나 x 213~245: 들어오면 뒤의 문(212~213)이 닫힌다. 양쪽 벽은 슈퍼 점프로 못 넘는다 (Q로 들이받는 벽)
        var gate = Wall(f, "S1_ArenaGate", 212f, 213f, -0.8f, 12f);
        Wall(f, "S1_ArenaWall_Right", 245f, 246f, -6f, 12f);
        Decor(f, "Banner", new Vector2(222f, 4.5f), new Vector2(1.2f, 3f), new Color(0.45f, 0.1f, 0.1f), -11);
        Decor(f, "Banner", new Vector2(236f, 4.5f), new Vector2(1.2f, 3f), new Color(0.45f, 0.1f, 0.1f), -11);

        var bosses = Group(f, "Bosses");
        var dbf = d.debuffs;
        var assassin = PlaceEnemy(bosses, d.assassin, 225f, -0.8f, brain: false).AddComponent<BossAssassin>();
        Configure(assassin, "카이로", "무음", "…청부는 청부다. 네 목값은 이미 받았다.",
            "…놈들이 쓰러졌다고? 셈이 바뀌었군.", "…청부… 실패인가.");
        assassin.comboPayload = dbf.shackle;
        assassin.lungePayload = dbf.bounty;
        assassin.moveSpeed = 3.2f;
        assassin.cooldown = 1.6f;

        var greed = PlaceEnemy(bosses, d.greed, 232f, -0.8f, brain: false).AddComponent<BossGreed>();
        Configure(greed, "바르텔", "금니", "그 갑옷, 녹이면 금화 몇 닢이나 나오려나!",
            "이, 이 괴물이…! 얼마면 돼! 얼마면 살려 줄 거냐!", "돈이라면… 얼마든지… 있는데…");
        greed.lootPayload = dbf.loot;
        greed.henchmanPrefab = d.banditPrefab;
        greed.hireLeftX = 214.5f;
        greed.hireRightX = 243.5f;
        greed.cooldown = 2f;

        var alchemist = PlaceEnemy(bosses, d.alchemist, 240f, -0.8f, brain: false).AddComponent<BossAlchemist>();
        Configure(alchemist, "세룬", "독안개", "숨 쉬는 것부터 후회하게 해 주지.",
            "법정에서도 못 건드린 나를…! 독이 모자라겠군.", "해독제가… 없는 독이었나…");
        alchemist.smokePayload = dbf.blind;
        alchemist.bindPayload = dbf.bind;
        alchemist.moveSpeed = 2.2f;
        alchemist.cooldown = 2.2f;

        var groupGo = new GameObject("BossGroup");
        groupGo.transform.SetParent(f);
        var group = groupGo.AddComponent<BossGroup>();
        group.bosses = new BossBase[] { assassin, greed, alchemist };

        var arena = new GameObject("BossArena").AddComponent<BossArena>();
        arena.transform.SetParent(f);
        arena.group = group;
        arena.triggerX = 216f;
        arena.entryGate = gate;
        arena.bannerTitle = "무법자의 수장들";

        Hint(s, 160f, 190f, "앞마당", "방패병은 정면 공격과 던진 도끼를 막고 관성 돌진도 버틴다. 서서 좌클릭을 누르고 있다가 떼면 차지 내리찍기: 방패를 반으로 가른다.");
        Hint(s, 190f, 212f, "수배서", "");
        Hint(s, 212f, 246f, "수장전", "셋이 차례로 덤빈다. 공격이 노랗게 빛나면 패링. 관성 돌진으로 휩쓸어 벽에 처박으면 크게 다친다. 돈을 노리는 수장이 장비를 훔치면 아무 공격이나 맞혀 떨어뜨려라.");
        return arena;
    }

    // ───────────────────────── 도우미 ─────────────────────────
    static Transform Group(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent);
        return t;
    }

    /// <summary>나무 기둥에 붙은 수배서 (feet = 땅 높이).</summary>
    static void Poster(Transform p, float x, float feet, string title, string body, string stamp)
    {
        Decor(p, "Post", new Vector2(x, feet + 0.8f), new Vector2(0.15f, 1.6f), new Color(0.3f, 0.22f, 0.15f), -9);
        var paper = Decor(p, "WantedPoster", new Vector2(x, feet + 1.7f), new Vector2(0.75f, 0.95f), PaperColor, -8);
        Decor(paper.transform.parent, "Portrait", new Vector2(x, feet + 1.8f), new Vector2(0.45f, 0.4f), new Color(0.35f, 0.3f, 0.25f), -7);
        var w = paper.gameObject.AddComponent<WantedPoster>();
        w.title = title;
        w.body = body;
        w.stamp = stamp;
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

    static void Configure(BossBase b, string name, string epithet, string intro, string enrage, string death)
    {
        b.displayName = name;
        b.epithet = epithet;
        b.introLine = intro;
        b.enrageLine = enrage;
        b.deathLine = death;
    }
}
