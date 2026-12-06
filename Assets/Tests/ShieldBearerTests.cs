using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// 차지 공격(평타 홀드 → 내리찍기)과 방패병 (9번 필드: 방패병 1216 / 잡몹 1228~1230 / 벽 앞 방패병 1238 / 끝 벽 1250).
/// </summary>
public class ShieldBearerTests : GameplayTestBase
{
    /// <summary>스스로 움직이거나 공격하지 않게 하고, 왼쪽(주인공 쪽)을 보게 한다.</summary>
    static void Freeze(Enemy e, int facing = -1)
    {
        if (e.TryGetComponent(out EnemyBrain b)) b.enabled = false;
        if (e.TryGetComponent(out EnemyAttacker a)) a.enabled = false;
        e.FacingX = facing;
    }

    static PlayerInput.ScriptedInput Press(Vector2 aim, bool hold)
    {
        var s = Input(0f, aim); s.attack = true; s.attackHeld = hold;
        return s;
    }

    static PlayerInput.ScriptedInput Holding(Vector2 aim)
    {
        var s = Input(0f, aim); s.attackHeld = true;
        return s;
    }

    Enemy Bearer(float x0, float x1) => EnemiesBetween(x0, x1).First(e => e.Shield);

    /// <summary>평타 키를 누르고 있다가(hold초) 떼고, 차지 공격이 나왔는지 지켜본다.</summary>
    IEnumerator HoldAndRelease(Vector2 aim, float hold, System.Action<bool> sawCharged)
    {
        yield return Tap(Press(aim, true));
        bool charging = false, charged = false;
        yield return Hold(hold, Holding(aim), () => charging |= player.Melee.Charging);
        Assert.IsTrue(charging, "누르고 있으면 차지로 넘어가야 한다");
        yield return Hold(1.1f, Input(0f, aim), () => charged |= player.Melee.IsChargedSlam); // 차지 공격 전체 0.68초 + 히트스톱
        sawCharged(charged);
    }

    [UnityTest]
    public IEnumerator ChargedSlam_FromIdle_HitsHarderThanTap()
    {
        // 1번 필드 허수아비(107) 앞: 서서 누르고 있다가 떼면 차지 공격
        yield return TeleportAndSettle(new Vector2(105.3f, 0f), 0.4f);
        var dummy = EnemiesBetween(106f, 108f)[0];
        int hp0 = dummy.Hp;
        Vector2 aim = new(115f, 1f);
        bool charged = false;
        yield return HoldAndRelease(aim, 1.0f, c => charged = c);
        Assert.IsTrue(charged, "떼면 차지 공격(내리찍기)이 나가야 한다");
        Assert.GreaterOrEqual(hp0 - dummy.Hp, 4, "가득 모은 차지 공격은 보통 평타(1)보다 훨씬 세다");
        Assert.AreEqual(PlayerState.Idle, player.State);
    }

    [UnityTest]
    public IEnumerator ChargedSlam_FromThirdHit()
    {
        // 1·2타는 짧게 누르고, 3타에서 누르고 있다가 떼면 같은 차지 공격
        yield return TeleportAndSettle(new Vector2(105.3f, 0f), 0.4f);
        Vector2 aim = new(115f, 1f);
        bool sawHorizontal = false;
        for (int i = 0; i < 2; i++)
        {
            yield return Tap(Press(aim, false));
            yield return Hold(0.3f, Input(0f, aim), () => sawHorizontal |= player.Melee.Style == AttackStyle.Horizontal && player.State == PlayerState.Attack);
        }
        Assert.IsTrue(sawHorizontal, "1·2타는 가로 베기");
        bool charged = false;
        yield return HoldAndRelease(aim, 0.9f, c => charged = c);
        Assert.IsTrue(charged, "3타에서 누르고 있다가 떼면 차지 공격");
    }

