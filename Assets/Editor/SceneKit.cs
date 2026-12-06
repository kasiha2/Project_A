using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 씬 빌더(시험 필드, 스테이지)가 함께 쓰는 도구: 지형 블록, 가벽, 약한 바닥, 적 배치와 수치 에셋, 체크포인트, 주인공과 도끼 만들기.
/// 빌더 파일에서 using static SceneKit; 으로 바로 부른다.
/// </summary>
public static class SceneKit
{
    public const string SpritePath = "Assets/Art/Placeholder/Square.png";
    public const string MaterialPath = "Assets/Settings/NoFriction.physicsMaterial2D";

    public const int GroundLayer = Layers.Ground, PlayerLayer = Layers.Player, EnemyLayer = Layers.Enemy, GruntLayer = Layers.Grunt;

    public static Sprite square;
    public static PhysicsMaterial2D noFriction;

    public static readonly Color GroundColor = new(0.28f, 0.3f, 0.27f);
    public static readonly Color WallColor = new(0.22f, 0.23f, 0.25f);
    public static readonly Color BarricadeColor = new(0.55f, 0.38f, 0.2f);
    public static readonly Color WeakFloorColor = new(0.62f, 0.55f, 0.4f);
    public static readonly Color EnemyColor = new(0.75f, 0.2f, 0.18f);

