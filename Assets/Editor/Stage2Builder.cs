using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static SceneKit;
using static Stage1Builder;

/// <summary>
/// 메뉴 Anathema > Build Stage 2 Scene : 스테이지 2 "소굴의 주인들" (도적 수장 필드, 수장 3인).
/// 스테이지 1 끝의 소굴 깊은 곳 입구에서 이어진다: 짧은 굴(산적 셋 + 가벽, 족쇄 화살 궁수) → 수장전 아레나.
/// 수장 아레나는 스테이지 1에 있던 것을 그대로 옮겼다 (x 213~245 → 41~73, 땅 -0.8 → 0). 배치와 수치는 초안.
/// </summary>
public static class Stage2Builder
{
    [MenuItem("Anathema/Build Stage 2 Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        PrepareCommon();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var d = LoadStageData();
        var rig = CreateCameraAndLight(Sky);
        var root = new GameObject("Stage2").transform;
        var sections = new List<FieldGuide.Section>();

        BuildDepths(root, d, sections);
        var arena = BuildArena(root, d, sections);

        var player = CreatePlayer(new Vector2(3f, 0f));
        var axe = CreateAxe(player);
        player.axe = axe;
        rig.target = player;

        var guide = new GameObject("FieldGuide").AddComponent<FieldGuide>();
        guide.sections = sections.ToArray();
        var flow = new GameObject("StageFlow").AddComponent<StageFlow>();
        flow.player = player;
        flow.stageName = "STAGE 2";
        flow.stageTitle = "소굴의 주인들";
        flow.clearTitle = "토벌 완료";
        flow.nextScene = GameScenes.Stage3;
        var hud = new GameObject("StageHud").AddComponent<StageHud>();
        hud.player = player;
        hud.guide = guide;
        arena.name = "BossArena";

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, GameScenesMenu.Stage2Path);
        GameScenesMenu.RegisterBuildScenes();
        Debug.Log("[Anathema] Stage 2 scene built: " + GameScenesMenu.Stage2Path);
    }

    // ───────────────────────── 소굴 깊은 곳 (x 0~41, 땅 0) ─────────────────────────
    static void BuildDepths(Transform root, StageData d, List<FieldGuide.Section> s)
    {
        var f = Group(root, "A 소굴 깊은 곳");
        Wall(f, "S2_Wall_Left", -1f, 0f, -6f, 12f);
        Ground(f, "S2_Ground", 0f, 74f, 0f, 3f);
        Decor(f, "CaveBack", new Vector2(20f, 4f), new Vector2(42f, 8f), CaveColor, -14);
        foreach (var x in new[] { 8f, 30f }) Decor(f, "Torch", new Vector2(x, 2.2f), new Vector2(0.18f, 0.5f), new Color(0.95f, 0.6f, 0.2f), -9);

        var enemies = Group(f, "A_Enemies");
        // 도움닫기가 넉넉한 가벽 앞의 산적 셋 (관성 돌진), 가벽 너머 산적과 발판 위의 족쇄 화살 궁수
        foreach (var x in new[] { 20.6f, 21.8f, 23f }) Hold(PlaceEnemy(enemies, d.bandit, x, 0f));
        Barricade(f, "S2_Barricade", 25f, 0f, 3f);
        foreach (var x in new[] { 27.6f, 28.5f, 29.4f }) PlaceEnemy(enemies, d.bandit, x, 0f);
        OneWay(f, "S2_ArcherPerch", 32.8f, 35.2f, 3.5f);
        Hold(PlaceEnemy(enemies, d.archerShackle, 34f, 3.5f));
        Checkpoints(f, new Vector2(3f, 0f), new Vector2(37f, 0f));

        Hint(s, 0f, 41f, "소굴 깊은 곳", "수장들이 기다린다. 가벽 앞의 산적은 관성 돌진으로 가벽째 휩쓸어라.");
    }

