using UnityEditor;
using UnityEngine;

/// <summary>
/// Assets/Art의 스프라이트로 런타임 에셋을 채운다 (메뉴 Anathema > Art).
/// 그림은 Tools/sprite_pipeline.py가 만든다.
/// </summary>
public static class ArtBuilder
{
    const string HeroDir = "Assets/Art/Hero/";
    const string HeroAsset = "Assets/Resources/HeroSprites.asset";

    /// <summary>자세마다 (그림 이름, 손 위치 초안). HeroPose 순서와 같다.</summary>
    static readonly (string file, Vector2 hand)[] HeroPoses =
    {
        ("idle", new Vector2(0.5f, 0.85f)),
        ("walk1", new Vector2(0.55f, 0.95f)),
        ("walk3", new Vector2(0.55f, 0.95f)),
        ("run1", new Vector2(0.7f, 1.2f)),
        ("jump_crouch", new Vector2(0.5f, 0.94f)),
        ("jump_up", new Vector2(0.4f, 0.9f)),
        ("dive", new Vector2(0.25f, 1.88f)),
        ("land", new Vector2(0.56f, 0.78f)),
        ("attack1", new Vector2(0.84f, 1.41f)),
        ("attack2", new Vector2(0.78f, 1.47f)),
        ("attack3", new Vector2(0.63f, 0.82f)),
        ("charge_hold_alt", new Vector2(0.22f, 2.06f)),
        ("throw", new Vector2(0.94f, 1.59f)),
        ("pull", new Vector2(0.66f, 1.44f)),
        ("ledge", new Vector2(0.5f, 1.9f)),
        ("sealed", new Vector2(0.3f, 0.5f)),
        ("walk2", new Vector2(0.55f, 0.95f)),   // WalkPassA
        ("walk4", new Vector2(0.55f, 0.95f)),   // WalkPassB
        ("run2", new Vector2(0.7f, 1.2f)),      // ChargeB
        ("run3", new Vector2(0.7f, 1.2f)),      // ChargeC
        ("run4", new Vector2(0.7f, 1.2f)),      // ChargeD
    };