    // ───────────────────────── Builders ─────────────────────────
    public static GameObject Block(Transform parent, string name, Vector2 center, Vector2 size, Color color)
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
    public static GameObject Solid(Transform p, string name, float x0, float x1, float y0, float y1, Color c) =>
        Block(p, name, new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f), new Vector2(x1 - x0, y1 - y0), c);

    /// <summary>위가 top인 땅 (두께 depth).</summary>
    public static GameObject Ground(Transform p, string name, float x0, float x1, float top, float depth = 2f) =>
        Solid(p, name, x0, x1, top - depth, top, GroundColor);

    public static GameObject Wall(Transform p, string name, float x0, float x1, float y0, float y1) => Solid(p, name, x0, x1, y0, y1, WallColor);

    /// <summary>
    /// 문 모양 가벽(동굴 문, 오두막 문, 전초기지 문, 성문, 예배당 문)의 너비 (2026-12-06 초안).
    /// 정면 그림이라 좁은 판정(0.8칸)에 맞추면 가운데만 잘려 보였다. 통나무 바리케이드·판자벽·수레는 0.8칸 그대로.
    /// </summary>
    public const float DoorWidth = 2.2f;

    /// <summary>관성 돌진(과 도끼 돌진)으로 부서지는 가벽. x는 가운데.</summary>
    public static GameObject Barricade(Transform p, string name, float x, float bottom, float height, float width = 0.8f)
    {
        var go = Solid(p, name, x - width * 0.5f, x + width * 0.5f, bottom, bottom + height, BarricadeColor);
        go.AddComponent<Breakable>().breakBy = BreakFlags.Charge;
        return go;
    }

    /// <summary>minHeight칸 이상에서 내려찍어야 부서지는 약한 바닥 (두께 0.5).</summary>
    public static void WeakFloor(Transform p, string name, float x0, float x1, float top, float minHeight = 3f)
    {
        var b = Solid(p, name, x0, x1, top - 0.5f, top, WeakFloorColor).AddComponent<Breakable>();
        b.breakBy = BreakFlags.Slam;
        b.minSlamHeight = minHeight;
        b.debrisColor = WeakFloorColor;
    }

    // ── 적 배치: 종류별 수치는 EnemyData 에셋(Assets/Settings/Data/Enemies)에 있다 ──

    /// <summary>허수아비 (feet = 발 높이). 공격하지 않는다.</summary>
    public static void Dummies(Transform p, float feet, params float[] xs)
    {
        foreach (var x in xs) PlaceEnemy(p, E.dummy, x, feet);
    }

    /// <summary>근접 베테랑: 다가와 내려친다 (가드, 패링 연습).</summary>
    public static EnemyBrain Melee(Transform p, float x, float feet) => PlaceEnemy(p, E.melee, x, feet).GetComponent<EnemyBrain>();

    /// <summary>원거리 베테랑: 제자리에서 투사체를 쏜다. range ≥ 0이면 이 배치만 사거리를 바꾼다.</summary>
    public static EnemyBrain Ranged(Transform p, float x, float feet, float range = -1f)
    {
        var go = PlaceEnemy(p, E.ranged, x, feet);
        if (range >= 0f) go.GetComponent<EnemyAttacker>().rangeOverride = range;
        return go.GetComponent<EnemyBrain>();
    }

    /// <summary>디버프를 거는 원거리 엘리트 (디버프마다 에셋이 따로 있다).</summary>
    public static EnemyBrain Caster(Transform p, float x, float feet, EnemyData data) => PlaceEnemy(p, data, x, feet).GetComponent<EnemyBrain>();

    /// <summary>약탈 도둑 (엘리트). 움직임은 EnemyThief가 맡는다 (EnemyBrain 없음).</summary>
    public static void Thief(Transform p, float x, float feet, FieldData data)
    {
        var go = PlaceEnemy(p, E.thief, x, feet, brain: false);
        go.AddComponent<EnemyThief>().smokeDef = data.blind;
    }

    /// <summary>
    /// 방패병 (엘리트): 정면 방패(EnemyShield)로 평타와 던진 도끼를 막고, 관성 돌진에 정면에서 버틴다(ChargeBlocker).
    /// 차지 공격이나 Q 도끼 돌진으로 방패를 가른다. 돌진에 버티기는 따로 떼어 다른 엘리트에 붙일 수 있다.
    /// </summary>
    public static EnemyBrain ShieldBearer(Transform p, float x, float feet)
    {
        var go = PlaceEnemy(p, E.shieldBearer, x, feet);
        go.AddComponent<EnemyShield>();
        go.AddComponent<ChargeBlocker>();
        return go.GetComponent<EnemyBrain>();
    }

    /// <summary>잡몹: 골반 높이, 도끼 한 방, 발견하면 달려들어 내려친다. 잡몹끼리는 부딪히지 않는다.</summary>
    public static GameObject Grunt(Transform p, float x, float feet, float detectRange = -1f)
    {
        var go = PlaceEnemy(p, E.grunt, x, feet);
        go.GetComponent<EnemyBrain>().detectRangeOverride = detectRange;
        return go;
    }

    /// <summary>데이터대로 적을 만들어 발 높이 feet에 세운다. 공격하는 적이면 EnemyAttacker, brain이면 EnemyBrain을 붙인다.</summary>
    public static GameObject PlaceEnemy(Transform p, EnemyData data, float x, float feet, bool brain = true)
    {
        var go = CreateEnemy(p, new Vector2(x, feet + data.size.y * 0.5f), data.size, data.color, data.name);
        go.layer = data.Layer;
        go.GetComponent<Enemy>().data = data;
        if (data.attacks) go.AddComponent<EnemyAttacker>();
        if (brain && data.attacks) go.AddComponent<EnemyBrain>();
        if (data.barks) go.AddComponent<EnemyBarks>(); // 대사가 있는 적만
        return go;
    }

    public static void Hint(List<FieldGuide.Section> s, float x0, float x1, string title, string hint) =>
        s.Add(new FieldGuide.Section { fromX = x0, toX = x1, title = title, hint = hint });

    public static void Checkpoints(Transform p, params Vector2[] feet)
    {
        foreach (var f in feet) CheckpointAt(p, f);
    }

    /// <summary>적 종류별 수치 에셋 (LoadData에서 채운다).</summary>
    public class EnemySet
    {
        public EnemyData dummy, melee, ranged, grunt, bountyGrunt, thief, shieldBearer;
        public EnemyData casterShackle, casterBind, casterWeight, casterBounty, casterSmoke, casterHarpoon, casterFrost;
    }

    public static EnemySet E;

    public static readonly Vector2 EliteSize = new(0.75f, 1.45f);   // 엘리트: 주인공 어깨 높이
    public static readonly Vector2 GruntSize = new(0.65f, 1.0f);    // 잡몹: 주인공 골반 높이
    public static readonly Color GruntColor = new(0.8f, 0.42f, 0.3f);

    /// <summary>
    /// 적 수치 에셋. 이미 있으면 그대로 쓴다 (조정한 수치를 덮어쓰지 않는다). 새로 만들 때의 값은 이전 시험 필드의 값과 같다.
    /// </summary>
    public static void LoadEnemies(FieldData d)
    {
        E = new EnemySet
        {
            dummy = EnsureEnemy("Dummy", x => { x.grade = EnemyGrade.Veteran; x.attacks = false; }),
            melee = EnsureEnemy("Melee", x =>
            {
                x.grade = EnemyGrade.Veteran;
                x.kind = EnemyAttacker.Kind.Melee;
                x.detectRange = 8f; x.chaseSpeed = 1.8f; x.stopRange = 1.4f;
            }),
            ranged = EnsureEnemy("Ranged", x =>
            {
                x.grade = EnemyGrade.Veteran;
                x.kind = EnemyAttacker.Kind.Ranged;
                x.range = 14f; x.verticalRange = 4f; x.telegraphTime = 0.7f; x.cooldown = 2.2f;
                x.detectRange = 14f;
            }),
            grunt = EnsureEnemy("Grunt", x => ConfigureGrunt(x, true)),
            bountyGrunt = EnsureEnemy("BountyGrunt", x => ConfigureGrunt(x, false)),
            thief = EnsureEnemy("Thief", x =>
            {
                x.grade = EnemyGrade.Elite;
                x.size = EliteSize; x.color = new Color(0.85f, 0.7f, 0.25f);
                x.maxHp = 4;
                x.kind = EnemyAttacker.Kind.Melee;
                x.range = 1.4f; x.meleeReach = 1.8f; x.telegraphTime = 0.45f; x.cooldown = 1.2f;
                x.payload = d.loot;
            }),
            shieldBearer = EnsureEnemy("ShieldBearer", x =>
            {
                // 디버프 엘리트와 같은 등급(크기, 충돌), 공격은 잡몹과 같은 평타. 방패는 EnemyShield, 돌진에 버티기는 ChargeBlocker
                x.grade = EnemyGrade.Elite;
                x.size = EliteSize; x.color = new Color(0.55f, 0.5f, 0.46f);
                x.kind = EnemyAttacker.Kind.Melee;
                x.range = 1.3f; x.meleeReach = 1.6f; x.telegraphTime = 0.5f; x.cooldown = 1.6f;
                x.detectRange = 8f; x.chaseSpeed = 1.6f; x.stopRange = 1.2f;
            }),
            casterShackle = CasterData("Caster_Shackle", d.shackle, new Color(0.9f, 0.2f, 0.25f)),
            casterBind = CasterData("Caster_Bind", d.bind, new Color(0.7f, 0.35f, 1f)),
            casterWeight = CasterData("Caster_Weight", d.weight, new Color(0.55f, 0.5f, 0.45f)),
            casterBounty = CasterData("Caster_Bounty", d.bounty, new Color(0.95f, 0.4f, 0.1f)),
            casterSmoke = CasterData("Caster_Smoke", d.blind, new Color(0.25f, 0.25f, 0.28f)),
            casterHarpoon = CasterData("Caster_Harpoon", d.harpoon, new Color(0.55f, 0.4f, 0.25f)),
            casterFrost = CasterData("Caster_Frost", d.frost, new Color(0.7f, 0.88f, 1f)),
        };

        static void ConfigureGrunt(EnemyData x, bool respawns)
        {
            x.grade = EnemyGrade.Grunt;
            x.size = GruntSize; x.color = GruntColor;
            x.maxHp = 1; x.respawns = respawns;
            x.kind = EnemyAttacker.Kind.Melee;
            x.range = 1.3f; x.meleeReach = 1.6f; x.telegraphTime = 0.5f; x.cooldown = 1.6f;
            x.detectRange = 30f; x.loseRange = 40f; x.noticeTime = 0.2f;
            x.chaseSpeed = 3.4f; x.stopRange = 1.2f;
        }

        // 디버프를 거는 원거리 엘리트 (사거리 7)
        static EnemyData CasterData(string name, DebuffDef payload, Color c) => EnsureEnemy(name, x =>
        {
            x.grade = EnemyGrade.Elite;
            x.size = EliteSize; x.color = Color.Lerp(EnemyColor, c, 0.6f);
            x.kind = EnemyAttacker.Kind.Ranged;
            x.range = 7f; x.verticalRange = 4f; x.telegraphTime = 0.8f; x.cooldown = 3.5f;
            x.projectileSpeed = 8f; x.projectileColor = c;
            x.projectileArt = name.Contains("Smoke") ? "smoke_bomb" : name.Contains("Harpoon") ? "harpoon" : ""; // 연막탄, 작살 그림 (나머지는 마법 구체)
            x.payload = payload;
            x.detectRange = 7f;
        });
    }

    public const string EnemyDataDir = "Assets/Settings/Data/Enemies";

    public static EnemyData EnsureEnemy(string name, System.Action<EnemyData> configure)
    {
        string path = $"{EnemyDataDir}/{name}.asset";
        var data = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        if (data) return data;
        Directory.CreateDirectory(EnemyDataDir);
        data = ScriptableObject.CreateInstance<EnemyData>();
        data.color = EnemyColor;
        configure(data);
        AssetDatabase.CreateAsset(data, path);
        AssetDatabase.SaveAssets();
        return data;
    }

    public class FieldData
    {
        public ShackleDef shackle;
        public BindDef bind;
        public WeightDef weight;
        public BountyDef bounty;
        public BlindDef blind;
        public LootDef loot;
        public HarpoonDef harpoon;
        public FrostDef frost;
    }

    public static FieldData LoadData()
    {
        var d = new FieldData
        {
            shackle = EnsureDebuff<ShackleDef>("Shackle", x => { x.displayName = "족쇄"; x.part = BodyPart.Feet; x.restrictsMovement = true; x.maxStacks = 5; }), // 족쇄만으로는 5개에서 봉인
            bind = EnsureDebuff<BindDef>("Bind", x => { x.displayName = "무장 봉쇄"; x.part = BodyPart.Torso; }),
            weight = EnsureDebuff<WeightDef>("Weight", x => { x.displayName = "중압"; x.part = BodyPart.Back; x.restrictsMovement = true; }),
            bounty = EnsureDebuff<BountyDef>("Bounty", x => { x.displayName = "현상금 표식"; x.part = BodyPart.Head; }),
            blind = EnsureDebuff<BlindDef>("Blind", x => { x.displayName = "실명"; x.part = BodyPart.Sight; }),
            loot = EnsureDebuff<LootDef>("Loot", x => { x.displayName = "약탈"; x.part = BodyPart.Gear; x.maxStacks = 2; }),
            harpoon = EnsureDebuff<HarpoonDef>("Harpoon", x => { x.displayName = "작살"; x.part = BodyPart.Waist; x.restrictsMovement = true; }),
            frost = EnsureDebuff<FrostDef>("Frost", x => { x.displayName = "서리"; x.part = BodyPart.Weapon; }),
        };
        LoadEnemies(d);
        d.bounty.gruntPrefab = EnsureGruntPrefab();
        EditorUtility.SetDirty(d.bounty);
        AssetDatabase.SaveAssets();
        return d;
    }

    public static Transform Spawn(Transform parent, string name, Vector2 feet)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent);
        t.position = feet;
        return t;
    }

    public static void CheckpointAt(Transform parent, Vector2 feet)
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

    public static SpriteRenderer Part(Transform parent, string name, Vector2 localPos, Vector2 size, Color color, int order)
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

    public static PlayerController CreatePlayer(Vector2 feet)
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
        pc.hittableMask = (1 << GroundLayer) | Layers.EnemyMask;
        // 기능 컴포넌트(PlayerInput, PlayerMotor 등)는 PlayerController의 RequireComponent로 함께 붙는다
        pc.GetComponent<PlayerMelee>().attacks = EnsureAttackSet();
        return pc;
    }

    public static Axe CreateAxe(PlayerController owner)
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
        axe.hittableMask = (1 << GroundLayer) | Layers.EnemyMask;
        return axe;
    }


    public static GameObject CreateEnemy(Transform parent, Vector2 center, Vector2 size, Color color, string name)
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
    public const string DebuffDir = "Assets/Settings/Data/Debuffs";
    public const string GruntPrefabPath = "Assets/Prefabs/Grunt.prefab";

    /// <summary>디버프 정의 에셋. 이미 있으면 그대로 쓴다 (조정한 수치를 덮어쓰지 않는다). 새로 만들 때만 configure.</summary>
    public static T EnsureDebuff<T>(string name, System.Action<T> configure) where T : DebuffDef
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
    public static GameObject EnsureGruntPrefab()
    {
        var go = PlaceEnemy(null, E.bountyGrunt, 0f, 0f);
        go.transform.position = Vector3.zero;
        go.GetComponent<EnemyBrain>().startAlerted = true; // 화면 끝에서 스폰되자마자 달려든다
        Directory.CreateDirectory(Path.GetDirectoryName(GruntPrefabPath));
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, GruntPrefabPath);
        Object.DestroyImmediate(go);
        return prefab;
    }

    // ───────────────────────── Assets / Settings ─────────────────────────
    public static void EnsureLayer(int index, string name)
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

    public static Sprite EnsureSquareSprite()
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

    public const string AttackSetPath = "Assets/Settings/Data/PlayerAttacks.asset";

    /// <summary>주인공 공격 수치 에셋. 이미 있으면 그대로 쓴다 (밸런스 조정한 값을 덮어쓰지 않는다).</summary>
    public static AttackSet EnsureAttackSet()
    {
        var set = AssetDatabase.LoadAssetAtPath<AttackSet>(AttackSetPath);
        if (set) return set;
        Directory.CreateDirectory(Path.GetDirectoryName(AttackSetPath));
        set = ScriptableObject.CreateInstance<AttackSet>();
        AssetDatabase.CreateAsset(set, AttackSetPath);
        AssetDatabase.SaveAssets();
        return set;
    }

    public static PhysicsMaterial2D EnsureNoFriction()
    {
        var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(MaterialPath);
        if (mat) return mat;
        mat = new PhysicsMaterial2D("NoFriction") { friction = 0f, bounciness = 0f };
        AssetDatabase.CreateAsset(mat, MaterialPath);
        AssetDatabase.SaveAssets();
        return mat;
    }

    // ───────────────────────── 스테이지 빌더용 ─────────────────────────

    /// <summary>레이어, 충돌 규칙, 기본 스프라이트와 재질을 준비한다 (씬 빌더가 처음에 부른다).</summary>
    public static void PrepareCommon()
    {
        EnsureLayer(GroundLayer, "Ground");
        EnsureLayer(PlayerLayer, "Player");
        EnsureLayer(EnemyLayer, "Enemy");
        EnsureLayer(GruntLayer, "Grunt");
        Physics2D.IgnoreLayerCollision(EnemyLayer, EnemyLayer, false);
        Physics2D.IgnoreLayerCollision(GruntLayer, GruntLayer, true);
        Physics2D.IgnoreLayerCollision(GruntLayer, EnemyLayer, false);
        square = EnsureSquareSprite();
        noFriction = EnsureNoFriction();
    }

    /// <summary>
    /// 스테이지 카메라 세로 칸 수의 절반 (2026-12-06 초안): 1칸 32px, 960×540 기준이면 세로 약 17칸.
    /// 시험 필드(Prototype)는 예전 14칸(7) 그대로.
    /// </summary>
    public const float StageOrthoSize = 8.5f;

    /// <summary>전역 2D 조명과 직교 카메라(CameraRig).</summary>
    public static CameraRig CreateCameraAndLight(Color background, float orthoSize = StageOrthoSize)
    {
        var lightGo = new GameObject("Global Light 2D");
        var light = lightGo.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
        light.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Global;
        light.intensity = 1f;
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.position = new Vector3(0f, 2f, -10f);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = orthoSize;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = background;
        return camGo.AddComponent<CameraRig>();
    }

    /// <summary>
    /// 이미 있는 적 수치 에셋을 바탕으로 한 변형 (스테이지용: 다시 나타나지 않는 등). 이미 있으면 그대로 쓴다.
    /// </summary>
    public static EnemyData EnsureVariant(string name, EnemyData baseData, System.Action<EnemyData> configure)
    {
        string path = $"{EnemyDataDir}/{name}.asset";
        var data = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        if (data) return data;
        Directory.CreateDirectory(EnemyDataDir);
        data = Object.Instantiate(baseData);
        configure(data);
        AssetDatabase.CreateAsset(data, path);
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<EnemyData>(path); // 저장한 에셋을 다시 읽는다 (만든 사본은 가져오기 중에 바뀔 수 있다)
    }

    public const string BarkDir = "Assets/Settings/Data/Barks";

    /// <summary>대사 목록 에셋. 이미 있으면 그대로 쓴다 (고친 대사를 덮어쓰지 않는다).</summary>
    public static BarkSet EnsureBarks(string name, System.Action<BarkSet> configure)
    {
        string path = $"{BarkDir}/{name}.asset";
        var set = AssetDatabase.LoadAssetAtPath<BarkSet>(path);
        if (set) return set;
        Directory.CreateDirectory(BarkDir);
        set = ScriptableObject.CreateInstance<BarkSet>();
        configure(set);
        AssetDatabase.CreateAsset(set, path);
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<BarkSet>(path);
    }

    /// <summary>적 프리팹 (화면 밖에서 몰려오는 적, 수장이 부르는 부하). 처음부터 교전 상태로 달려든다. 빌드할 때마다 다시 만든다.</summary>
    public static GameObject SaveAlertedEnemyPrefab(EnemyData data, string path)
    {
        var go = PlaceEnemy(null, data, 0f, 0f);
        go.transform.position = Vector3.zero;
        if (go.TryGetComponent(out EnemyBrain brain)) brain.startAlerted = true;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    /// <summary>배경 장식 (충돌 없음, 캐릭터 뒤에 그린다).</summary>
    public static SpriteRenderer Decor(Transform parent, string name, Vector2 center, Vector2 size, Color color, int order = -10)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = center;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }
}
