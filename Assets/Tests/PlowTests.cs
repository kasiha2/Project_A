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
        // 2번 필드: 낮은 벽(x 238) 앞 적 3. 가벽(224) 너머에서 출발
        var es = EnemiesBetween(232f, 238f);
        Assert.AreEqual(3, es.Length);
        yield return TeleportAndSettle(new Vector2(226f, 0f));
        var watch = new DeathWatch(es);
        var s = Input(1f); s.charge = true;
        yield return Hold(3.5f, s, watch.Tick);
        Assert.AreEqual(3, watch.DeadCount, "벽에 몰린 적 3명이 모두 압사해야 한다");
    }

    [UnityTest]
    public IEnumerator Charge_IntoBreakableWall_BreaksItAndLaunchesEnemiesAhead()
    {
        // 2번 필드 가벽(x 224) 바로 앞에 적 3을 세워 두고 관성 돌진
        var es = EnemiesBetween(209f, 217f);
        Assert.AreEqual(3, es.Length);
        float[] xs = { 218.5f, 220.1f, 221.7f };
        for (int i = 0; i < 3; i++) Place(es[i], new Vector2(xs[i], 0.8f));
        yield return TeleportAndSettle(new Vector2(210f, 0f), 0.5f);
        var wall = FindInScene("F2_Barricade");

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
        Assert.IsTrue(es.All(e => e.transform.position.x > 224f), "적은 벽 너머로 밀려 나가야 한다");
    }

    [UnityTest]
    public IEnumerator AxeDash_IntoBreakableWall_CrushesEnemiesWithTheWall()
    {
        // 3번 필드 절벽 위: 적 3 → 가벽(x 339)
        yield return TeleportAndSettle(new Vector2(329f, 1.8f), 0.6f);
        var es = EnemiesBetween(332f, 337f);
        Assert.AreEqual(3, es.Length);
        var wall = FindInScene("F3_Barricade");
        Vector2 aim = new(348f, player.hand.position.y);
        yield return ThrowUntilStuck(() => aim);
        Assert.AreEqual("F3_Barricade", axe.StuckCollider.name);

        var watch = new DeathWatch(es);
        var q = Input(); q.axeDash = true;
        yield return Tap(q);
        yield return Hold(1.5f, Input(), watch.Tick);

        Assert.IsFalse(wall.activeSelf, "벽이 부서져야 한다");
        Assert.AreEqual(3, watch.DeadCount, "벽에 몰린 적은 벽과 함께 압사해야 한다");
        Assert.Greater(player.transform.position.x, 339.6f, "벽을 부수고 관성으로 밀려 나가야 한다");
    }

    [UnityTest]
    public IEnumerator Charge_RightAtBarricade_TooSlow_OnlyCracksIt()
    {
        // 2번 필드 가벽(x 224) 바로 앞에서 돌진: 도움닫기가 없어 속도 7에 못 미치면 가벽은 버틴다
        yield return TeleportAndSettle(new Vector2(222.6f, 0f), 0.4f);
        var wall = FindInScene("F2_Barricade");
        var s = Input(1f); s.charge = true;
        yield return Hold(1.2f, s);
        Assert.IsTrue(wall.activeSelf, "느린 관성 돌진으로는 가벽이 부서지지 않는다");
        Assert.Less(player.transform.position.x, 223.6f, "몸은 가벽 앞에서 멈춘다");
    }

    [UnityTest]
    public IEnumerator ChargedSlam_BreaksBarricade()
    {
        // 붙어 있는 가벽은 차지 내리찍기로 부순다
        yield return TeleportAndSettle(new Vector2(222.6f, 0f), 0.4f);
        var wall = FindInScene("F2_Barricade");
        Vector2 aim = new(230f, 1f);
        var press = Input(0f, aim); press.attack = true; press.attackHeld = true;
        yield return Tap(press);
        var hold = Input(0f, aim); hold.attackHeld = true;
        yield return Hold(1.0f, hold);
        yield return Hold(1.1f, Input(0f, aim));
        Assert.IsFalse(wall.activeSelf, "차지 내리찍기로 가벽이 부서져야 한다");
    }

    [UnityTest]
    public IEnumerator Charge_PilesUpJumbledWithinTwoUnits_AndCarriesAtMostTen()
    {
        // 8번 대응 연습장 평지: 다른 적을 치우고 잡몹 14명을 줄 세워 관성 돌진
        foreach (var e in EnemiesBetween(1000f, 1185f)) e.gameObject.SetActive(false);
        yield return TeleportAndSettle(new Vector2(1004f, 0f), 0.3f);
        var proto = Object.FindObjectsByType<Enemy>().First(e => e.Grade == EnemyGrade.Grunt && e.Alive);
        var grunts = new System.Collections.Generic.List<Enemy>();
        for (int i = 0; i < 14; i++)
        {
            var go = Object.Instantiate(proto.gameObject, new Vector3(1011f + i * 0.7f, 0.5f, 0f), Quaternion.identity);
            if (go.TryGetComponent(out EnemyBrain b)) b.enabled = false;
            if (go.TryGetComponent(out EnemyAttacker a)) a.enabled = false;
            grunts.Add(go.GetComponent<Enemy>());
        }
        yield return Hold(0.3f, Input());

        int maxPile = 0, swaps = 0;
        float maxDepth = 0f, maxAhead = 0f;
        Enemy[] lastOrder = null;
        var s = Input(1f); s.charge = true;
        yield return Hold(3f, s, () =>
        {
            maxPile = Mathf.Max(maxPile, player.Plow.PileCount);
            maxDepth = Mathf.Max(maxDepth, player.Plow.PileDepth);
            float front = player.Col.bounds.max.x;
            var held = player.Plow.Pile.Where(e => e && e.Alive).ToArray();
            if (player.Plow.PileCount >= 3)
            {
                foreach (var e in held) maxAhead = Mathf.Max(maxAhead, e.Col.bounds.max.x - front);
                var order = held.OrderBy(e => e.transform.position.x).ToArray();
                if (lastOrder != null && order.Length == lastOrder.Length && !order.SequenceEqual(lastOrder)) swaps++;
                lastOrder = order;
            }
        });
        yield return Hold(0.5f, Input());

        Assert.AreEqual(10, maxPile, "관성 돌진에 휘말리는 적은 10명까지");
        Assert.LessOrEqual(maxDepth, player.Plow.pileMaxDepth + 0.05f, "더미는 몸 앞 2칸 안에 뭉친다");
        Assert.LessOrEqual(maxAhead, player.Plow.pileMaxDepth + 0.15f, "휘말린 적은 몸 앞 2칸을 넘지 않는다");
        Assert.Greater(swaps, 0, "밀리는 동안 앞뒤가 뒤섞여야 한다");
        Assert.IsTrue(grunts.Any(e => e.transform.position.x < player.transform.position.x), "넘친 적은 머리 위로 튕겨 뒤로 넘어간다");
    }
}
