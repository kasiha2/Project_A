using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// 스테이지 4 (성좌의 전당, 마지막 수장): 단장의 대방패, 방패를 깨는 Q, 2페이즈 봉인 의식, 쓰러지면 처형인의 대검.
/// 전당은 x 41~73, 땅 0. 단장은 62.
/// </summary>
public class Stage4Tests : GameplayTestBase
{
    protected override string SceneName => "Stage4";

    static BossGrandMaster Master => Object.FindAnyObjectByType<BossGrandMaster>();
    static RitualCircle Ritual => Object.FindAnyObjectByType<RitualCircle>();

    [UnityTest]
    public IEnumerator Stage4_Loads_WithGrandMasterAndRitual()
    {
        yield return null;
        Assert.IsNotNull(Object.FindAnyObjectByType<BossArena>());
        var m = Master;
        Assert.IsNotNull(m, "단장이 있어야 한다");
        Assert.AreEqual(EnemyGrade.Named, m.Body.Grade);
        Assert.IsNotNull(m.Body.Shield, "대방패를 든다");
        Assert.IsNotNull(m.GetComponent<ChargeBlocker>(), "관성 돌진을 버틴다");
        Assert.AreEqual(2, Ritual.channelers.Length);
        Assert.IsTrue(Ritual.channelers.All(c => !c.gameObject.activeSelf), "의식 성기사는 2페이즈에 나타난다");
        Assert.IsTrue(string.IsNullOrEmpty(StageFlow.Instance.nextScene), "마지막 스테이지");
    }

    [UnityTest]
    public IEnumerator AxeInShield_ThenQ_BreaksShield_HalvesHp()
    {
        // 단장(62)의 대방패에 도끼를 박고 Q: 방패가 깨지고 최대 체력의 절반을 잃는다 (곧바로 2페이즈)
        yield return TeleportAndSettle(new Vector2(52f, 0f), 0.3f);
        var m = Master;
        m.Body.FacingX = -1;
        int maxHp = m.Body.Health.maxHp;
        float handY = player.hand.position.y;
        yield return ThrowUntilStuck(() => new Vector2(66f, handY));
        Assert.IsTrue(axe.StuckInShield, "도끼가 대방패에 박힌다");
        var q = Input(); q.axeDash = true;
        yield return Tap(q);
        yield return Hold(1.2f, Input());
        Assert.IsFalse(m.Body.Shield.Intact, "대방패가 깨진다");
        Assert.LessOrEqual(m.Body.Hp, maxHp - Mathf.CeilToInt(maxHp * 0.5f), "최대 체력의 절반을 잃는다");
        Assert.IsTrue(m.Alive);
    }

    [UnityTest]
    public IEnumerator Ritual_StartsAtHalfHp_CircleSeals_KillingChannelersEndsIt()
    {
        player.Debuffs.autoRestart = false;
        var m = Master;
        var group = Object.FindAnyObjectByType<BossGroup>();
        group.maxActingFull = group.maxActingAfterLoss = 0; // 패턴은 쓰지 않는다 (의식은 체력으로 시작)
        yield return TeleportAndSettle(new Vector2(46f, 0f), 0.2f);
        for (float t = 0f; t < 6f && !group.Fighting; t += Time.deltaTime) yield return null;
        Assert.IsTrue(group.Fighting);

        m.Body.Damage(m.Body.Health.maxHp / 2, true);
        yield return new WaitForSeconds(0.3f);
        Assert.IsTrue(m.RitualStarted, "체력 절반에서 봉인 의식");
        Assert.IsTrue(m.Enraged, "단장이 강해진다");
        Assert.IsTrue(Ritual.Active);
        Assert.IsTrue(Ritual.channelers.All(c => c.gameObject.activeSelf && c.Alive), "발판에 성기사 둘이 나타난다");

        // 봉인진 위에 머무르면 디버프가 하나씩 붙는다
        m.enabled = false;
        Place(m.Body, new Vector2(71f, 1f));
        yield return TeleportAndSettle(new Vector2(55f, 0f), 0.1f);
        yield return Hold(Ritual.interval + 0.6f, Input());
        Assert.GreaterOrEqual(player.Debuffs.Count, 1, "봉인진 위에 있으면 디버프가 붙는다");

        foreach (var c in Ritual.channelers) c.Health.Kill(false, 1);
        yield return null;
        yield return null;
        Assert.IsFalse(Ritual.Active, "성기사를 모두 쓰러뜨리면 봉인진이 꺼진다");
    }

    [UnityTest]
    public IEnumerator GrandMaster_DropsExecutionersSword()
    {
        yield return null;
        var m = Master;
        var title = m.swordTitle;
        m.Body.Health.Kill(false, 1);
        yield return new WaitForSeconds(0.8f);
        var sword = Object.FindObjectsByType<WantedPoster>().FirstOrDefault(p => p.title == title);
        Assert.IsNotNull(sword, "처형인의 대검을 떨어뜨린다");
        StringAssert.Contains("IUSTITIA ULTRA LEGEM", sword.body, "칼날의 글귀");
    }
}