    [UnityTest]
    public IEnumerator ShieldBearer_FrontShieldBlocksNormalHits()
    {
        yield return TeleportAndSettle(new Vector2(1214.4f, 0f), 0.3f);
        var bearer = Bearer(1210f, 1222f);
        Freeze(bearer);
        int hp0 = bearer.Hp;
        Vector2 aim = new(1225f, 1f);
        for (int i = 0; i < 3; i++)
        {
            yield return Tap(Press(aim, false));
            yield return Hold(0.35f, Input(0f, aim));
        }
        yield return Hold(0.8f, Input(0f, aim));
        Assert.AreEqual(hp0, bearer.Hp, "정면 방패가 평타를 막아야 한다");
        Assert.IsTrue(bearer.Shield.Intact);
    }

    [UnityTest]
    public IEnumerator ShieldBearer_ChargedSlamSplitsTheShield()
    {
        yield return TeleportAndSettle(new Vector2(1214.4f, 0f), 0.3f);
        var bearer = Bearer(1210f, 1222f);
        Freeze(bearer);
        int hp0 = bearer.Hp;
        bool charged = false;
        yield return HoldAndRelease(new Vector2(1225f, 1f), 1.0f, c => charged = c);
        Assert.IsTrue(charged);
        Assert.IsFalse(bearer.Shield.Intact, "차지 공격이 방패를 반으로 갈라야 한다");
        Assert.Less(bearer.Hp, hp0, "방패를 가른 공격은 본체에도 들어간다");
    }

    [UnityTest]
    public IEnumerator ShieldBearer_ResistsInertialCharge_PushedWithoutDamage_ChargeSlowsToAStop()
    {
        // 정면에서 관성 돌진: 방패병은 데미지 없이 밀려가고, 돌진은 점점 느려져 멈춘다. 주인공은 튕겨 나지 않는다
        yield return TeleportAndSettle(new Vector2(1203f, 0f), 0.3f);
        var bearer = Bearer(1210f, 1222f);
        Freeze(bearer);
        float bx = bearer.transform.position.x;
        int hp0 = bearer.Hp;
        float topSpeed = 0f, speedAtContact = -1f;
        bool pushing = false, stoppedWhileHolding = false, bouncedBack = false;
        var s = Input(1f); s.charge = true;
        // 최고 속도(12)에서 부딪히면 멈추기까지 약 1.4초
        yield return Hold(5f, s, () =>
        {
            float vx = player.Rb.linearVelocity.x;
            if (vx < -0.1f) bouncedBack = true;
            if (player.State == PlayerState.Charge) topSpeed = Mathf.Max(topSpeed, vx);
            if (!pushing && player.Plow.Resisting) { pushing = true; speedAtContact = vx; }
            if (pushing && player.State != PlayerState.Charge) stoppedWhileHolding = true;
        });
        Assert.IsTrue(pushing, "방패병에 부딪혀 밀고 가야 한다");
        Assert.Greater(bearer.transform.position.x - bx, 1f, "방패병이 관성 돌진에 밀려나야 한다");
        Assert.AreEqual(hp0, bearer.Hp, "데미지는 없어야 한다");
        Assert.IsTrue(bearer.Shield.Intact);
        Assert.IsFalse(bearer.Motor.Flying, "날아가지 않아야 한다");
        Assert.IsTrue(stoppedWhileHolding, "밀다 보면 속도가 줄어 돌진이 멈춰야 한다 (키를 누르고 있어도)");
        Assert.IsFalse(bouncedBack, "주인공은 뒤로 튕겨 나지 않아야 한다");
        Assert.Less(player.transform.position.x, bearer.transform.position.x);
    }

