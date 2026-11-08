using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 메뉴 Anathema > Build Prototype Scene : 임시 도형으로 만든 시험 필드 1~7을 생성한다 (1~6 기술 모음, 7 종합 교장).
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

        // ── 시험 필드 (숫자 키 1~7로 이동, 누르면 그 필드를 처음부터) ──
        // 1~6: 쉬운 기술부터 차례로 (1 이동·평타·슈퍼 점프·내려찍기 → 2 관성 돌진 → 3 도끼 기본 → 4 도끼 고급 → 5 방패와 적 → 6 디버프)
        // 7: 모든 기술을 한 번씩 쓰며 끝까지 가는 종합 교장
        // 높이 기준: 슈퍼 점프 최대 4.5칸. 올라가야 하는 곳은 4.5 미만, 슈퍼 점프로 넘으면 안 되는 벽은 5 이상.
        var data = LoadData();
        var fields = new GameObject("Fields").transform;
        var guide = new GameObject("FieldGuide").AddComponent<FieldGuide>();
        var sections = new List<FieldGuide.Section>();
        var spawns = new Transform[8];
        BuildField1(fields, spawns, sections);
        BuildField2(fields, spawns, sections);
        BuildField3(fields, spawns, sections);
        BuildField4(fields, spawns, sections);
        BuildField5(fields, spawns, sections);
        BuildField6(fields, spawns, sections, data);
        BuildField7(fields, spawns, sections, data);
        guide.sections = sections.ToArray();

        // ── Player / Axe ──
        var player = CreatePlayer(spawns[1].position);
        var axe = CreateAxe(player);
        player.axe = axe;
        rig.target = player;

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

    // ───────────────────────── 필드 도우미 ─────────────────────────
    /// <summary>x0~x1, y0~y1 범위를 채우는 지형 블록.</summary>
    static GameObject Rect(Transform p, string name, float x0, float x1, float y0, float y1, Color c) =>
        Block(p, name, new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f), new Vector2(x1 - x0, y1 - y0), c);

    /// <summary>위가 top인 땅 (두께 depth).</summary>
    static GameObject Ground(Transform p, string name, float x0, float x1, float top, float depth = 2f) =>
        Rect(p, name, x0, x1, top - depth, top, GroundColor);

    static GameObject Wall(Transform p, string name, float x0, float x1, float y0, float y1) => Rect(p, name, x0, x1, y0, y1, WallColor);

    /// <summary>관성 돌진(과 도끼 돌진)으로 부서지는 가벽.</summary>
    static void Barricade(Transform p, string name, float x, float bottom, float height)
    {
        Rect(p, name, x - 0.4f, x + 0.4f, bottom, bottom + height, BarricadeColor).AddComponent<Breakable>().breakBy = BreakFlags.Charge;
    }

    /// <summary>minHeight칸 이상에서 내려찍어야 부서지는 약한 바닥 (두께 0.5).</summary>
    static void WeakFloor(Transform p, string name, float x0, float x1, float top, float minHeight = 3f)
    {
        var b = Rect(p, name, x0, x1, top - 0.5f, top, WeakFloorColor).AddComponent<Breakable>();
        b.breakBy = BreakFlags.Slam;
        b.minSlamHeight = minHeight;
        b.debrisColor = WeakFloorColor;
    }

    /// <summary>허수아비 (feet = 발 높이).</summary>
    static void Dummies(Transform p, float feet, params float[] xs)
    {
        foreach (var x in xs) CreateEnemy(p, new Vector2(x, feet + 0.8f));
    }

    static EnemyAttacker Melee(Transform p, float x, float feet)
    {
        var a = CreateEnemy(p, new Vector2(x, feet + 0.8f)).AddComponent<EnemyAttacker>();
        a.kind = EnemyAttacker.Kind.Melee;
        return a;
    }

    static EnemyAttacker Ranged(Transform p, float x, float feet, float range = 14f)
    {
        var a = CreateEnemy(p, new Vector2(x, feet + 0.8f)).AddComponent<EnemyAttacker>();
        a.kind = EnemyAttacker.Kind.Ranged;
        a.range = range;
        a.verticalRange = 4f;
        a.telegraphTime = 0.7f;
        a.cooldown = 2.2f;
        return a;
    }

    static readonly Vector2 EliteSize = new(0.75f, 1.45f);   // 엘리트: 주인공 어깨 높이
    static readonly Vector2 GruntSize = new(0.65f, 1.0f);    // 잡몹: 주인공 골반 높이

    /// <summary>디버프를 거는 원거리 엘리트.</summary>
    static void Caster(Transform p, string name, float x, float feet, DebuffDef def, Color c)
    {
        var go = CreateEnemy(p, new Vector2(x, feet + EliteSize.y * 0.5f), EliteSize, Color.Lerp(EnemyColor, c, 0.6f), name);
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

    static void Thief(Transform p, float x, float feet, FieldData data)
    {
        var go = CreateEnemy(p, new Vector2(x, feet + EliteSize.y * 0.5f), EliteSize, new Color(0.85f, 0.7f, 0.25f), "Thief");
        go.GetComponent<EnemyHealth>().maxHp = 4;
        var a = go.AddComponent<EnemyAttacker>();
        a.kind = EnemyAttacker.Kind.Melee;
        a.range = 1.4f;
        a.meleeReach = 1.8f;
        a.telegraphTime = 0.45f;
        a.cooldown = 1.2f;
        a.payload = data.loot;
        go.AddComponent<EnemyThief>().smokeDef = data.blind;
    }

    /// <summary>잡몹: 골반 높이, 도끼 한 방, 가까이 오면 달려들어 내려친다.</summary>
    static GameObject Grunt(Transform p, float x, float feet, bool respawns, float detectRange = 30f)
    {
        var go = CreateEnemy(p, new Vector2(x, feet + GruntSize.y * 0.5f), GruntSize, new Color(0.8f, 0.42f, 0.3f), "Grunt");
        var h = go.GetComponent<EnemyHealth>();
        h.maxHp = 1;
        h.respawns = respawns;
        var atk = go.AddComponent<EnemyAttacker>();
        atk.kind = EnemyAttacker.Kind.Melee;
        atk.range = 1.3f;
        atk.meleeReach = 1.6f;
        atk.telegraphTime = 0.5f;
        atk.cooldown = 1.6f;
        go.AddComponent<EnemyChaser>().detectRange = detectRange;
        return go;
    }

    static void Hint(List<FieldGuide.Section> s, float x0, float x1, string title, string hint) =>
        s.Add(new FieldGuide.Section { fromX = x0, toX = x1, title = title, hint = hint });

    static void Checkpoints(Transform p, params Vector2[] feet)
    {
        foreach (var f in feet) Checkpoint(p, f);
    }

    class FieldData
    {
        public ShackleDef shackle;
        public BindDef bind;
        public WeightDef weight;
        public BountyDef bounty;
        public BlindDef blind;
        public LootDef loot;
    }

    static FieldData LoadData()
    {
        var d = new FieldData
        {
            shackle = EnsureDebuff<ShackleDef>("Shackle", x => { x.displayName = "족쇄"; x.part = BodyPart.Feet; x.restrictsMovement = true; x.maxStacks = 3; }),
            bind = EnsureDebuff<BindDef>("Bind", x => { x.displayName = "무장 봉쇄"; x.part = BodyPart.Torso; }),
            weight = EnsureDebuff<WeightDef>("Weight", x => { x.displayName = "중압"; x.part = BodyPart.Back; x.restrictsMovement = true; }),
            bounty = EnsureDebuff<BountyDef>("Bounty", x => { x.displayName = "현상금 표식"; x.part = BodyPart.Head; }),
            blind = EnsureDebuff<BlindDef>("Blind", x => { x.displayName = "실명"; x.part = BodyPart.Sight; }),
            loot = EnsureDebuff<LootDef>("Loot", x => { x.displayName = "약탈"; x.part = BodyPart.Gear; x.maxStacks = 2; }),
        };
        d.bounty.gruntPrefab = EnsureGruntPrefab();
        EditorUtility.SetDirty(d.bounty);
        AssetDatabase.SaveAssets();
        return d;
    }

    // ───────────────────────── 1번: 이동과 평타, 슈퍼 점프와 내려찍기 (x 100~141) ─────────────────────────
    static void BuildField1(Transform fields, Transform[] spawns, List<FieldGuide.Section> s)
    {
        var f = new GameObject("Field1 (이동, 평타, 슈퍼 점프, 내려찍기)").transform;
        f.SetParent(fields);
        Wall(f, "F1_Wall_Left", 99f, 100f, -6f, 9f);
        Ground(f, "F1_Ground", 100f, 118f, 0f);
        Dummies(f, 0f, 107f, 108.6f);                                // 평타 콤보
        Rect(f, "F1_HighBlock", 118f, 122f, -4f, 3.5f, WallColor);   // 높이 3.5: 슈퍼 점프로 오른다 (아래는 방의 왼쪽 벽)
        WeakFloor(f, "F1_WeakFloor (Slam 3+)", 122f, 126f, 0f);      // 단 위(3.5)에서 떨어지며 내려찍어야 부서진다
        Ground(f, "F1_RoomCeiling", 126f, 136f, 0f, 0.5f);
        Wall(f, "F1_Blocker", 136f, 137f, -0.5f, 9f);                // 천장 위로 건너뛰지 못하게
        Ground(f, "F1_RoomFloor", 122f, 140f, -4f);
        Dummies(f, -4f, 129f, 131f);                                 // 내려찍기 충격파
        Wall(f, "F1_Wall_Right", 140f, 141f, -6f, 9f);
        Checkpoints(f, new Vector2(103f, 0f), new Vector2(116f, 0f), new Vector2(128f, -4f));
        spawns[1] = Spawn(fields, "Spawn_1", new Vector2(103f, 0f));

        Hint(s, 100f, 114f, "1-1 이동과 평타", "A/D 이동, Space 점프. 좌클릭으로 허수아비에게 3타 콤보 (공격은 마우스 방향).");
        Hint(s, 114f, 141f, "1-2 슈퍼 점프와 내려찍기", "단 앞에 서서 Space를 길게 눌렀다 떼면 높이 뛴다. 가득 모으면 최고점에서 잠깐 떠 있다 (지금 S로 내려찍으면 최대). 단 위에서 약한 바닥으로 떨어지며 내려찍어 부순다 (3칸 이상). 착지 충격파는 주변 적을 띄운다.");
    }

    // ───────────────────────── 2번: 관성 돌진 (x 200~251) ─────────────────────────
    static void BuildField2(Transform fields, Transform[] spawns, List<FieldGuide.Section> s)
    {
        var f = new GameObject("Field2 (관성 돌진)").transform;
        f.SetParent(fields);
        Wall(f, "F2_Wall_Left", 199f, 200f, -6f, 9f);
        Ground(f, "F2_Ground", 200f, 250f, 0f);
        Dummies(f, 0f, 210f, 213f, 216f);                    // 휘말려 밀다가 날리기
        Barricade(f, "F2_Barricade", 224f, 0f, 3f);          // 가벽째 부수고 나가기
        Dummies(f, 0f, 233.2f, 234.8f, 236.4f);              // 낮은 벽 앞: 압사
        Wall(f, "F2_LowWall", 238f, 240f, 0f, 2.2f);         // 높이 2.2: 박힌 채로 꼭대기를 잡고 오른다
        Wall(f, "F2_Wall_Right", 250f, 251f, -6f, 9f);
        Checkpoints(f, new Vector2(203f, 0f), new Vector2(220f, 0f), new Vector2(226f, 0f));
        spawns[2] = Spawn(fields, "Spawn_2", new Vector2(203f, 0f));

        Hint(s, 200f, 220f, "2-1 휘말려 날리기", "Shift+이동으로 가속하면 앞의 적이 휘말려 몸 앞에서 밀린다 (2명부터 가속이 조금 느려진다). 중간에 손을 떼면 30도로 날아간다.");
        Hint(s, 220f, 228f, "2-2 가벽", "부서지는 벽은 속도와 상관없이 부순다. 부수는 순간 60%로 느려지고, 계속 누르면 다시 가속, 떼면 관성으로 미끄러진다.");
        Hint(s, 228f, 251f, "2-3 압사와 벽 박힘", "낮은 벽 앞의 적을 관성 돌진으로 몰아 한꺼번에 압사. 빠르게 부딪히면 몸이 벽에 박힌다. 벽 꼭대기가 손에 닿으면 벽 쪽 방향키 / W / Space로 올라가고, 반대 방향이면 빠져나온다.");
    }

    // ───────────────────────── 3번: 도끼 기본 (x 300~351) ─────────────────────────
    static void BuildField3(Transform fields, Transform[] spawns, List<FieldGuide.Section> s)
    {
        var f = new GameObject("Field3 (도끼 기본)").transform;
        f.SetParent(fields);
        Wall(f, "F3_Wall_Left", 299f, 300f, -6f, 9f);
        Ground(f, "F3_Ground", 300f, 318f, 0f);
        Ground(f, "F3_Shelf", 308f, 312f, 3f, 0.5f);         // 평타가 닿지 않는 선반: 도끼를 던져 맞힌다
        Dummies(f, 3f, 310f);
        // 구덩이 x 318~326
        Rect(f, "F3_Cliff", 326f, 350f, -10f, 1.8f, GroundColor);   // 절벽 옆면에 도끼를 박고 E
        Dummies(f, 1.8f, 333f, 334.6f, 336.2f);
        Barricade(f, "F3_Barricade", 339f, 1.8f, 3f);              // 도끼를 박고 Q: 적과 함께 압사
        Wall(f, "F3_Wall_Right", 350f, 351f, -10f, 9f);
        Checkpoints(f, new Vector2(303f, 0f), new Vector2(317f, 0f), new Vector2(328f, 1.8f));
        spawns[3] = Spawn(fields, "Spawn_3", new Vector2(303f, 0f));

        Hint(s, 300f, 316f, "3-1 던지기와 조종", "Ctrl을 누르면 조준, Ctrl+좌클릭을 누르고 있으면 도끼가 날아가고 떼면 돌아온다 (돌아올 때도 적을 친다). 날아가는 동안 마우스로 궤도를 꺾어 선반 위의 적을 맞혀라.");
        Hint(s, 316f, 328f, "3-2 E 도끼 발판", "구덩이 건너편 절벽 옆면에 도끼를 던져 박고 E: 튕겨 올라 도끼 발판 위에 선다. 점프로 절벽 위로.");
        Hint(s, 328f, 351f, "3-3 Q 도끼 돌진", "가벽에 도끼를 박고 Q: 앞의 적을 모아 가벽과 함께 압사하고, 가벽을 부수며 밀려 나간다. 부서지지 않는 벽이면 몸이 박힌다.");
    }

    // ───────────────────────── 4번: 도끼 고급 (x 400~441) ─────────────────────────
    static void BuildField4(Transform fields, Transform[] spawns, List<FieldGuide.Section> s)
    {
        var f = new GameObject("Field4 (도끼 고급)").transform;
        f.SetParent(fields);
        Wall(f, "F4_Wall_Left", 399f, 400f, -6f, 12f);
        Ground(f, "F4_Ground", 400f, 440f, 0f);
        Wall(f, "F4_TallWall", 410f, 411f, 0f, 5f);           // 높이 5: 슈퍼 점프로 못 넘는다
        Rect(f, "F4_Upper", 422f, 430f, 4f, 5f, GroundColor); // 2층 (바닥에서 5)
        Wall(f, "F4_Upper_Wall", 430f, 431f, 5f, 9.5f);
        Dummies(f, 5f, 426f);
        Wall(f, "F4_Wall_Right", 440f, 441f, -6f, 12f);
        Checkpoints(f, new Vector2(403f, 0f), new Vector2(414f, 0f));
        spawns[4] = Spawn(fields, "Spawn_4", new Vector2(403f, 0f));

        Hint(s, 400f, 416f, "4-1 관절 사슬과 가장자리 잡기", "높은 벽(슈퍼 점프로 못 넘음) 너머로 도끼를 넘겨 뒷면에 박으면 모서리에 관절이 생긴다 (관절마다 사거리 +4). Q로 관절까지 날아가 가장자리를 잡고 올라간다.");
        Hint(s, 416f, 441f, "4-2 2층", "2층 옆으로 도끼를 올렸다 꺾어 2층 적을 맞히거나, 2층 벽에 박고 Q로 가장자리를 잡는다. 2층 아래에서 던지면 아래 모서리부터 감긴다 (가장자리를 못 잡는 관절은 그 자리에서 떨어진다).");
    }

    // ───────────────────────── 5번: 방패와 적 (x 500~581) ─────────────────────────
    static void BuildField5(Transform fields, Transform[] spawns, List<FieldGuide.Section> s)
    {
        var f = new GameObject("Field5 (방패와 적)").transform;
        f.SetParent(fields);
        Wall(f, "F5_Wall_Left", 499f, 500f, -6f, 9f);
        Ground(f, "F5_Ground", 500f, 580f, 0f);
        Wall(f, "F5_Wall_Right", 580f, 581f, -6f, 9f);
        var enemies = new GameObject("F5_Enemies").transform;
        enemies.SetParent(f);
        Ranged(enemies, 501f, 0f);                          // 시작 지점 뒤: 등 방패가 막는다
        Melee(enemies, 511f, 0f);
        Melee(enemies, 513f, 0f);
        Ranged(enemies, 527f, 0f);                          // 앞 멀리: 투사체 반사
        for (int i = 0; i < 5; i++) Grunt(enemies, 545f + i * 1.5f, 0f, true, 10f); // 잡몹 무리
        spawns[5] = Spawn(fields, "Spawn_5", new Vector2(507f, 0f));

        Hint(s, 500f, 518f, "5-1 방패", "R로 방패를 손에 든다 (전환 중 무방비). 우클릭을 누르는 순간 패링, 누르고 있으면 가드. 근접 적이 노랗게 달아오를 때 패링하면 충격파로 스턴 + 다음 평타가 패링 베기. 방패를 등에 메면 뒤에서 오는 투사체를 막는다.");
        Hint(s, 518f, 538f, "5-2 투사체 반사", "원거리 적의 투사체를 패링하면 쏜 적에게 되돌아간다. 가드하면 사라진다.");
        Hint(s, 538f, 581f, "5-3 잡몹 무리", "골반 높이의 잡몹은 도끼 한 방. 가까이 가면 달려든다. 관성 돌진이나 평타로 쓸어버려라.");
    }

    // ───────────────────────── 6번: 디버프 (x 600~671) ─────────────────────────
    /// <summary>디버프를 거는 엘리트(사거리 7)와 약탈 도둑. 오른쪽 끝(x 650)은 넘을 수 없는 높은 벽: 도둑의 막다른 길.</summary>
    static void BuildField6(Transform fields, Transform[] spawns, List<FieldGuide.Section> s, FieldData d)
    {
        var f = new GameObject("Field6 (디버프)").transform;
        f.SetParent(fields);
        Wall(f, "F6_Wall_Left", 599f, 600f, -6f, 9f);
        Ground(f, "F6_Ground", 600f, 650f, 0f);
        Wall(f, "F6_DeadEndWall", 650f, 651f, 0f, 3.5f);    // 높이 3.5: 도둑은 못 넘는다 (주인공은 슈퍼 점프로)
        Ground(f, "F6_Ground_Beyond", 651f, 670f, 0f);
        Wall(f, "F6_Wall_Right", 670f, 671f, -6f, 9f);
        var enemies = new GameObject("F6_Enemies").transform;
        enemies.SetParent(f);
        Caster(enemies, "Caster_Shackle", 609f, 0f, d.shackle, new Color(0.9f, 0.2f, 0.25f));
        Caster(enemies, "Caster_Bind", 615f, 0f, d.bind, new Color(0.7f, 0.35f, 1f));
        Caster(enemies, "Caster_Weight", 621f, 0f, d.weight, new Color(0.55f, 0.5f, 0.45f));
        Caster(enemies, "Caster_Bounty", 627f, 0f, d.bounty, new Color(0.95f, 0.4f, 0.1f));
        Caster(enemies, "Caster_Smoke", 633f, 0f, d.blind, new Color(0.25f, 0.25f, 0.28f));
        Thief(enemies, 642f, 0f, d);
        spawns[6] = Spawn(fields, "Spawn_6", new Vector2(603f, 0f));

        Hint(s, 600f, 612f, "6-1 족쇄 (붉은 구체)", "맞으면 발목과 땅이 사슬로 이어진다. 멀어질수록 느려지다 더 못 간다. 뒤돌아 사슬을 도끼로 베거나 던져 끊어라.");
        Hint(s, 612f, 618f, "6-2 무장 봉쇄 (보랏빛)", "몸이 묶여 공격, 던지기, 도끼 기술, 방패 전환을 못 한다. 좌클릭 연타로 몸부림쳐 끊어라 (누를 때마다 주변을 밀쳐 낸다).");
        Hint(s, 618f, 624f, "6-3 중압 (잿빛)", "등의 돌판 때문에 점프가 낮고 슈퍼 점프와 관성 돌진을 못 한다. 벽에 도끼를 박고 Q로 들이받아 깨라.");
        Hint(s, 624f, 630f, "6-4 현상금 표식 (주황)", "화면 끝에서 잡몹이 몰려오고 원거리 공격이 빨라진다. 패링 충격파로 표식을 날려라.");
        Hint(s, 630f, 638f, "6-5 실명 (검은 구체)", "몸 주변만 보인다. 높이 뛰어 내려찍으면 연기가 걷힌다. 연막을 던진 적의 등불을 찾아 처치해도 된다.");
        Hint(s, 638f, 671f, "6-6 약탈", "도둑이 도끼나 방패를 훔쳐 달아난다. 막다른 벽까지 몰아 처치하고 보따리를 주워라. 봉인: 전신 결박(족쇄+무장 봉쇄+중압), 이동 제약 3개, 아무 디버프 5개.");
    }

    // ───────────────────────── 7번: 종합 교장 (x 700~901) ─────────────────────────
    /// <summary>
    /// 모든 기술을 한 번씩 쓰며 끝까지 간다:
    /// 관성 돌진 날리기 → Q 가벽째 압사 → E 낭떠러지 → 슈퍼 점프 → 내려찍기로 방 → 방 끝 벽에 압사하고 벽 타고 오르기
    /// → 관절과 가장자리 잡기 → 패링 → 디버프 → 도둑 추격 → 수료.
    /// </summary>
    static void BuildField7(Transform fields, Transform[] spawns, List<FieldGuide.Section> s, FieldData d)
    {
        var f = new GameObject("Field7 (종합 교장)").transform;
        f.SetParent(fields);
        Wall(f, "F7_Wall_Left", 699f, 700f, -6f, 9f);
        Ground(f, "F7_Ground_A", 700f, 748f, 0f);
        Dummies(f, 0f, 712f, 715f, 718f);                     // 1 날리기
        Dummies(f, 0f, 735f, 736.6f, 738.2f);                 // 2 가벽째 압사
        Barricade(f, "F7_Barricade", 741f, 0f, 3f);
        // 3 구덩이 x 748~756
        Rect(f, "F7_Cliff", 756f, 768f, -10f, 1.8f, GroundColor);
        Rect(f, "F7_HighBlock", 762f, 768f, 1.8f, 5.8f, WallColor);   // 4 높이 4: 슈퍼 점프로 오른다
        WeakFloor(f, "F7_WeakFloor (Slam 3+)", 768f, 772f, 1.8f);     // 5 단(5.8)에서 떨어지며 내려찍기
        Ground(f, "F7_RoomCeiling", 772f, 786f, 1.8f, 0.5f);
        Wall(f, "F7_Blocker", 786f, 787f, 1.3f, 10f);
        Ground(f, "F7_RoomFloor", 768f, 792f, -3f);
        Dummies(f, -3f, 776f, 778.5f, 781f);                  // 방 끝 벽에 압사
        Wall(f, "F7_RoomExitWall", 790f, 792f, -3f, -0.8f);   // 높이 2.2: 박힌 채 꼭대기를 잡고 오른다
        Ground(f, "F7_Ground_B", 792f, 900f, -0.8f);
        Wall(f, "F7_TallWall", 800f, 801f, -0.8f, 4.2f);      // 6 높이 5: 관절과 가장자리 잡기
        var enemies = new GameObject("F7_Enemies").transform;
        enemies.SetParent(f);
        Melee(enemies, 810f, -0.8f);                          // 7 패링
        Melee(enemies, 812f, -0.8f);
        Ranged(enemies, 824f, -0.8f, 12f);
        Caster(enemies, "Caster_Shackle", 832f, -0.8f, d.shackle, new Color(0.9f, 0.2f, 0.25f)); // 8 디버프
        Caster(enemies, "Caster_Smoke", 837f, -0.8f, d.blind, new Color(0.25f, 0.25f, 0.28f));
        Thief(enemies, 855f, -0.8f, d);                       // 9 도둑 추격
        Wall(f, "F7_DeadEndWall", 880f, 881f, -0.8f, 2.7f);   // 높이 3.5: 도둑은 못 넘고 주인공은 슈퍼 점프로 넘는다 (얇은 벽이라 여유를 둔다)
        var goal = Part(f, "F7_Goal", new Vector2(890f, 0.7f), new Vector2(0.6f, 3f), new Color(1f, 0.85f, 0.35f), 4);
        goal.gameObject.AddComponent<GoalMarker>().message = "수료";
        Wall(f, "F7_Wall_Right", 900f, 901f, -6f, 9f);
        Checkpoints(f, new Vector2(703f, 0f), new Vector2(731f, 0f), new Vector2(746f, 0f), new Vector2(758f, 1.8f),
            new Vector2(774f, -3f), new Vector2(794f, -0.8f), new Vector2(804f, -0.8f), new Vector2(828f, -0.8f), new Vector2(845f, -0.8f));
        spawns[7] = Spawn(fields, "Spawn_7", new Vector2(703f, 0f));

        Hint(s, 700f, 730f, "7-1/9 관성 돌진으로 날리기", "적을 휘말려 밀다가 손을 떼 날려 보내라.");
        Hint(s, 730f, 746f, "7-2/9 가벽째 압사", "가벽에 도끼를 박고 Q로 돌진해 적을 가벽과 함께 짜부.");
        Hint(s, 746f, 760f, "7-3/9 낭떠러지", "건너편 절벽 옆면에 도끼를 박고 E로 건너라.");
        Hint(s, 760f, 768f, "7-4/9 높은 곳", "슈퍼 점프(서서 Space 길게)로 높은 단 위로.");
        Hint(s, 768f, 793f, "7-5/9 약한 바닥과 방", "단에서 약한 바닥으로 떨어지며 내려찍어 방으로. 방 안의 적을 관성 돌진으로 끝 벽에 압사하고, 벽에 박힌 채 꼭대기를 잡고 올라가라.");
        Hint(s, 793f, 804f, "7-6/9 관절과 가장자리 잡기", "높은 벽 너머로 도끼를 넘겨 박고 Q로 가장자리를 잡아라.");
        Hint(s, 804f, 828f, "7-7/9 패링", "방패를 손에 들고(R) 근접 공격을 패링해 패링 베기로 베어라. 투사체는 반사.");
        Hint(s, 828f, 845f, "7-8/9 디버프", "족쇄는 사슬을 베어 끊고, 실명은 높이 뛰어 내려찍어 걷어 내라.");
        Hint(s, 845f, 901f, "7-9/9 도둑 추격", "장비를 훔친 도둑을 막다른 벽까지 몰아 처치하고 되찾아라. 벽은 슈퍼 점프로 넘는다. 끝의 깃발에 닿으면 수료.");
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
