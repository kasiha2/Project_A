using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static SceneKit;
using static Stage1Builder;
using static Stage3Builder;

/// <summary>
/// 메뉴 Anathema > Build Stage 4 Scene : 스테이지 4 "성좌의 전당" (성 내부, 마지막 수장 기사단장).
/// 짧은 회랑(기사 셋 + 가벽, 방패 기사가 섞인 셋 + 낮은 벽, 발판 위의 중압 성기사) → 전당(x 41~73).
/// 단장은 한 명, 체력 절반에서 봉인 의식(2페이즈): 양쪽 발판에 성기사 둘이 나타나 바닥의 봉인진을 유지한다.
/// 쓰러지면 처형인의 대검을 떨어뜨린다. 이름·배치·패턴·수치 모두 초안.
/// </summary>
public static class Stage4Builder
{
    static readonly Color HallColor = new(0.14f, 0.12f, 0.15f);

    [MenuItem("Anathema/Build Stage 4 Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        PrepareCommon();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var d = LoadStageData();
        var k = LoadKingdomData();
        var rig = CreateCameraAndLight(new Color(0.07f, 0.06f, 0.08f));
        var root = new GameObject("Stage4").transform;
        var sections = new List<FieldGuide.Section>();

        BuildCorridor(root, k, sections);
        var arena = BuildHall(root, d, k, sections);

        var player = CreatePlayer(new Vector2(3f, 0f));
        var axe = CreateAxe(player);
        player.axe = axe;
        rig.target = player;

        var guide = new GameObject("FieldGuide").AddComponent<FieldGuide>();
        guide.sections = sections.ToArray();
        var flow = new GameObject("StageFlow").AddComponent<StageFlow>();
        flow.bountyGrunt = k.bountyKnight;
        flow.player = player;
        flow.stageName = "STAGE 4";
        flow.stageTitle = "성좌의 전당";
        flow.clearTitle = "토벌 완료";
        var hud = new GameObject("StageHud").AddComponent<StageHud>();
        hud.player = player;
        hud.guide = guide;
        arena.name = "BossArena";

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, GameScenesMenu.Stage4Path);
        GameScenesMenu.RegisterBuildScenes();
        Debug.Log("[Anathema] Stage 4 scene built: " + GameScenesMenu.Stage4Path);
    }

    // ───────────────────────── 회랑 (x 0~41, 땅 0) ─────────────────────────
    static void BuildCorridor(Transform root, KingdomData k, List<FieldGuide.Section> s)
    {
        var f = Group(root, "A 회랑");
        Wall(f, "S4_Wall_Left", -1f, 0f, -6f, 12f);
        Ground(f, "S4_Ground", 0f, 74f, 0f, 3f);
        Decor(f, "HallBack", new Vector2(37f, 6f), new Vector2(76f, 12f), HallColor, -14);
        foreach (var x in new[] { 6f, 20f, 34f }) Decor(f, "Pillar", new Vector2(x, 4f), new Vector2(1f, 8f), new Color(0.2f, 0.19f, 0.22f), -12);

        var enemies = Group(f, "A_Enemies");
        foreach (var x in new[] { 13.6f, 14.8f, 16f }) Hold(PlaceEnemy(enemies, k.knight, x, 0f));
        Barricade(f, "S4_Barricade", 18f, 0f, 3f, DoorWidth);
        // 방패 기사가 가운데 선 셋 + 낮은 벽 (2.2)
        Hold(PlaceEnemy(enemies, k.knight, 21.4f, 0f));
        var sk = Hold(PlaceEnemy(enemies, k.shieldKnight, 22.7f, 0f));
        sk.AddComponent<EnemyShield>();
        sk.AddComponent<ChargeBlocker>();
        Hold(PlaceEnemy(enemies, k.knight, 24f, 0f));
        Wall(f, "S4_LowWall", 26f, 28f, 0f, 2.2f);
        OneWay(f, "S4_Perch", 31.8f, 34.2f, 3.5f);
        Hold(PlaceEnemy(enemies, k.paladinWeight, 33f, 3.5f));
        Checkpoints(f, new Vector2(3f, 0f), new Vector2(36f, 0f));

        Hint(s, 0f, 41f, "회랑", "전당 앞을 지키는 기사들. 방패 기사가 선 셋은 방패에 도끼를 박고 Q로.");
    }

