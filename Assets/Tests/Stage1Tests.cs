using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// 스테이지 1 (숲, 일반 필드): 씬 구성, 지형 높이 규칙, 돌진 구간 배치, 봉인 뒤 게임오버 화면, 도끼 변형(한손 ↔ 양손, 차지로 커짐),
/// 헌금함, 필드 끝에서 클리어. 수장 테스트는 Stage2Tests.
/// </summary>
public class Stage1Tests : GameplayTestBase
{
    protected override string SceneName => "Stage1";

    const float SuperJumpMax = 4.5f;


    /// <summary>지형 블록의 높이 (블록은 크기만큼 늘린 정사각형이다. 꺼져 있는 아레나 문도 잰다).</summary>
    static float Height(string name) => FindInScene(name).transform.lossyScale.y;

    [UnityTest]
    public IEnumerator Stage1_Loads_AsAFieldThatLeadsToStage2()
    {
        yield return null;
        Assert.IsNotNull(StageFlow.Instance, "StageFlow가 없다");
        Assert.IsNull(Object.FindAnyObjectByType<BossArena>(), "수장전은 스테이지 2로 옮겼다");
        Assert.AreEqual(GameScenes.Stage2, StageFlow.Instance.nextScene, "스테이지 1 다음은 스테이지 2");
        Assert.IsNotNull(Object.FindAnyObjectByType<StageExit>(), "필드 끝에 닿으면 클리어");
        Assert.IsNull(Object.FindAnyObjectByType<FieldTeleporter>(), "스테이지에는 시험 필드 이동이 없다");
    }

    [UnityTest]
    public IEnumerator Stage1_Heights_FollowSuperJumpRules()
    {
        yield return null;
        Assert.Less(Height("S1_HighRock"), SuperJumpMax, "높은 바위는 슈퍼 점프로 올라야 한다");
        Assert.AreEqual(2.2f, Height("S1_LowWall"), 0.01f, "낮은 벽: 박힌 채 꼭대기를 잡는 높이");
        Assert.AreEqual(2.2f, Height("S1_CaveExit"), 0.01f, "소굴 출구: 박힌 채 오르는 높이 (도둑은 못 넘는다)");
        // 바위 위(5.6)에서 약한 바닥(1.8)으로 떨어지는 높이가 3칸 이상이어야 부서진다
        var rock = FindInScene("S1_HighRock").GetComponent<Collider2D>().bounds;
        var weak = FindInScene("S1_WeakFloor (Slam 3+)").GetComponent<Collider2D>().bounds;
        Assert.GreaterOrEqual(rock.max.y - weak.max.y, 3f);
    }

    [UnityTest]
    public IEnumerator Seal_InStage_ShowsGameOverScreen()
    {
        var shackle = Resources.FindObjectsOfTypeAll<ShackleDef>().First();
        yield return TeleportAndSettle(new Vector2(20f, 0f));
        for (int i = 0; i < 5; i++)
        {
            player.Debuffs.Apply(shackle, new DebuffContext { hitPoint = player.Col.bounds.center + Vector3.right, direction = Vector2.left });
            yield return null;
        }
        Assert.IsTrue(player.Debuffs.Sealed, "족쇄 5개 = 봉인 (같은 종류는 1.5배)");
        yield return new WaitForSeconds(player.Debuffs.sealRestartDelay + 0.5f);
        Assert.AreEqual(StageFlow.Phase.GameOver, StageFlow.Instance.Current, "스테이지에서 봉인되면 게임오버 화면");
    }

    [UnityTest]
    public IEnumerator AxeForm_TwoHandedIsBigger_AndChargeGrowsIt()
    {
        yield return TeleportAndSettle(new Vector2(5f, 0f), 0.6f);
        var view = player.View;
        Assert.AreEqual(ShieldPosition.Back, player.Shield.shieldPosition);
        Assert.AreEqual(view.twoHandAxeScale, view.AxeScale, 0.05f, "방패를 등에 메면 양손 도끼 (크다)");

        var s = Input();
        s.shieldSwitch = true;
        yield return Tap(s);
        yield return Hold(1f, Input());
        Assert.AreEqual(ShieldPosition.Hand, player.Shield.shieldPosition);
        Assert.AreEqual(1f, view.AxeScale, 0.05f, "방패를 손에 들면 한손 도끼");

        // 서서 평타 키를 누르고 있으면 차지: 도끼가 커진다
        var press = Input();
        press.attack = true;
        press.attackHeld = true;
        yield return Tap(press);
        var held = Input();
        held.attackHeld = true;
        yield return Hold(1.2f, held);
        Assert.IsTrue(player.Melee.Charging, "누르고 있으면 차지");
        Assert.Greater(view.AxeScale, 1f + view.chargeAxeGrow * 0.8f, "가득 모으면 도끼가 커진다");
        yield return Hold(0.3f, Input());
    }

