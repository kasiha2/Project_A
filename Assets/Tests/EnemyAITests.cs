using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>적 AI (순찰 → 발견 → 교전)와 등급별 충돌 (잡몹끼리는 부딪히지 않는다).</summary>
public class EnemyAITests : GameplayTestBase
{
    /// <summary>스스로 움직이지 않게 AI와 공격을 끈다 (충돌만 본다).</summary>
    static void Freeze(Enemy e)
    {
        if (e.TryGetComponent(out EnemyBrain b)) b.enabled = false;
        if (e.TryGetComponent(out EnemyAttacker a)) a.enabled = false;
    }

    [UnityTest]
    public IEnumerator Grunts_PassThroughEachOther_VeteransStillCollide()
    {
        yield return TeleportAndSettle(new Vector2(503f, 0f), 0.2f);
        // 5번 필드 잡몹 둘을 같은 자리에 겹쳐 놓는다: 잡몹끼리는 밀어내지 않는다
        var grunts = EnemiesBetween(540f, 555f).Where(e => e.Grade == EnemyGrade.Grunt).Take(2).ToArray();
        Assert.AreEqual(2, grunts.Length);
        foreach (var g in grunts) Freeze(g);
        Place(grunts[0], new Vector2(548f, 0.5f));
        Place(grunts[1], new Vector2(548.1f, 0.5f));
        // 1번 필드 허수아비(베테랑 등급) 둘도 겹쳐 놓는다: 서로 밀어낸다
        var dummies = EnemiesBetween(106f, 110f);
        Assert.AreEqual(2, dummies.Length);
        Place(dummies[0], new Vector2(107f, 0.8f));
        Place(dummies[1], new Vector2(107.1f, 0.8f));
        yield return Hold(0.5f, Input());

        float gruntGap = Mathf.Abs(grunts[0].transform.position.x - grunts[1].transform.position.x);
        float dummyGap = Mathf.Abs(dummies[0].transform.position.x - dummies[1].transform.position.x);
        Assert.Less(gruntGap, 0.3f, "잡몹끼리는 겹쳐 있어도 밀어내지 않아야 한다");
        Assert.Greater(dummyGap, 0.6f, "베테랑 이상끼리는 부딪혀 밀려나야 한다");
        Assert.AreEqual(Layers.Grunt, grunts[0].gameObject.layer);
    }

    [UnityTest]
    public IEnumerator Ranged_PatrolsThenNoticesThenAttacks()
    {
        // 8번 필드 첫 원거리 적(x 1022, 감지 14, 순찰 2.5): 시작 지점(1004)에서는 아직 모른다
        yield return TeleportAndSettle(new Vector2(1004f, 0f), 0.3f);
        var ranged = EnemiesBetween(1015f, 1030f).First();
        var brain = ranged.GetComponent<EnemyBrain>();
        Assert.AreEqual(EnemyBrain.Mode.Patrol, brain.Current, "멀리 있으면 순찰 중이어야 한다");
        float x0 = ranged.transform.position.x;
        yield return Hold(2.5f, Input());
        Assert.AreEqual(EnemyBrain.Mode.Patrol, brain.Current);
        Assert.Greater(Mathf.Abs(ranged.transform.position.x - x0), 0.3f, "순찰하며 좌우로 움직여야 한다");

        // 다가가면 발견('!') → 교전, 그 뒤에 예고와 공격이 온다
        bool sawNotice = false, attackedBeforeEngage = false, telegraphed = false;
        player.TeleportTo(new Vector2(1012f, 0f));
        yield return Hold(3f, Input(), () =>
        {
            sawNotice |= brain.Current == EnemyBrain.Mode.Notice;
            if (brain.Current != EnemyBrain.Mode.Engage && ranged.telegraph > 0f) attackedBeforeEngage = true;
            telegraphed |= brain.Current == EnemyBrain.Mode.Engage && ranged.telegraph > 0f;
        });
        Assert.IsTrue(sawNotice, "발견 단계('!')를 거쳐야 한다");
        Assert.IsFalse(attackedBeforeEngage, "교전 전에는 공격 예고를 시작하지 않아야 한다");
        Assert.AreEqual(EnemyBrain.Mode.Engage, brain.Current);
        Assert.IsTrue(telegraphed, "교전 중에는 공격 예고를 해야 한다");

        // 멀리 떠나면 놓치고 순찰로 돌아간다
        player.TeleportTo(new Vector2(1060f, 0f)); // 놓침 거리(18) 밖
        yield return Hold(0.3f, Input());
        Assert.AreEqual(EnemyBrain.Mode.Patrol, brain.Current, "놓치면 순찰로 돌아가야 한다");
    }

    [UnityTest]
    public IEnumerator Grunt_NoticesAndRushesIn()
    {
        // 5번 필드 잡몹 무리(x 545~551, 감지 10): 다가가면 발견하고 달려온다
        yield return TeleportAndSettle(new Vector2(532f, 0f), 0.2f);
        foreach (var e in EnemiesBetween(520f, 535f)) Freeze(e); // 앞의 원거리 적은 끈다
        var grunt = EnemiesBetween(540f, 555f).First(e => e.Grade == EnemyGrade.Grunt);
        var brain = grunt.GetComponent<EnemyBrain>();
        Assert.AreEqual(EnemyBrain.Mode.Patrol, brain.Current);
        player.TeleportTo(new Vector2(537f, 0f));
        float x0 = grunt.transform.position.x;
        yield return Hold(1.2f, Input());
        Assert.AreEqual(EnemyBrain.Mode.Engage, brain.Current);
        Assert.Less(grunt.transform.position.x, x0 - 2f, "주인공 쪽으로 달려와야 한다");
    }
}