    [MenuItem("Anathema/Art/Build Hero Sprites")]
    public static void BuildHero()
    {
        AssetDatabase.ImportAsset("Assets/Art", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        var set = AssetDatabase.LoadAssetAtPath<HeroSprites>(HeroAsset);
        if (!set)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            set = ScriptableObject.CreateInstance<HeroSprites>();
            AssetDatabase.CreateAsset(set, HeroAsset);
        }
        set.poses = new HeroSprites.Pose[HeroPoses.Length];
        for (int i = 0; i < HeroPoses.Length; i++)
            set.poses[i] = new HeroSprites.Pose { sprite = Load(HeroPoses[i].file), hand = HeroPoses[i].hand };
        set.axe = Load("axe");
        set.axeFrost = Load("axe_frost");
        set.shield = Load("shield");
        set.chain = Load("chain");
        // 에셋에 남은 예전 값 대신 지금 초안 값 (코드 기본값만 바꾸면 이미 있는 에셋에 반영되지 않는다)
        set.walkStride = 0.42f;   // 2026-11-30 사용자: 다리가 너무 빠르다
        set.chargeStride = 0.65f;
        set.stepDip = 1f / 32f;
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Art] HeroSprites: {HeroPoses.Length} poses");
    }

    static Sprite Load(string name)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>(HeroDir + name + ".png");
        if (!s) Debug.LogWarning($"[Art] 그림 없음: {HeroDir}{name}.png");
        return s;
    }

    // ───────── 적 ─────────
    const string EnemySetDir = "Assets/Resources/EnemySprites/";
    const string EnemyLibraryAsset = "Assets/Resources/EnemySpriteLibrary.asset";

    /// <summary>(묶음 이름, 그림 폴더, 크기 배율, 데이터 색 섞기, 이 묶음을 쓰는 EnemyData 이름들)</summary>
    static readonly (string set, string folder, float scale, float tint, string[] data)[] EnemySets =
    {
        ("Bandit", "Bandit", 1f, 0f, new[] { "S1_Bandit", "Grunt", "BountyGrunt", "Dummy" }),
        ("Brute", "Bandit", 1.45f, 0f, new[] { "S1_Brute", "Melee" }),
        ("Archer", "Forest/Archer", 1f, 0f, new[] { "S1_Archer", "S1_Archer_Shackle", "Ranged" }),
        ("Thief", "Forest/Thief", 1f, 0f, new[] { "S1_Thief", "Thief" }),
        ("ShieldBearer", "Forest/ShieldBearer", 1f, 0f, new[] { "S1_ShieldBearer", "ShieldBearer" }),
        ("Hunter", "Forest/Hunter", 1f, 0f, new[] { "S1_Caster_Harpoon", "Caster_Harpoon" }),
        ("ForestElite", "ForestElite", 1f, 0.35f, new[] { "S1_Caster_Bind", "S1_Caster_Bounty", "S1_Caster_Shackle", "S1_Caster_Smoke",
                                                          "Caster_Bind", "Caster_Bounty", "Caster_Shackle", "Caster_Smoke" }),
        ("Knight", "Kingdom/Knight", 1f, 0f, new[] { "S3_Knight", "S3_BountyKnight" }),
        ("Crossbow", "Kingdom/Crossbow", 1f, 0f, new[] { "S3_Crossbow" }),
        ("ShieldKnight", "Kingdom/ShieldKnight", 1f, 0f, new[] { "S3_ShieldKnight" }),
        ("Paladin", "Paladin", 1f, 0.35f, new[] { "S3_Paladin_Bind", "S3_Paladin_Bounty", "S3_Paladin_Frost", "S3_Paladin_Weight",
                                                  "S3_Caster_Shackle", "S3_Caster_Smoke", "Caster_Weight", "Caster_Frost", "S4_Channeler" }),
        ("Kairo", "Bosses/Kairo", 1f, 0f, new[] { "Boss_Assassin" }),
        ("Bartel", "Bosses/Bartel", 1f, 0f, new[] { "Boss_Greed" }),
        ("Serun", "Bosses/Serun", 1f, 0f, new[] { "Boss_Alchemist" }),
        ("Aurel", "Aurel", 1f, 0f, new[] { "Boss_GrandMaster", "Boss_GrandMaster_Base" }),
    };

    [MenuItem("Anathema/Art/Build Enemy Sprites")]
    public static void BuildEnemies()
    {
        AssetDatabase.ImportAsset("Assets/Art", ImportAssetOptions.ImportRecursive);
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/EnemySprites")) AssetDatabase.CreateFolder("Assets/Resources", "EnemySprites");
        var lib = AssetDatabase.LoadAssetAtPath<EnemySpriteLibrary>(EnemyLibraryAsset);
        if (!lib)
        {
            lib = ScriptableObject.CreateInstance<EnemySpriteLibrary>();
            AssetDatabase.CreateAsset(lib, EnemyLibraryAsset);
        }
        lib.entries.Clear();
        foreach (var (setName, folder, scale, tint, datas) in EnemySets)
        {
            string path = EnemySetDir + setName + ".asset";
            var set = AssetDatabase.LoadAssetAtPath<EnemySprites>(path);
            if (!set)
            {
                set = ScriptableObject.CreateInstance<EnemySprites>();
                AssetDatabase.CreateAsset(set, path);
            }
            set.poses.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Art/" + folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetDirectoryName(p).Replace(System.IO.Path.DirectorySeparatorChar, '/') != "Assets/Art/" + folder) continue; // 하위 폴더 제외
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(p);
                set.poses.Add(new EnemySprites.Named { name = System.IO.Path.GetFileNameWithoutExtension(p), sprite = sp });
            }
            set.scale = scale;
            set.dataTint = tint;
            EditorUtility.SetDirty(set);
            foreach (var d in datas) lib.entries.Add(new EnemySpriteLibrary.Entry { dataName = d, sprites = set });
            if (set.poses.Count == 0) Debug.LogWarning($"[Art] {setName}: 그림 없음 (Assets/Art/{folder})");
        }
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Art] Enemy sprites: {EnemySets.Length} sets, {lib.entries.Count} data");
    }

    // ───────── 스테이지 그림 ─────────
    const string ThemeDir = "Assets/Resources/StageThemes/";

    static Sprite Art(string path)
    {
        if (path == null) return null;
        // 소품은 실행 중에도 이름으로 불러 쓰므로 Resources/Props에 있다
        string full = (path.StartsWith("Props/") ? "Assets/Resources/" : "Assets/Art/") + path + ".png";
        var s = AssetDatabase.LoadAssetAtPath<Sprite>(full);
        if (!s) Debug.LogWarning($"[Art] 그림 없음: {full}");
        return s;
    }

    static StageTheme.DecorArt Decor(string name, StageTheme.DecorMode mode, string sprite, float height) =>
        new() { name = name, mode = mode, sprite = Art(sprite), height = height };

    static StageTheme.BarricadeArt Door(string contains, string intact, string cracked, float minShow) =>
        new() { nameContains = contains, intact = Art(intact), cracked = Art(cracked), maxCrop = minShow };

    static void Theme(string name, string groundTop, string groundFill, string wallFill, string wallTop,
                      string platform, float platformSlab, string weak, string weakCracked, float weakSlab,
                      string bgFar, string bgMid, Color camColor, params StageTheme.BarricadeArt[] doors)
    {
        string path = ThemeDir + name + ".asset";
        var t = AssetDatabase.LoadAssetAtPath<StageTheme>(path);
        if (!t)
        {
            t = ScriptableObject.CreateInstance<StageTheme>();
            AssetDatabase.CreateAsset(t, path);
        }
        t.groundTop = Art(groundTop);
        t.groundFill = Art(groundFill);
        t.wallFill = Art(wallFill);
        t.wallTop = Art(wallTop);
        t.platform = Art(platform);
        t.platformSlab = platformSlab;
        t.weakFloor = Art(weak);
        t.weakFloorCracked = Art(weakCracked);
        t.weakFloorSlab = weakSlab;
        t.bgFar = Art(bgFar);
        t.bgMid = Art(bgMid);
        t.cameraColor = camColor;
        t.midTint = new Color(0.42f, 0.42f, 0.46f); // 가까운 배경은 눌러서 캐릭터와 땅이 먼저 보이게 (초안)
        t.farTint = new Color(0.8f, 0.8f, 0.85f);
        t.barricades = new System.Collections.Generic.List<StageTheme.BarricadeArt>(doors);
        t.posterCriminal = Art("Props/poster_criminal");
        t.posterHero = Art("Props/poster_hero");
        t.donationBox = Art("Terrain/Forest/donation_box");
        // 도형 소품 (이름별, 초안): 배경이 대신하는 것은 숨기고, 그림이 있는 것은 입힌다
        t.decor = new System.Collections.Generic.List<StageTheme.DecorArt>
        {
            Decor("House", StageTheme.DecorMode.Hide, null, 0f),
            Decor("HallBack", StageTheme.DecorMode.Hide, null, 0f),   // 전당 배경 그림이 대신한다
            Decor("Pillar", StageTheme.DecorMode.Hide, null, 0f),
            Decor("Banner", StageTheme.DecorMode.Hide, null, 0f),
            Decor("Throne", StageTheme.DecorMode.Stand, "Terrain/Hall/lectern", 1.6f),
            Decor("Tree", StageTheme.DecorMode.Hide, null, 0f),
            Decor("Tent", StageTheme.DecorMode.Hide, null, 0f),
            Decor("Keep", StageTheme.DecorMode.Tile, "Terrain/Kingdom/castle_wall", 0f),
            Decor("CastleGate", StageTheme.DecorMode.Stand, "Terrain/Kingdom/castle_gate", 4.2f),
            Decor("MoatWater", StageTheme.DecorMode.Tile, "Terrain/Kingdom/moat", 0f),
            Decor("StallRoof", StageTheme.DecorMode.Stand, "Terrain/Kingdom/stall", 2.2f),
            Decor("Candle", StageTheme.DecorMode.Stand, "Props/candle_stand", 1.5f),
            Decor("SealChains", StageTheme.DecorMode.Stand, "Terrain/Hall/chains", 1.5f),
            Decor("Torch", StageTheme.DecorMode.Stand, "Terrain/Cave/torch", 1.4f),
            Decor("Loot", StageTheme.DecorMode.Stand, "Terrain/Cave/loot", 1.2f),
        };
        // 숲 나무줄기는 위가 잘린 그림이라 화면보다 크게, 왕국 집들은 지붕까지 보이게 (초안)
        t.midHeight = name == "Forest" ? 2.4f : 1.05f;
        t.midBottom = name == "Forest" ? 1.3f : 1.05f;
        EditorUtility.SetDirty(t);
    }

    /// <summary>스테이지별 그림 묶음 (모두 초안). 가벽은 이름으로 고른다: 동굴 입구는 동굴 문, 앞마당은 오두막 문 등.</summary>
    [MenuItem("Anathema/Art/Build Stage Themes")]
    public static void BuildThemes()
    {
        AssetDatabase.ImportAsset("Assets/Art", ImportAssetOptions.ImportRecursive);
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/StageThemes")) AssetDatabase.CreateFolder("Assets/Resources", "StageThemes");
        const string F = "Terrain/Forest/", C = "Terrain/Cave/", K = "Terrain/Kingdom/", H = "Terrain/Hall/";
        Theme("Forest", F + "ground_top", F + "earth", F + "rock", F + "rock_top",
              F + "rotten_floor", 0.45f, F + "rotten_floor", F + "rotten_floor_cracked", 0.45f,
              "BG/Forest/far", "BG/Forest/mid", new Color(0.06f, 0.08f, 0.08f),
              Door("", F + "palisade", F + "palisade_cracked", 0f),
              Door("Cave", F + "cave_door", F + "cave_door_cracked", 0.6f),
              Door("Yard", F + "hut_door", F + "hut_door_cracked", 0.55f),
              Door("Shield", F + "hut_door", F + "hut_door_cracked", 0.55f));
        Theme("Cave", C + "floor_top", C + "rock", C + "rock", null,
              C + "scaffold", 0.3f, F + "rotten_floor", F + "rotten_floor_cracked", 0.45f,
              "BG/Cave/far", null, new Color(0.04f, 0.035f, 0.035f),
              Door("", C + "plank_wall", C + "plank_wall_cracked", 0f));
        Theme("Kingdom", K + "street_top", K + "stone", K + "castle_wall", K + "castle_wall_top",
              K + "roof_floor", 0.5f, K + "roof_floor", K + "roof_floor_cracked", 0.5f,
              "BG/Kingdom/far", "BG/Kingdom/mid", new Color(0.5f, 0.53f, 0.58f),
              Door("", K + "outpost_gate", K + "outpost_gate_cracked", 0.55f),
              Door("Cart", K + "cart", K + "cart_cracked", 1f), // 기울어진 수레라 가운데만 자르면 뒤틀려 보인다: 통째로
              Door("CastleGate", K + "castle_gate", K + "castle_gate_cracked", 0.55f));
        Theme("Hall", H + "marble_top", H + "marble", H + "marble", null,
              H + "balcony", 0.35f, K + "roof_floor", K + "roof_floor_cracked", 0.5f,
              "BG/Hall/far", null, new Color(0.07f, 0.07f, 0.1f),
              Door("", "Props/chapel_door", "Props/chapel_door_cracked", 0.55f));
        AssetDatabase.SaveAssets();
        Debug.Log("[Art] Stage themes: Forest, Cave, Kingdom, Hall");
    }
}