    // ───────────────────────── 수장전 아레나 (x 41~73) ─────────────────────────
    static BossArena BuildArena(Transform root, StageData d, List<FieldGuide.Section> s)
    {
        var f = Group(root, "B 수장전");
        // 들어오면 뒤의 문(40~41)이 닫힌다. 양쪽 벽은 슈퍼 점프로 못 넘는다 (Q로 들이받는 벽)
        var gate = Wall(f, "S2_ArenaGate", 40f, 41f, 0f, 12.8f);
        Wall(f, "S2_ArenaWall_Right", 73f, 74f, -5.2f, 12.8f);
        Checkpoints(f, new Vector2(43f, 0f));
        Decor(f, "Banner", new Vector2(50f, 5.3f), new Vector2(1.2f, 3f), new Color(0.45f, 0.1f, 0.1f), -11);
        Decor(f, "Banner", new Vector2(64f, 5.3f), new Vector2(1.2f, 3f), new Color(0.45f, 0.1f, 0.1f), -11);
        // 발판 (한쪽 방향): 수장들이 위아래로 흩어진다. 양쪽(3)은 슈퍼 점프로, 가운데 높은 발판(5.5)은 양쪽 발판에서
        var platforms = new[]
        {
            new BossGroup.Platform(45.5f, 3f, 1.8f),
            new BossGroup.Platform(57f, 5.5f, 2f),
            new BossGroup.Platform(68.5f, 3f, 1.8f),
        };
        for (int i = 0; i < platforms.Length; i++)
        {
            var pl = platforms[i];
            OneWay(f, "S2_ArenaPlatform_" + i, pl.x - pl.halfWidth, pl.x + pl.halfWidth, pl.top);
        }

        var bosses = Group(f, "Bosses");
        var dbf = d.debuffs;
        var assassin = PlaceEnemy(bosses, d.assassin, 53f, 0f, brain: false).AddComponent<BossAssassin>();
        Configure(assassin, "카이로", "무음", "…청부는 청부다. 네 목값은 이미 받았다.",
            "…놈들이 쓰러졌다고? 셈이 바뀌었군.", "…청부… 실패인가.");
        assassin.comboPayload = dbf.shackle;
        assassin.lungePayload = dbf.bounty;
        assassin.moveSpeed = 3.2f;
        assassin.cooldown = 1.6f;

        var greed = PlaceEnemy(bosses, d.greed, 60f, 0f, brain: false).AddComponent<BossGreed>();
        Configure(greed, "바르텔", "금니", "그 갑옷, 녹이면 금화 몇 닢이나 나오려나!",
            "이, 이 괴물이…! 얼마면 돼! 얼마면 살려 줄 거냐!", "돈이라면… 얼마든지… 있는데…");
        greed.lootPayload = dbf.loot;
        greed.henchmanPrefab = d.banditPrefab;
        greed.hireLeftX = 42.5f;
        greed.hireRightX = 71.5f;
        greed.cooldown = 2f;

        var alchemist = PlaceEnemy(bosses, d.alchemist, 68f, 0f, brain: false).AddComponent<BossAlchemist>();
        Configure(alchemist, "세룬", "독안개", "숨 쉬는 것부터 후회하게 해 주지.",
            "법정에서도 못 건드린 나를…! 독이 모자라겠군.", "해독제가… 없는 독이었나…");
        alchemist.smokePayload = dbf.blind;
        alchemist.bindPayload = dbf.bind;
        alchemist.moveSpeed = 2.2f;
        alchemist.cooldown = 2.2f;
        alchemist.perchLeftX = 41f;    // 문 안쪽 면
        alchemist.perchRightX = 73f;   // 오른쪽 벽 안쪽 면
        alchemist.perchFeetY = 4.2f;

        var groupGo = new GameObject("BossGroup");
        groupGo.transform.SetParent(f);
        var group = groupGo.AddComponent<BossGroup>();
        group.bosses = new BossBase[] { assassin, greed, alchemist };
        group.platforms = platforms;

        var arena = new GameObject("BossArena").AddComponent<BossArena>();
        arena.transform.SetParent(f);
        arena.group = group;
        arena.triggerX = 44f;
        arena.entryGate = gate;
        arena.bannerTitle = "무법자의 수장들";

        Hint(s, 41f, 74f, "수장전", "셋이 차례로 덤빈다. 적 앞의 괄호가 노랗게 번쩍이면 패링. 벽에 처박으면 크게 다치지만 한 번뿐이다. 벽에 매달린 수장은 던진 도끼나 Q로 떨어뜨리고, 장비를 훔친 수장은 아무 공격이나 맞혀 떨어뜨려라.");
        return arena;
    }
}
