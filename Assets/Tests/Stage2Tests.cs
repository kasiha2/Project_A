using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// 스테이지 2 (도적 수장 필드): 아레나와 수장 3인, 네임드의 버티기, 압사 한 번, 공격 차례와 강해지기,
/// 돈 수장의 약탈과 되찾기, 세룬의 벽 매달리기. 아레나는 x 41~73, 땅 0.
/// </summary>
public class Stage2Tests : GameplayTestBase
{
    protected override string SceneName => "Stage2";

    static BossGroup Group => Object.FindAnyObjectByType<BossGroup>();
    static T Boss<T>() where T : BossBase => Object.FindAnyObjectByType<T>();
    static float Height(string name) => FindInScene(name).transform.lossyScale.y;

    [UnityTest]
    public IEnumerator Stage2_Loads_WithArenaAndThreeNamedBosses()
    {
        yield return null;
        Assert.IsNotNull(StageFlow.Instance, "StageFlow가 없다");
        Assert.IsNotNull(Object.FindAnyObjectByType<BossArena>(), "BossArena가 없다");
        var g = Group;
        Assert.AreEqual(3, g.bosses.Length);
        foreach (var b in g.bosses) Assert.AreEqual(EnemyGrade.Named, b.Body.Grade, b.name);
        Assert.GreaterOrEqual(Height("S2_ArenaGate"), 5f, "아레나 문은 슈퍼 점프로 넘을 수 없다");
        Assert.GreaterOrEqual(Height("S2_ArenaWall_Right"), 5f);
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
        yield return TeleportAndSettle(new Vector2(46f, 0f));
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
        yield return TeleportAndSettle(new Vector2(42f, 0f));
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
    public IEnumerator NamedBoss_CrushedOnce_ThenSlipsAwayWhileChargeIsHeld()
    {
        // 수장을 오른쪽 벽(73)에 몰아 관성 돌진을 계속 누르고 있어도 압사는 한 번뿐이다
        var assassin = Boss<BossAssassin>();
        Group.maxActingFull = Group.maxActingAfterLoss = 0; // 아무도 패턴을 쓰지 않는다
        foreach (var b in Group.bosses)
        {
            b.chargeDodgeChance = 0f;
            if (b != assassin) Place(b.Body, new Vector2(42.5f, 0.9f)); // 돌진 길에서 치운다 (주인공 뒤)
        }
        var boss = assassin.Body;
        int crushes = 0;
        boss.Crushed += () => crushes++;
        Place(boss, new Vector2(69f, 0.9f));
        yield return TeleportAndSettle(new Vector2(62f, 0f), 0.2f);
        var s = Input(1f); s.charge = true;
        bool immune = false;
        yield return Hold(3f, s, () => immune |= boss.PlowImmune);
        Assert.AreEqual(1, crushes, "벽에 몰아도 압사는 한 번만");
        Assert.IsTrue(immune, "압사를 버틴 뒤에는 한동안 돌진에 휘말리지 않는다");
        Assert.IsTrue(boss.Alive);
    }

    [UnityTest]
    public IEnumerator Alchemist_HangsOnTheWall_HeldInPlace_UntilHitTwice()
    {
        // 세룬: 주인공에게서 먼 벽(오른쪽 245)에 등반 장비로 매달린다. 로직은 고정: 맞아도 밀리지 않고, 두 번 맞으면 떨어진다
        var alc = Boss<BossAlchemist>();
        var body = alc.Body;
        yield return alc.PerchNow();
        Assert.IsTrue(alc.Perched, "벽에 매달려야 한다");
        Assert.GreaterOrEqual(body.Col.bounds.min.y, alc.perchFeetY - 0.8f, "높은 곳에 매달린다");
        Assert.Greater(body.transform.position.x, 71f, "주인공에게서 먼 오른쪽 벽");
        yield return new WaitForSeconds(0.5f);
        Vector2 p0 = body.transform.position;
        body.TakeHit(new HitInfo { damage = 1, knockback = new Vector2(-8f, 3f), type = HitType.Axe, point = body.Col.bounds.center });
        yield return new WaitForSeconds(0.4f);
        Assert.IsTrue(alc.Perched, "한 번 맞아서는 버틴다");
        Assert.Less(Vector2.Distance(p0, body.transform.position), 0.05f, "매달린 동안은 맞아도 밀리지 않는다");
        body.TakeHit(new HitInfo { damage = 1, knockback = new Vector2(-8f, 3f), type = HitType.Axe, point = body.Col.bounds.center });
        yield return null;
        Assert.IsFalse(alc.Perched, "두 번 맞으면 떨어진다");
    }
}