    [UnityTest]
    public IEnumerator Stage1_DashSpots_ShowThreeEnemiesBeforeAWall()
    {
        // 돌진 구간: 적 3명 + 그 뒤의 가벽이나 오를 벽. 소굴 입구는 도움닫기가 모자라 Q, 앞마당 둘째는 셋 중 하나가 방패병
        yield return null;
        foreach (var name in new[] { "S1_Barricade", "S1_LowWall", "S1_CaveBarricade", "S1_YardBarricade", "S1_ShieldBarricade" })
        {
            var wall = FindInScene(name).GetComponent<Collider2D>().bounds;
            var es = EnemiesBetween(wall.min.x - 6f, wall.min.x).Where(e => Mathf.Abs(e.Col.bounds.min.y - wall.min.y) < 0.5f).ToArray();
            Assert.AreEqual(3, es.Length, name + " 앞에 적 3명");
            Assert.IsTrue(es.All(e => !e.GetComponent<EnemyBrain>() || e.GetComponent<EnemyBrain>().holdGround), name + " 앞의 적은 자리를 지킨다");
        }
        var sb = FindInScene("S1_ShieldBarricade").GetComponent<Collider2D>().bounds;
        Assert.IsTrue(EnemiesBetween(sb.min.x - 6f, sb.min.x).Any(e => e.Shield), "셋 가운데 하나는 방패병");
        var cave = FindInScene("S1_CaveBarricade").GetComponent<Collider2D>().bounds;
        var drop = FindInScene("S1_WeakFloor (Slam 3+)").GetComponent<Collider2D>().bounds;
        Assert.Less(cave.min.x - drop.max.x, 6f, "소굴 가벽은 떨어진 자리에서 가까워 관성 돌진으로 속도를 못 낸다");
    }

    [UnityTest]
    public IEnumerator DonationBox_ThreeFamilies_CoinsBuyUpgradesAndCharm()
    {
        // 아레나 앞 쉬어 가는 곳의 헌금함: 정화(소모품), 무기 강화, 신체 강화 세 계열. 쓰러진 적은 금화를 떨어뜨린다
        yield return null;
        Assert.IsNotNull(Object.FindAnyObjectByType<DonationBox>(), "헌금함이 있어야 한다");
        PlayerProgress.Reset();

        // 금화: 주인공 옆의 산적을 쓰러뜨리면 금화가 떨어지고, 가까이 있으면 주워진다
        var bandit = EnemiesBetween(12f, 15f)[0];
        yield return TeleportAndSettle(new Vector2(bandit.transform.position.x - 1f, 0f), 0.1f);
        bandit.Health.Kill(false, 1);
        yield return Hold(2f, Input());
        Assert.Greater(PlayerProgress.Coins, 0, "쓰러진 적의 금화를 줍는다");

        float chain0 = axe.chainLength, accel0 = player.Charge.chargeAccel;
        PlayerProgress.AddCoins(100);
        Assert.IsTrue(PlayerProgress.Buy(PlayerProgress.Family.Weapon, player));
        Assert.AreEqual(chain0 + PlayerProgress.WeaponChainBonus, axe.chainLength, 0.01f, "무기 강화: 사슬이 길어진다");
        Assert.IsFalse(PlayerProgress.Buy(PlayerProgress.Family.Weapon, player), "강화는 한 번만");
        Assert.IsTrue(PlayerProgress.Buy(PlayerProgress.Family.Body, player));
        Assert.Greater(player.Charge.chargeAccel, accel0, "신체 강화: 관성 돌진 가속이 붙는다");
        Assert.IsTrue(PlayerProgress.Buy(PlayerProgress.Family.Purify, player));
        Assert.AreEqual(1, PlayerProgress.Charms);

        // 정화 부적 (G): 몸에 걸린 디버프를 모두 푼다
        var shackle = Resources.FindObjectsOfTypeAll<ShackleDef>().First();
        var blind = Resources.FindObjectsOfTypeAll<BlindDef>().First();
        player.Debuffs.Apply(shackle, new DebuffContext { hitPoint = (Vector2)player.Col.bounds.center + Vector2.right, direction = Vector2.left });
        player.Debuffs.Apply(blind, new DebuffContext { hitPoint = (Vector2)player.Col.bounds.center + Vector2.right, direction = Vector2.left });
        Assert.AreEqual(2, player.Debuffs.Count);
        var g = Input(); g.useItem = true;
        yield return Tap(g);
        yield return null;
        Assert.AreEqual(0, player.Debuffs.Count, "정화 부적이 디버프를 모두 푼다");
        Assert.AreEqual(0, PlayerProgress.Charms);
        PlayerProgress.Reset();
    }

    [UnityTest]
    public IEnumerator FieldEnd_ClearsStage_WithNextStageMenu()
    {
        // 소굴 깊은 곳 입구에 닿으면 클리어 화면 (다음 스테이지로)
        player.Debuffs.autoRestart = false;
        yield return TeleportAndSettle(new Vector2(213.5f, -0.8f), 0.1f);
        yield return Hold(1f, Input(1f));
        yield return new WaitForSecondsRealtime(1.2f);
        Assert.AreEqual(StageFlow.Phase.Clear, StageFlow.Instance.Current, "필드 끝에 닿으면 클리어");
    }

    [UnityTest]
    public IEnumerator Hunter_HarpoonPullsTowardIt()
    {
        // 앞마당의 사냥꾼(194): 작살 디버프 (바이킹 디버프를 숲에 미리 둔 것)
        yield return null;
        var hunter = EnemiesBetween(193f, 195f).First();
        Assert.IsTrue(hunter.data.payload is HarpoonDef, "사냥꾼은 작살을 던진다");
    }
}