    // ───────────────────────── 전당 (x 41~73) ─────────────────────────
    static BossArena BuildHall(Transform root, StageData d, KingdomData k, List<FieldGuide.Section> s)
    {
        var f = Group(root, "B 전당");
        var gate = Wall(f, "S4_HallGate", 40f, 41f, 0f, 12.8f);
        Wall(f, "S4_HallWall_Right", 73f, 74f, -5.2f, 12.8f);
        Checkpoints(f, new Vector2(43f, 0f));
        Decor(f, "Throne", new Vector2(70.5f, 1.2f), new Vector2(1.6f, 2.4f), new Color(0.35f, 0.28f, 0.15f), -11);
        foreach (var x in new[] { 50f, 64f }) Decor(f, "Banner", new Vector2(x, 5.3f), new Vector2(1.2f, 3f), new Color(0.75f, 0.68f, 0.45f), -11);
        var platforms = new[]
        {
            new BossGroup.Platform(45.5f, 3f, 1.8f),
            new BossGroup.Platform(57f, 5.5f, 2f),
            new BossGroup.Platform(68.5f, 3f, 1.8f),
        };
        for (int i = 0; i < platforms.Length; i++)
        {
            var pl = platforms[i];
            OneWay(f, "S4_HallPlatform_" + i, pl.x - pl.halfWidth, pl.x + pl.halfWidth, pl.top);
        }

        var dbf = d.debuffs;
        // 단장: 주인공과 비슷한 키의 중갑 기사. 대방패(정면 방패) + 관성 돌진에 버티기
        var masterData = EnsureVariant("Boss_GrandMaster", BossData("Boss_GrandMaster_Base", new Color(0.8f, 0.75f, 0.6f)), x =>
        {
            x.size = new Vector2(0.95f, 1.95f);
            x.maxHp = 40;
            x.color = new Color(0.8f, 0.75f, 0.6f);
        });
        var bosses = Group(f, "Bosses");
        var go = PlaceEnemy(bosses, masterData, 62f, 0f, brain: false);
        go.AddComponent<EnemyShield>();
        go.AddComponent<ChargeBlocker>();
        var master = go.AddComponent<BossGrandMaster>();
        Configure(master, "아우렐", "성좌의 검", "돌아왔구나, 나의 집행자. …아니, 이제는 파문자라 불러야겠지.",
            "의식을 시작하라! 죽이지 마라. 봉인하라!", "법이 풀어 준 자들을… 너 혼자서… 끝까지…");
        master.shacklePayload = dbf.shackle;
        master.weightPayload = dbf.weight;
        master.moveSpeed = 1.8f;
        master.cooldown = 1.9f;
        master.chargeDodgeChance = 0f; // 무거운 기사는 피하지 않는다: 돌진에는 방패로 버티거나 맞부딪힌다
        master.lineColor = new Color(1f, 0.92f, 0.7f);

        // 봉인 의식: 양쪽 발판의 성기사 둘 (처음에는 꺼져 있다)
        var channelerData = EnsureVariant("S4_Channeler", k.paladinWeight, x => { x.attacks = false; x.maxHp = 3; x.respawns = false; });
        var ritualGo = new GameObject("RitualCircle");
        ritualGo.transform.SetParent(f);
        var ritual = ritualGo.AddComponent<RitualCircle>();
        ritual.channelers = new[]
        {
            PlaceEnemy(bosses, channelerData, 45.5f, 3f, brain: false).GetComponent<Enemy>(),
            PlaceEnemy(bosses, channelerData, 68.5f, 3f, brain: false).GetComponent<Enemy>(),
        };
        ritual.x0 = 50f;
        ritual.x1 = 64f;
        ritual.floorY = 0f;
        ritual.payloads = new DebuffDef[] { dbf.weight, dbf.bind, dbf.shackle };
        master.ritual = ritual;

        var groupGo = new GameObject("BossGroup");
        groupGo.transform.SetParent(f);
        var group = groupGo.AddComponent<BossGroup>();
        group.bosses = new BossBase[] { master };
        group.platforms = platforms;

        var arena = new GameObject("BossArena").AddComponent<BossArena>();
        arena.transform.SetParent(f);
        arena.group = group;
        arena.triggerX = 44f;
        arena.entryGate = gate;
        arena.bannerTitle = "'성좌의 검' 아우렐";

        Hint(s, 41f, 74f, "단장", "대방패가 정면을 막고 관성 돌진도 버틴다. 차지 내리찍기로 가르거나, 방패에 도끼를 박고 Q로 깨라. 돌진 베기에는 관성 돌진으로 맞부딪힐 수 있다. 봉인진이 켜지면 위에 서 있지 말고 발판의 성기사를 쓰러뜨려라.");
        return arena;
    }
}
