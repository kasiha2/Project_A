using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 메뉴 Anathema > Build Prototype Scene : 임시 도형으로 만든 조작 테스트 맵을 생성한다.
/// 다시 실행하면 씬을 새로 만든다(기존 Prototype.unity 덮어씀).
/// </summary>
public static class PrototypeSceneBuilder
{
    const string ScenePath = "Assets/Scenes/Prototype.unity";
    const string SpritePath = "Assets/Art/Placeholder/Square.png";
    const string MaterialPath = "Assets/Settings/NoFriction.physicsMaterial2D";

    const int GroundLayer = 6, PlayerLayer = 7, EnemyLayer = 8;

    static Sprite square;
    static PhysicsMaterial2D noFriction;

    static readonly Color GroundColor = new(0.28f, 0.3f, 0.27f);
    static readonly Color WallColor = new(0.22f, 0.23f, 0.25f);
    static readonly Color BarricadeColor = new(0.55f, 0.38f, 0.2f);
    static readonly Color WeakFloorColor = new(0.62f, 0.55f, 0.4f);
    static readonly Color EnemyColor = new(0.75f, 0.2f, 0.18f);

    [MenuItem("Anathema/Build Prototype Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        EnsureLayer(GroundLayer, "Ground");
        EnsureLayer(PlayerLayer, "Player");
        EnsureLayer(EnemyLayer, "Enemy");
        // 적끼리는 부딪힌다 (밀면 서로 밀린다). 압사 줄에 끼었을 때만 PlayerController가 한꺼번에 처리한다.
        Physics2D.IgnoreLayerCollision(EnemyLayer, EnemyLayer, false);
        square = EnsureSquareSprite();
        noFriction = EnsureNoFriction();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ── Light / Camera ──
        var lightGo = new GameObject("Global Light 2D");
        var light = lightGo.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Global;
        light.intensity = 1f;

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.position = new Vector3(0f, 2f, -10f);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 7f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.08f, 0.08f, 0.11f);
        var rig = camGo.AddComponent<CameraRig>();

        // ── Level ──
        var level = new GameObject("Level").transform;
        // 구역 1: 평지 + 바리케이드 (돌진으로 파괴)
        Block(level, "Ground_Start", new Vector2(4f, -1f), new Vector2(32f, 2f), GroundColor);
        Block(level, "Wall_Left", new Vector2(-12.5f, 4f), new Vector2(1f, 10f), WallColor);
        var barricade = Block(level, "Barricade (Charge)", new Vector2(15f, 1.5f), new Vector2(0.8f, 3f), BarricadeColor);
        barricade.AddComponent<Breakable>().breakBy = BreakFlags.Charge;

        // 구역 2: 구덩이 (x 20~30, 돌진 점프 + 더블 점프로도 못 건넘) → 건너편 벽에 도끼를 박고 몸을 날린다
        Block(level, "Cliff", new Vector2(33.5f, -4.1f), new Vector2(7f, 11.8f), GroundColor);

        // 구역 3: 약한 바닥 (3칸 이상 높이에서 내려찍기로만 파괴 → 슈퍼 점프 + 내려찍기) → 아래 방
        // 아래 방: 끝 벽에 도끼를 박고 몸을 날리면 경로의 적을 벽에 몰아 압사시킬 수 있다
        var weak = Block(level, "WeakFloor (Slam 3+)", new Vector2(39f, 1.55f), new Vector2(4f, 0.5f), WeakFloorColor);
        var weakBreak = weak.AddComponent<Breakable>();
        weakBreak.breakBy = BreakFlags.Slam;
        weakBreak.minSlamHeight = 3f;
        weakBreak.debrisColor = WeakFloorColor;
        Block(level, "Room_Floor", new Vector2(45f, -6.5f), new Vector2(16f, 7f), GroundColor);
        Block(level, "Room_Ceiling", new Vector2(47f, 0.9f), new Vector2(12f, 1.8f), GroundColor);
        Block(level, "Wall_End", new Vector2(53.5f, 2.5f), new Vector2(1f, 11f), WallColor);

        // ── Checkpoints ──
        var cps = new GameObject("Checkpoints").transform;
        Checkpoint(cps, new Vector2(0f, 0f));
        Checkpoint(cps, new Vector2(17.5f, 0f));
        Checkpoint(cps, new Vector2(33f, 1.8f));
        Checkpoint(cps, new Vector2(44f, -3f));

        // ── Player / Axe ──
        var player = CreatePlayer(new Vector2(0f, 0f));
        var axe = CreateAxe(player);
        player.axe = axe;
        rig.target = player;

        // ── Enemies ──
        var enemies = new GameObject("Enemies").transform;
        foreach (var p in new[]
                 {
                     new Vector2(-11.4f, 0.8f), // 왼쪽 벽 앞: 돌진 압사 테스트
                     new Vector2(5f, 0.8f), new Vector2(8f, 0.8f), new Vector2(12f, 0.8f),
                     new Vector2(34.5f, 2.6f),
                     new Vector2(40f, -2.2f), new Vector2(43f, -2.2f), new Vector2(46f, -2.2f),
                 })
            CreateEnemy(enemies, p);

        // ── 튜토리얼 필드 (기본 코스와 멀리 떨어진 곳, 숫자 키로 순간이동) ──
        var fields = new GameObject("TutorialFields").transform;
        var spawns = new Transform[8];
        spawns[0] = Spawn(fields, "Spawn_0 (기본 코스)", new Vector2(0f, 0f));

        // 1번: 긴 평지. 왼쪽 부서지지 않는 벽, 오른쪽 부서지는 벽과 그 너머 절벽
        var f1 = new GameObject("Field1 (벽 / 부서지는 벽 / 절벽)").transform;
        f1.SetParent(fields);
        Block(f1, "F1_Ground", new Vector2(118f, -1f), new Vector2(36f, 2f), GroundColor);         // x 100~136, 136 너머는 절벽
        Block(f1, "F1_Wall_Left", new Vector2(99.5f, 4f), new Vector2(1f, 10f), WallColor);
        var f1Break = Block(f1, "F1_BreakableWall", new Vector2(130f, 2.5f), new Vector2(0.8f, 5f), BarricadeColor);
        f1Break.AddComponent<Breakable>().breakBy = BreakFlags.Charge;
        spawns[1] = Spawn(fields, "Spawn_1", new Vector2(115f, 0f));

        // 2번: 기본 코스와 같은 구조의 약한 바닥(3칸 이상 내려찍기) + 아래 방
        var f2 = new GameObject("Field2 (약한 바닥 + 아래 방)").transform;
        f2.SetParent(fields);
        Block(f2, "F2_Wall_Left", new Vector2(195.5f, 3f), new Vector2(1f, 12f), WallColor);
        Block(f2, "F2_Ground_Left", new Vector2(202f, -5f), new Vector2(12f, 10f), GroundColor);   // x 196~208, 위 0
        var f2Weak = Block(f2, "F2_WeakFloor (Slam 3+)", new Vector2(210f, -0.25f), new Vector2(4f, 0.5f), WeakFloorColor);
        var f2WeakBreak = f2Weak.AddComponent<Breakable>();
        f2WeakBreak.breakBy = BreakFlags.Slam;
        f2WeakBreak.minSlamHeight = 3f;
        f2WeakBreak.debrisColor = WeakFloorColor;
        Block(f2, "F2_Room_Floor", new Vector2(216f, -8.3f), new Vector2(16f, 7f), GroundColor);   // 방 바닥 위 -4.8
        Block(f2, "F2_Room_Ceiling", new Vector2(218f, -0.9f), new Vector2(12f, 1.8f), GroundColor);
        Block(f2, "F2_Wall_End", new Vector2(224.5f, 0.7f), new Vector2(1f, 11f), WallColor);
        spawns[2] = Spawn(fields, "Spawn_2", new Vector2(202f, 0f));

        // 3번: 왼쪽에만 부서지지 않는 벽. 플레이어는 평지 중앙, 왼쪽 적 3 / 오른쪽 적 3
        //  - 왼쪽: 돌진으로 벽에 몰아 압사 실험
        //  - 오른쪽: 관성 돌진을 쓰다 끊고 25도로 날리기 실험
        var f3 = new GameObject("Field3 (적 실험)").transform;
        f3.SetParent(fields);
        Block(f3, "F3_Ground", new Vector2(330f, -1f), new Vector2(60f, 2f), GroundColor);         // x 300~360
        Block(f3, "F3_Wall_Left", new Vector2(299.5f, 4f), new Vector2(1f, 10f), WallColor);
        spawns[3] = Spawn(fields, "Spawn_3", new Vector2(320f, 0f));

        // 4번: 2층 구조. 1층에서 도끼를 던져 2층 모서리를 감아 돌리고(관절), Q로 모서리까지 날아가 가장자리를 잡고 올라간다
        var f4 = new GameObject("Field4 (2층: 관절 사슬 / 가장자리 잡기)").transform;
        f4.SetParent(fields);
        Block(f4, "F4_Ground", new Vector2(420f, -1f), new Vector2(40f, 2f), GroundColor);          // x 400~440
        Block(f4, "F4_Wall_Left", new Vector2(399.5f, 5f), new Vector2(1f, 12f), WallColor);
        Block(f4, "F4_Upper", new Vector2(416f, 4f), new Vector2(8f, 1f), GroundColor);             // 2층 바닥 x 412~420, 위 4.5
        Block(f4, "F4_Upper_Wall", new Vector2(420.5f, 6.75f), new Vector2(1f, 4.5f), WallColor);   // 2층 오른쪽 벽 (도끼 박기용, 사슬 14칸 안)
        spawns[4] = Spawn(fields, "Spawn_4", new Vector2(408f, 0f));

        // 5번: 모든 기능을 한 번씩 써 보는 코스 (왼쪽 → 오른쪽)
        BuildField5(fields, spawns);

        // 6번: 방패 시험장. 앞에 근접 적 2, 멀리 투사체 적 1, 뒤에 투사체 적 1 (등 방패 자동 방어 시험)
        BuildField6(fields, spawns);

        // 7번: 디버프 시험장. 족쇄 / 무장 봉쇄 / 중압 / 현상금 표식 / 연막(실명)을 거는 적과 약탈 도둑
        BuildField7(fields, spawns);

        var fieldEnemies = new GameObject("FieldEnemies").transform;
        foreach (var p in new[]
                 {
                     new Vector2(213f, -4.0f), new Vector2(216f, -4.0f), new Vector2(219f, -4.0f), // 2번 아래 방
                     new Vector2(306f, 0.8f), new Vector2(309f, 0.8f), new Vector2(312f, 0.8f),    // 3번 왼쪽
                     new Vector2(328f, 0.8f), new Vector2(331f, 0.8f), new Vector2(334f, 0.8f),    // 3번 오른쪽
                     new Vector2(417f, 5.3f),                                                       // 4번 2층 위
                 })
            CreateEnemy(fieldEnemies, p);

        var teleporter = new GameObject("FieldTeleporter").AddComponent<FieldTeleporter>();
        teleporter.player = player;
        teleporter.spawns = spawns;

        // ── HUD ──
        var hud = new GameObject("DebugHud").AddComponent<DebugHud>();
        hud.player = player;

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        Debug.Log("[Anathema] Prototype scene built: " + ScenePath);
    }