    [UnityTest]
    public IEnumerator ShieldBearer_CancelledChargeDoesNotLaunchIt()
    {
        // 밀다가 돌진을 중간에 그만둬도 방패병은 날아가지 않는다
        yield return TeleportAndSettle(new Vector2(1203f, 0f), 0.3f);
        var bearer = Bearer(1210f, 1222f);
        Freeze(bearer);
        var s = Input(1f); s.charge = true;
        bool pushing = false;
        float t = 0f;
        while (t < 3f && !pushing)
        {
            player.Input.Scripted = s;
            pushing = player.Plow.Resisting;
            t += Time.deltaTime;
            yield return null;
        }
        Assert.IsTrue(pushing);
        yield return Hold(0.15f, s);
        bool flew = false;
        yield return Hold(1f, Input(), () => flew |= bearer.Motor.Flying); // 손을 뗀다
        Assert.IsFalse(flew, "돌진을 취소해도 방패병은 날아가지 않는다");
    }

    [UnityTest]
    public IEnumerator ShieldBearer_ImpactShockwavePushesGruntsAway()
    {
        // 잡몹 셋(1228~1230)을 밀고 가다 벽 앞 방패병(1238)에 부딪히면 충격파로 잡몹이 밀려난다 (날리거나 압사하지 않는다)
        yield return TeleportAndSettle(new Vector2(1218f, 0f), 0.3f);
        var grunts = EnemiesBetween(1225f, 1233f).Where(e => e.Grade == EnemyGrade.Grunt).ToArray();
        Assert.AreEqual(3, grunts.Length);
        foreach (var g in grunts) Freeze(g);
        var bearer = Bearer(1235f, 1245f);
        Freeze(bearer);
        int hp0 = bearer.Hp;
        bool impact = false;
        var s = Input(1f); s.charge = true;
        yield return Hold(2.5f, s, () => impact |= player.Plow.Resisting);
        Assert.IsTrue(impact, "방패병에 부딪혀야 한다");
        yield return Hold(0.5f, Input());
        Assert.IsTrue(grunts.All(g => g.Alive), "충격파에 밀려날 뿐 죽지 않는다");
        Assert.IsTrue(grunts.All(g => !g.Motor.Flying), "돌진이 끝나도 날려지지 않는다 (휘말린 적에서 빠졌다)");
        Assert.AreEqual(hp0, bearer.Hp);
    }

    [UnityTest]
    public IEnumerator ShieldBearer_AxeDashSplitsTheShield()
    {
        // 벽 앞 방패병(1238): 잡몹은 치우고, 끝 벽(1250)에 도끼를 박고 Q로 들이받는다
        foreach (var g in EnemiesBetween(1225f, 1233f)) { Freeze(g); Place(g, new Vector2(1205f, 0.5f)); }
        yield return TeleportAndSettle(new Vector2(1235f, 0f), 0.3f); // 끝 벽까지 사슬 길이(16) 안
        var bearer = Bearer(1235f, 1245f);
        Freeze(bearer);
        // 도끼를 끝 벽에 박는 동안은 방패병을 길에서 치워 둔다 (정면 방패에 맞으면 방패에 박힌다)
        Place(bearer, new Vector2(1228f, 0.73f));
        float handY = player.hand.position.y;
        yield return ThrowUntilStuck(() => new Vector2(1252f, handY));
        Assert.IsTrue(axe.IsStuckInWall, "도끼가 끝 벽에 박혀야 한다");
        Place(bearer, new Vector2(1240f, 0.73f));
        bearer.FacingX = -1;
        yield return Hold(0.1f, Input());
        var watch = new DeathWatch(new[] { bearer });
        var q = Input(); q.axeDash = true;
        yield return Tap(q);
        yield return Hold(1.0f, Input(), watch.Tick);
        Assert.IsFalse(bearer.Shield.Intact, "Q 도끼 돌진이 방패째 들이받아 갈라야 한다");
        Assert.AreEqual(1, watch.DeadCount, "벽에 박힌 도끼로 Q: 방패병째 벽에 압사");
    }

