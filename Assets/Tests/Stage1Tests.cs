using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// 스테이지 1: 씬 구성, 지형 높이 규칙, 네임드(수장)의 버티기, 공격 차례와 강해지기, 돈 수장의 약탈과 되찾기,
/// 봉인 뒤 게임오버 화면, 도끼 변형(한손 ↔ 양손, 차지로 커짐).
/// </summary>
public class Stage1Tests : GameplayTestBase
{
    protected override string SceneName => "Stage1";

    const float SuperJumpMax = 4.5f;

    static BossGroup Group => Object.FindAnyObjectByType<BossGroup>();
    static T Boss<T>() where T : BossBase => Object.FindAnyObjectByType<T>();

    /// <summary>지형 블록의 높이 (블록은 크기만큼 늘린 정사각형이다. 꺼져 있는 아레나 문도 잰다).</summary>
    static float Height(string name) => FindInScene(name).transform.lossyScale.y;

    [UnityTest]
    public IEnumerator Stage1_Loads_WithFlowArenaAndThreeNamedBosses()
    {
        yield return null;
        Assert.IsNotNull(StageFlow.Instance, "StageFlow가 없다");
        Assert.IsNotNull(Object.FindAnyObjectByType<BossArena>(), "BossArena가 없다");
        var g = Group;
        Assert.AreEqual(3, g.bosses.Length);
        foreach (var b in g.bosses) Assert.AreEqual(EnemyGrade.Named, b.Body.Grade, b.name);
        Assert.IsNull(Object.FindAnyObjectByType<FieldTeleporter>(), "스테이지에는 시험 필드 이동이 없다");
    }

    [UnityTest]
    public IEnumerator Stage1_Heights_FollowSuperJumpRules()
    {
        yield return null;
        Assert.Less(Height("S1_HighRock"), SuperJumpMax, "높은 바위는 슈퍼 점프로 올라야 한다");
        Assert.AreEqual(2.2f, Height("S1_LowWall"), 0.01f, "낮은 벽: 박힌 채 꼭대기를 잡는 높이");
        Assert.AreEqual(2.2f, Height("S1_CaveExit"), 0.01f, "소굴 출구: 박힌 채 오르는 높이 (도둑은 못 넘는다)");
        Assert.GreaterOrEqual(Height("S1_ArenaGate"), 5f, "아레나 문은 슈퍼 점프로 넘을 수 없다");
        Assert.GreaterOrEqual(Height("S1_ArenaWall_Right"), 5f);
        // 바위 위(5.6)에서 약한 바닥(1.8)으로 떨어지는 높이가 3칸 이상이어야 부서진다
        var rock = FindInScene("S1_HighRock").GetComponent<Collider2D>().bounds;
        var weak = FindInScene("S1_WeakFloor (Slam 3+)").GetComponent<Collider2D>().bounds;
        Assert.GreaterOrEqual(rock.max.y - weak.max.y, 3f);
    }

    [UnityTest]
    public IEnumerator NamedBoss_SurvivesCrush_AndCapsBigHits()
    {
        var boss = Boss<BossAssassin>().Body;
        int hp = boss.Hp;
        boss.Crush(1);
        yield return null;
        Assert.IsTrue(boss.Alive, "수장은 압사로 죽지 않는다");
        Assert.AreEqual(hp - boss.data.crushDamage, boss.Hp, "압사 대신 crushDamage만큼 다친다");

        hp = boss.Hp;
        boss.TakeHit(new HitInfo { damage = 99, knockback = new Vector2(16f, 4f), type = HitType.Melee, point = boss.Col.bounds.center });
        yield return null;
        Assert.IsTrue(boss.Alive, "패링 베기(99)도 한 번에는 상한까지만");
        Assert.AreEqual(hp - boss.data.maxHitDamage, boss.Hp);
    }

    [UnityTest]
    public IEnumerator Bosses_TakeTurns_ThenEnrageAfterOneFalls()
    {
        player.Debuffs.autoRestart = false;
        yield return TeleportAndSettle(new Vector2(218f, -0.8f));
        var g = Group;
        float t = 0f;
        while (!g.Fighting && t < 6f) { t += Time.deltaTime; yield return null; }
        Assert.IsTrue(g.Fighting, "아레나에 들어가면 싸움이 시작된다");

        int maxActing = 0;
        for (t = 0f; t < 4f; t += Time.deltaTime)
        {
            maxActing = Mathf.Max(maxActing, g.ActingCount);
            yield return null;
        }
        Assert.AreEqual(1, maxActing, "셋이 살아 있을 때는 한 번에 한 명만 공격한다");

        var fallen = Boss<BossGreed>();
        fallen.Body.Health.Kill(false, 0);
        yield return new WaitForSeconds(0.8f);
        var others = g.bosses.Where(b => b && b != fallen).ToArray();
        Assert.AreEqual(2, g.AliveCount);
        Assert.IsTrue(others.All(b => b.Enraged), "동료가 쓰러지면 남은 수장이 강해진다");
        Assert.AreEqual(2, g.MaxActing, "한 명이 쓰러진 뒤에는 둘이 함께 공격할 수 있다");
    }

    [UnityTest]
    public IEnumerator GreedBoss_StealsGear_AndDropsItWhenHit()
    {
        player.Debuffs.autoRestart = false;
        var greed = Boss<BossGreed>();
        yield return TeleportAndSettle(new Vector2(214f, -0.8f));
        var loot = player.Debuffs.Apply(greed.lootPayload, new DebuffContext
        {
            hitPoint = greed.Body.Col.bounds.center, direction = Vector2.left, source = greed.Body,
        });
        yield return null;
        Assert.IsNotNull(loot);
        Assert.IsTrue(greed.Carrying, "돈 수장이 장비를 들고 있다");
        Assert.IsFalse(player.Equipment.HasAxe, "손에 든 도끼를 빼앗긴다");

        greed.Body.TakeHit(new HitInfo { damage = 1, knockback = Vector2.right, type = HitType.Melee, point = greed.Body.Col.bounds.center });
        yield return null;
        Assert.IsFalse(greed.Carrying, "맞으면 보따리를 떨어뜨린다");
        Assert.IsNotNull(Object.FindAnyObjectByType<LootBundle>(), "보따리가 떨어져 있다");
    }

    [UnityTest]
    public IEnumerator Seal_InStage_ShowsGameOverScreen()
    {
        var shackle = Boss<BossAssassin>().comboPayload;
        yield return TeleportAndSettle(new Vector2(20f, 0f));
        for (int i = 0; i < 3; i++)
        {
            player.Debuffs.Apply(shackle, new DebuffContext { hitPoint = player.Col.bounds.center + Vector3.right, direction = Vector2.left });
            yield return null;
        }
        Assert.IsTrue(player.Debuffs.Sealed, "족쇄 3개 = 이동 봉인");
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
}