    // ───────────────────────── Builders ─────────────────────────
    static GameObject Block(Transform parent, string name, Vector2 center, Vector2 size, Color color)
    {
        var go = new GameObject(name) { layer = GroundLayer };
        go.transform.SetParent(parent);
        go.transform.position = center;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.color = color;
        go.AddComponent<BoxCollider2D>();
        return go;
    }

    /// <summary>6번 필드: 방패 시험장 (x 700~740, 바닥 위 0).</summary>
    static void BuildField6(Transform fields, Transform[] spawns)
    {
        var f6 = new GameObject("Field6 (방패 시험장)").transform;
        f6.SetParent(fields);
        Block(f6, "F6_Ground", new Vector2(720f, -1f), new Vector2(40f, 2f), GroundColor);
        Block(f6, "F6_Wall_Left", new Vector2(699.5f, 4f), new Vector2(1f, 10f), WallColor);
        Block(f6, "F6_Wall_Right", new Vector2(740.5f, 4f), new Vector2(1f, 10f), WallColor);

        var enemies = new GameObject("F6_Enemies").transform;
        enemies.SetParent(f6);
        foreach (var x in new[] { 716f, 718f })
            CreateEnemy(enemies, new Vector2(x, 0.8f)).AddComponent<EnemyAttacker>().kind = EnemyAttacker.Kind.Melee;
        foreach (var x in new[] { 732f, 704f })
        {
            var a = CreateEnemy(enemies, new Vector2(x, 0.8f)).AddComponent<EnemyAttacker>();
            a.kind = EnemyAttacker.Kind.Ranged;
            a.range = 14f;
            a.verticalRange = 4f;
            a.telegraphTime = 0.7f;
            a.cooldown = 2.2f;
        }
        spawns[6] = Spawn(fields, "Spawn_6", new Vector2(712f, 0f));
    }