    [UnityTest]
    public IEnumerator ThrownAxe_SticksInFrontShield_TethersTheBearer_RecallWithF()
    {
        // 혼자 선 방패병(1216): 정면으로 던진 도끼는 방패에 박힌다. 방패병은 사슬에 묶여 주인공을 등지지 못하고 사슬 길이 밖으로 못 간다
        yield return TeleportAndSettle(new Vector2(1208f, 0f), 0.3f);
        var bearer = Bearer(1210f, 1222f);
        Freeze(bearer);
        int hp0 = bearer.Hp;
        float handY = player.hand.position.y;
        yield return ThrowUntilStuck(() => new Vector2(1225f, handY));
        Assert.IsTrue(axe.StuckInShield, "정면에서 던진 도끼는 방패에 박힌다");
        Assert.AreEqual(bearer, axe.StuckEnemy);
        Assert.AreEqual(hp0, bearer.Hp, "방패에 박혔을 뿐 데미지는 없다");

        float t = 0f;
        while (t < 5f)
        {
            bearer.Motor.Walk(4f); // 주인공에게서 달아나려 한다
            player.Input.Scripted = Input();
            t += Time.deltaTime;
            yield return null;
        }
        Assert.IsTrue(axe.StuckInShield, "사슬 길이 안에서는 도끼가 빠지지 않는다");
        Assert.LessOrEqual(axe.PathLength, axe.MaxChainLength * 1.03f, "사슬 길이 밖으로 도망가지 못한다");
        Assert.Greater(bearer.transform.position.x, 1217f, "사슬 길이 안에서는 움직인다");
        Assert.AreEqual(-1, bearer.FacingX, "주인공을 등지지 못한다");

        var f = Input(); f.recall = true;
        yield return Tap(f);
        yield return Hold(1.2f, Input());
        Assert.AreEqual(AxeState.Held, axe.State, "F 한 번으로 도끼가 돌아온다");
        Assert.IsFalse(bearer.FacingLocked, "도끼가 빠지면 사슬도 풀린다");
    }

    [UnityTest]
    public IEnumerator AxeDash_IntoAxedShield_CrushesEnemiesBetween_BreaksShield_BearerSurvivesWithHalf()
    {
        // 방패에 박힌 도끼로 Q: 사이의 적은 방패를 가벽 삼아 압사, 방패는 부서지고 방패병은 최대 체력의 절반을 잃고 산다
        yield return TeleportAndSettle(new Vector2(1207f, 0f), 0.3f);
        var bearer = Bearer(1210f, 1222f);
        Freeze(bearer);
        int maxHp = bearer.Health.maxHp;
        float handY = player.hand.position.y;
        yield return ThrowUntilStuck(() => new Vector2(1225f, handY));
        Assert.IsTrue(axe.StuckInShield);

        var grunts = EnemiesBetween(1225f, 1233f).Take(2).ToArray();
        Assert.AreEqual(2, grunts.Length);
        for (int i = 0; i < grunts.Length; i++) { Freeze(grunts[i]); Place(grunts[i], new Vector2(1210f + i * 1.2f, 0.5f)); }
        yield return Hold(0.1f, Input());
        var watch = new DeathWatch(grunts);
        var q = Input(); q.axeDash = true;
        yield return Tap(q);
        yield return Hold(1.2f, Input(), watch.Tick);

        Assert.AreEqual(2, watch.DeadCount, "사이의 적은 방패를 가벽 삼아 압사한다");
        Assert.IsTrue(bearer.Alive, "방패병은 살아남는다");
        Assert.IsFalse(bearer.Shield.Intact, "방패는 부서진다");
        Assert.AreEqual(maxHp - Mathf.CeilToInt(maxHp * 0.5f), bearer.Hp, "최대 체력의 절반을 잃는다");
        Assert.AreEqual(AxeState.Held, axe.State, "도끼는 손으로 돌아온다");
        Assert.Less(player.transform.position.x, bearer.transform.position.x, "주인공은 방패 앞에서 멈춘다");
    }

}
