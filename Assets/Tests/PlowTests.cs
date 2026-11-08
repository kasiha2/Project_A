using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>관성 돌진 / 도끼 돌진에 휘말린 적: 압사, 부서지는 벽, 날리기.</summary>
public class PlowTests : GameplayTestBase
{
    [UnityTest]
    public IEnumerator Charge_IntoSolidWall_CrushesAllEnemies()
    {
        // 3번 필드: 왼쪽 부서지지 않는 벽(x 300) 앞 적 3
        var es = EnemiesBetween(303f, 314f);
        Assert.AreEqual(3, es.Length);
        yield return TeleportAndSettle(new Vector2(320f, 0f));
        var watch = new DeathWatch(es);
        var s = Input(-1f); s.charge = true;
        yield return Hold(3.5f, s, watch.Tick);
        Assert.AreEqual(3, watch.DeadCount, "벽에 몰린 적 3명이 모두 압사해야 한다");
    }

    [UnityTest]
    public IEnumerator Charge_IntoBreakableWall_BreaksItAndLaunchesEnemiesAhead()
    {
        // 5번 필드 부서지는 벽(x 520) 바로 앞에 적 3을 세워 두고 관성 돌진
        var es = EnemiesBetween(525f, 535f);
        Assert.AreEqual(3, es.Length);
        float[] xs = { 514.5f, 516.1f, 517.7f };
        for (int i = 0; i < 3; i++) Place(es[i], new Vector2(xs[i], 0.8f));
        yield return TeleportAndSettle(new Vector2(506f, 0f), 0.5f);
        var wall = FindInScene("F5_Breakable_1");

        bool fellBehind = false;
        var watch = new DeathWatch(es);
        var s = Input(1f); s.charge = true;
        yield return Hold(2.2f, s, () =>
        {
            watch.Tick();
            float px = player.transform.position.x;
            if (es.Any(e => e.Alive && e.transform.position.x < px - 0.2f)) fellBehind = true;
        });
        yield return Hold(1.5f, Input(), watch.Tick);

        Assert.IsFalse(wall.activeSelf, "벽이 부서져야 한다");
        Assert.IsFalse(fellBehind, "적이 플레이어 몸 뒤로 밀려나면 안 된다");
        Assert.AreEqual(0, watch.DeadCount, "관성 돌진은 부서지는 벽 앞에서 압사하지 않고 날린다");
        Assert.IsTrue(es.All(e => e.transform.position.x > 520f), "적은 벽 너머로 밀려 나가야 한다");
    }

    [UnityTest]
    public IEnumerator AxeDash_IntoBreakableWall_CrushesEnemiesWithTheWall()
    {
        // 5번 필드 아래 방: 적 3 → 부서지는 벽(x 576)
        yield return TeleportAndSettle(new Vector2(564f, -3f), 0.6f);
        var es = EnemiesBetween(566f, 576f);
        Assert.AreEqual(3, es.Length);
        var wall = FindInScene("F5_Breakable_Room");
        Vector2 aim = new(585f, player.hand.position.y);
        yield return ThrowUntilStuck(() => aim);
        Assert.AreEqual("F5_Breakable_Room", axe.StuckCollider.name);

        var watch = new DeathWatch(es);
        var q = Input(); q.axeDash = true;
        yield return Tap(q);
        yield return Hold(1.5f, Input(), watch.Tick);

        Assert.IsFalse(wall.activeSelf, "벽이 부서져야 한다");
        Assert.AreEqual(3, watch.DeadCount, "벽에 몰린 적은 벽과 함께 압사해야 한다");
        Assert.Greater(player.transform.position.x, 577f, "벽을 부수고 관성으로 밀려 나가야 한다");
    }
}