    /// <summary>
    /// 5번 필드: 모든 기능을 한 번씩 써 보는 코스. 구간 경계는 DebugHud의 힌트와 맞춘다.
    ///  1) x 500~518  시작: 왼쪽 벽 앞 적 3 (평타 / 관성 돌진 압사)
    ///  2) x 518~545  부서지는 벽(520) → 활주로 적 3 → 높은 벽(545) (관성 돌진 벽 파괴, 휘말림, 압사 / 끊고 날리기)
    ///  3) x 545~548  높은 벽(높이 5): 도끼를 넘겨 조종해 박고 → 관절 → Q 가장자리 잡기
    ///  4) x 548~556  구덩이: 건너편 절벽에 도끼 → E로 튕겨 올라 발판
    ///  5) x 556~577  절벽 위 약한 바닥(슈퍼 점프 + 내려찍기) → 아래 방 적 3 → 부서지는 벽(576)에 Q 돌진
    ///  6) x 577~595  2층 구조: 도끼 조종으로 2층 적 맞히기, 관절 + 가장자리 잡기
    ///  7) x 595~630  아레나: 적 4 + 끝 벽(부서지지 않음)
    /// </summary>
    static void BuildField5(Transform fields, Transform[] spawns)
    {
        var f5 = new GameObject("Field5 (종합 코스)").transform;
        f5.SetParent(fields);

        // 1~3 구간 바닥 (위 0), 구덩이 x 548~556
        Block(f5, "F5_Ground_A", new Vector2(524f, -1f), new Vector2(48f, 2f), GroundColor);          // x 500~548
        Block(f5, "F5_Wall_Start", new Vector2(499.5f, 4f), new Vector2(1f, 10f), WallColor);
        var b1 = Block(f5, "F5_Breakable_1", new Vector2(520f, 2.5f), new Vector2(0.8f, 5f), BarricadeColor);
        b1.AddComponent<Breakable>().breakBy = BreakFlags.Charge;
        Block(f5, "F5_TallWall", new Vector2(545.5f, 2.5f), new Vector2(1f, 5f), WallColor);         // x 545~546, 높이 5

        // 4~5 구간: 절벽(위 1.8), 약한 바닥, 아래 방
        Block(f5, "F5_Cliff", new Vector2(559f, -4.1f), new Vector2(6f, 11.8f), GroundColor);          // x 556~562
        var weak = Block(f5, "F5_WeakFloor (Slam 3+)", new Vector2(564f, 1.55f), new Vector2(4f, 0.5f), WeakFloorColor);
        var weakB = weak.AddComponent<Breakable>();
        weakB.breakBy = BreakFlags.Slam;
        weakB.minSlamHeight = 3f;
        weakB.debrisColor = WeakFloorColor;
        Block(f5, "F5_Room_Ceiling", new Vector2(571f, 0.9f), new Vector2(10f, 1.8f), GroundColor);   // x 566~576
        // 천장 위를 걸어가 방을 건너뛰지 못하게 막는 벽 (높이 5.2: 슈퍼 점프로 못 넘는다)
        Block(f5, "F5_RoofWall", new Vector2(575.5f, 4.4f), new Vector2(1f, 5.2f), WallColor);       // x 575~576, y 1.8~7
        Block(f5, "F5_Ground_B", new Vector2(596f, -6.5f), new Vector2(68f, 7f), GroundColor);        // x 562~630, 위 -3
        var b2 = Block(f5, "F5_Breakable_Room", new Vector2(576.4f, -1.5f), new Vector2(0.8f, 3f), BarricadeColor);
        b2.AddComponent<Breakable>().breakBy = BreakFlags.Charge;

        // 6 구간: 2층
        Block(f5, "F5_Upper", new Vector2(588f, 1f), new Vector2(8f, 1f), GroundColor);               // x 584~592, 위 1.5 (바닥에서 4.5)
        Block(f5, "F5_Upper_Wall", new Vector2(592.5f, 3.75f), new Vector2(1f, 4.5f), WallColor);

        // 7 구간: 아레나 끝 벽
        Block(f5, "F5_Wall_End", new Vector2(630.5f, 2f), new Vector2(1f, 10f), WallColor);

        // 체크포인트
        var cps = new GameObject("F5_Checkpoints").transform;
        cps.SetParent(f5);
        foreach (var cp in new[]
                 {
                     new Vector2(512f, 0f), new Vector2(546.6f, 0f), new Vector2(558f, 1.8f),
                     new Vector2(564f, -3f), new Vector2(580f, -3f), new Vector2(600f, -3f),
                 })
            Checkpoint(cps, cp);

        // 적
        var enemies = new GameObject("F5_Enemies").transform;
        enemies.SetParent(f5);
        foreach (var e in new[]
                 {
                     new Vector2(504f, 0.8f), new Vector2(505.6f, 0.8f), new Vector2(507.2f, 0.8f),   // 1
                     new Vector2(526f, 0.8f), new Vector2(530f, 0.8f), new Vector2(534f, 0.8f),       // 2
                     new Vector2(568f, -2.2f), new Vector2(570.5f, -2.2f), new Vector2(573f, -2.2f),  // 5 아래 방
                     new Vector2(589f, 2.3f),                                                          // 6 2층 위
                     new Vector2(605f, -2.2f), new Vector2(609f, -2.2f), new Vector2(613f, -2.2f), new Vector2(617f, -2.2f), // 7
                 })
            CreateEnemy(enemies, e);

        spawns[5] = Spawn(fields, "Spawn_5", new Vector2(512f, 0f));
    }

    static Transform Spawn(Transform parent, string name, Vector2 feet)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent);
        t.position = feet;
        return t;
    }

    static void Checkpoint(Transform parent, Vector2 feet)
    {
        var go = new GameObject("Checkpoint");
        go.transform.SetParent(parent);
        go.transform.position = feet;
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.offset = new Vector2(0f, 2f);
        box.size = new Vector2(1f, 4f);
        go.AddComponent<global::Checkpoint>();
    }

    static SpriteRenderer Part(Transform parent, string name, Vector2 localPos, Vector2 size, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    static PlayerController CreatePlayer(Vector2 feet)
    {
        var go = new GameObject("Player") { layer = PlayerLayer };
        go.transform.position = feet;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 4f;
        rb.mass = 5f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var capsule = go.AddComponent<CapsuleCollider2D>();
        capsule.size = new Vector2(0.9f, 1.8f);
        capsule.offset = new Vector2(0f, 0.9f);
        capsule.sharedMaterial = noFriction;

        var visual = new GameObject("Visual").transform;
        visual.SetParent(go.transform, false);
        var body = Part(visual, "Body", new Vector2(0f, 0.9f), new Vector2(0.9f, 1.8f), new Color(0.55f, 0.58f, 0.63f), 6);
        Part(visual, "Visor", new Vector2(0.22f, 1.5f), new Vector2(0.45f, 0.12f), new Color(0.1f, 0.1f, 0.12f), 7);
        Part(visual, "Shield (back)", new Vector2(-0.52f, 0.95f), new Vector2(0.2f, 1.5f), new Color(0.38f, 0.32f, 0.26f), 5);
        var hand = new GameObject("Hand").transform;
        hand.SetParent(visual, false);
        hand.localPosition = new Vector3(0.55f, 1.05f, 0f);

        var pc = go.AddComponent<PlayerController>();
        pc.visual = visual;
        pc.hand = hand;
        pc.body = body;
        pc.groundMask = 1 << GroundLayer;
        pc.hittableMask = (1 << GroundLayer) | (1 << EnemyLayer);
        // 기능 컴포넌트(PlayerInput, PlayerMotor 등)는 PlayerController의 RequireComponent로 함께 붙는다
        pc.GetComponent<PlayerMelee>().attacks = EnsureAttackSet();
        return pc;
    }

    static Axe CreateAxe(PlayerController owner)
    {
        var go = new GameObject("Axe");
        go.transform.position = owner.hand.position;

        var visual = new GameObject("Visual").transform;
        visual.SetParent(go.transform, false);
        Part(visual, "Handle", Vector2.zero, new Vector2(0.12f, 0.9f), new Color(0.45f, 0.3f, 0.18f), 8);
        Part(visual, "Head", new Vector2(0.14f, 0.32f), new Vector2(0.38f, 0.3f), new Color(0.8f, 0.82f, 0.85f), 9);

        var plat = new GameObject("Platform") { layer = GroundLayer };
        plat.transform.SetParent(go.transform, false);
        var box = plat.AddComponent<BoxCollider2D>();
        box.size = new Vector2(1.1f, 0.2f);
        box.usedByEffector = true;
        var eff = plat.AddComponent<PlatformEffector2D>();
        eff.useOneWay = true;
        eff.surfaceArc = 170f;

        var axe = go.AddComponent<Axe>();
        axe.owner = owner;
        axe.visual = visual;
        axe.platform = box;
        axe.groundMask = 1 << GroundLayer;
        axe.hittableMask = (1 << GroundLayer) | (1 << EnemyLayer);
        return axe;
    }

    static GameObject CreateEnemy(Transform parent, Vector2 center) => CreateEnemy(parent, center, new Vector2(0.8f, 1.6f), EnemyColor, "Enemy");

    static GameObject CreateEnemy(Transform parent, Vector2 center, Vector2 size, Color color, string name)
    {
        var go = new GameObject(name) { layer = EnemyLayer };
        if (parent) go.transform.SetParent(parent);
        go.transform.position = center;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 4f;
        rb.mass = 1f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var box = go.AddComponent<BoxCollider2D>();
        box.size = size;
        box.sharedMaterial = noFriction;

        var body = Part(go.transform, "Body", Vector2.zero, size, color, 5);
        go.AddComponent<Enemy>(); // EnemyMotor, EnemyHealth, EnemyView가 함께 붙는다
        go.GetComponent<EnemyView>().body = body;
        return go;
    }

    // ───────────────────────── 디버프 / 적 데이터 ─────────────────────────
    const string DebuffDir = "Assets/Settings/Data/Debuffs";
    const string GruntPrefabPath = "Assets/Prefabs/Grunt.prefab";

    /// <summary>디버프 정의 에셋. 이미 있으면 그대로 쓴다 (조정한 수치를 덮어쓰지 않는다). 새로 만들 때만 configure.</summary>
    static T EnsureDebuff<T>(string name, System.Action<T> configure) where T : DebuffDef
    {
        string path = $"{DebuffDir}/{name}.asset";
        var def = AssetDatabase.LoadAssetAtPath<T>(path);
        if (def) return def;
        Directory.CreateDirectory(DebuffDir);
        def = ScriptableObject.CreateInstance<T>();
        configure(def);
        AssetDatabase.CreateAsset(def, path);
        AssetDatabase.SaveAssets();
        return def;
    }

    /// <summary>현상금 표식으로 추가 스폰되는 잡몹 프리팹: 골반 높이, 도끼 한 방, 달려들어 내려친다, 다시 나타나지 않는다.</summary>
    static GameObject EnsureGruntPrefab()
    {
        var go = CreateEnemy(null, Vector2.zero, new Vector2(0.65f, 1.0f), new Color(0.8f, 0.42f, 0.3f), "Grunt");
        go.GetComponent<EnemyHealth>().maxHp = 1;
        go.GetComponent<EnemyHealth>().respawns = false;
        var atk = go.AddComponent<EnemyAttacker>();
        atk.kind = EnemyAttacker.Kind.Melee;
        atk.range = 1.3f;
        atk.meleeReach = 1.6f;
        atk.telegraphTime = 0.5f;
        atk.cooldown = 1.6f;
        go.AddComponent<EnemyChaser>();
        Directory.CreateDirectory(Path.GetDirectoryName(GruntPrefabPath));
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, GruntPrefabPath);
        Object.DestroyImmediate(go);
        return prefab;
    }

    /// <summary>
    /// 7번 필드: 디버프 시험장 (x 800~850, 바닥 위 0). 오른쪽 끝(x 850)은 넘을 수 없는 높은 벽: 약탈 도둑의 막다른 길.
    /// 디버프를 거는 원거리 적은 사거리 7 안에 들어오면 공격한다(왼쪽부터 족쇄, 무장 봉쇄, 중압, 현상금 표식, 연막).
    /// </summary>
    static void BuildField7(Transform fields, Transform[] spawns)
    {
        var shackle = EnsureDebuff<ShackleDef>("Shackle", d => { d.displayName = "족쇄"; d.part = BodyPart.Feet; d.restrictsMovement = true; d.maxStacks = 3; });
        var bind = EnsureDebuff<BindDef>("Bind", d => { d.displayName = "무장 봉쇄"; d.part = BodyPart.Torso; });
        var weight = EnsureDebuff<WeightDef>("Weight", d => { d.displayName = "중압"; d.part = BodyPart.Back; d.restrictsMovement = true; });
        var bounty = EnsureDebuff<BountyDef>("Bounty", d => { d.displayName = "현상금 표식"; d.part = BodyPart.Head; });
        var blind = EnsureDebuff<BlindDef>("Blind", d => { d.displayName = "실명"; d.part = BodyPart.Sight; });
        var loot = EnsureDebuff<LootDef>("Loot", d => { d.displayName = "약탈"; d.part = BodyPart.Gear; d.maxStacks = 2; });
        bounty.gruntPrefab = EnsureGruntPrefab();
        EditorUtility.SetDirty(bounty);
        AssetDatabase.SaveAssets();

        var f7 = new GameObject("Field7 (디버프 시험장)").transform;
        f7.SetParent(fields);
        Block(f7, "F7_Ground", new Vector2(825f, -1f), new Vector2(50f, 2f), GroundColor);          // x 800~850
        Block(f7, "F7_Wall_Left", new Vector2(799.5f, 4f), new Vector2(1f, 10f), WallColor);
        Block(f7, "F7_DeadEndWall", new Vector2(850.5f, 2f), new Vector2(1f, 4f), WallColor);      // 높이 4: 도둑이 못 넘는다
        Block(f7, "F7_Ground_Beyond", new Vector2(860.5f, -1f), new Vector2(19f, 2f), GroundColor); // 벽 너머 (도끼로 넘어가는 곳)
        Block(f7, "F7_Wall_Right", new Vector2(870.5f, 4f), new Vector2(1f, 10f), WallColor);

        var enemies = new GameObject("F7_Enemies").transform;
        enemies.SetParent(f7);
        // 엘리트 크기: 주인공 어깨 높이
        Vector2 eliteSize = new(0.75f, 1.45f);
        (float x, DebuffDef def, Color c, string name)[] casters =
        {
            (809f, shackle, new Color(0.9f, 0.2f, 0.25f), "Caster_Shackle"),
            (815f, bind, new Color(0.7f, 0.35f, 1f), "Caster_Bind"),
            (821f, weight, new Color(0.55f, 0.5f, 0.45f), "Caster_Weight"),
            (827f, bounty, new Color(0.95f, 0.4f, 0.1f), "Caster_Bounty"),
            (833f, blind, new Color(0.25f, 0.25f, 0.28f), "Caster_Smoke"),
        };
        foreach (var (x, def, c, name) in casters)
        {
            var go = CreateEnemy(enemies, new Vector2(x, 0.75f), eliteSize, Color.Lerp(EnemyColor, c, 0.6f), name);
            var a = go.AddComponent<EnemyAttacker>();
            a.kind = EnemyAttacker.Kind.Ranged;
            a.range = 7f;
            a.verticalRange = 4f;
            a.telegraphTime = 0.8f;
            a.cooldown = 3.5f;
            a.projectileSpeed = 8f;
            a.projectileColor = c;
            a.payload = def;
        }
        var thief = CreateEnemy(enemies, new Vector2(842f, 0.75f), eliteSize, new Color(0.85f, 0.7f, 0.25f), "Thief");
        thief.GetComponent<EnemyHealth>().maxHp = 4;
        var ta = thief.AddComponent<EnemyAttacker>();
        ta.kind = EnemyAttacker.Kind.Melee;
        ta.range = 1.4f;
        ta.meleeReach = 1.8f;
        ta.telegraphTime = 0.45f;
        ta.cooldown = 1.2f;
        ta.payload = loot;
        thief.AddComponent<EnemyThief>().smokeDef = blind;

        spawns[7] = Spawn(fields, "Spawn_7", new Vector2(803f, 0f));
    }

    // ───────────────────────── Assets / Settings ─────────────────────────
    static void EnsureLayer(int index, string name)
    {
        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layer = tagManager.FindProperty("layers").GetArrayElementAtIndex(index);
        if (string.IsNullOrEmpty(layer.stringValue))
        {
            layer.stringValue = name;
            tagManager.ApplyModifiedProperties();
        }
        else if (layer.stringValue != name)
        {
            Debug.LogWarning($"[Anathema] Layer {index} is '{layer.stringValue}', expected '{name}'.");
        }
    }

    static Sprite EnsureSquareSprite()
    {
        if (!File.Exists(SpritePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SpritePath));
            var tex = new Texture2D(16, 16);
            var pixels = new Color32[16 * 16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            File.WriteAllBytes(SpritePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(SpritePath);

            var importer = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 16;
            importer.filterMode = FilterMode.Point;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
    }

    const string AttackSetPath = "Assets/Settings/Data/PlayerAttacks.asset";

    /// <summary>주인공 공격 수치 에셋. 이미 있으면 그대로 쓴다 (밸런스 조정한 값을 덮어쓰지 않는다).</summary>
    static AttackSet EnsureAttackSet()
    {
        var set = AssetDatabase.LoadAssetAtPath<AttackSet>(AttackSetPath);
        if (set) return set;
        Directory.CreateDirectory(Path.GetDirectoryName(AttackSetPath));
        set = ScriptableObject.CreateInstance<AttackSet>();
        AssetDatabase.CreateAsset(set, AttackSetPath);
        AssetDatabase.SaveAssets();
        return set;
    }

    static PhysicsMaterial2D EnsureNoFriction()
    {
        var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(MaterialPath);
        if (mat) return mat;
        mat = new PhysicsMaterial2D("NoFriction") { friction = 0f, bounciness = 0f };
        AssetDatabase.CreateAsset(mat, MaterialPath);
        AssetDatabase.SaveAssets();
        return mat;
    }
}
