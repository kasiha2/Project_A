using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>대방패 (5번 필드: 근접 적 511 / 513, 투사체 적 501(뒤) / 527(앞), 시작 507).</summary>
public class ShieldTests : GameplayTestBase
{
    static readonly Vector2 Right = new(530f, 1f), Left = new(496f, 1f);

    int hits, guarded, parried;

    void Count(EnemyAttack a, DefenseResult r)
    {
        if (r == DefenseResult.Hit) hits++;
        else if (r == DefenseResult.Guarded) guarded++;
        else parried++;
    }

    IEnumerator Begin(Vector2 feet)
    {
        hits = guarded = parried = 0;
        player.Shield.Defended += Count;
        yield return TeleportAndSettle(feet, 0.3f);
    }

    IEnumerator SwitchToHand(Vector2 aim)
    {
        var r = Input(0f, aim); r.shieldSwitch = true;
        yield return Tap(r);
        Assert.IsTrue(player.Shield.Switching, "R을 누르면 전환 동작이 시작되어야 한다");
        yield return Hold(player.Shield.shieldSwitchTime + 0.15f, Input(0f, aim));
        Assert.AreEqual(ShieldPosition.Hand, player.Shield.shieldPosition);
    }

    static PlayerInput.ScriptedInput Guard(float move, Vector2 aim) => new() { move = move, aimPoint = aim, shieldHeld = true };

    [UnityTest]
    public IEnumerator BackShield_BlocksAttacksFromBehind()
    {
        yield return Begin(new Vector2(507f, 0f)); // 오른쪽을 본다: 501의 투사체 적이 뒤
        Assert.AreEqual(ShieldPosition.Back, player.Shield.shieldPosition);
        yield return Hold(4f, Input(0f, Right));
        Assert.Greater(guarded, 0, "뒤에서 온 투사체가 한 번은 와서 막혀야 한다");
        Assert.AreEqual(0, hits, "등 방패가 뒤 공격을 막아야 한다");
    }

    [UnityTest]
    public IEnumerator Guard_BlocksFrontMelee_AndSlowsWalkTo70Percent()
    {
        yield return Begin(new Vector2(509.6f, 0f));
        yield return SwitchToHand(Right);
        player.Shield.Defended -= Count;
        int frontHits = 0, frontGuards = 0;
        System.Action<EnemyAttack, DefenseResult> front = (a, r) =>
        {
            if (a.projectile) return; // 뒤에서 오는 투사체는 손에 든 방패로 못 막는다 (정상)
            if (r == DefenseResult.Hit) frontHits++; else frontGuards++;
        };
        player.Shield.Defended += front;
        yield return Hold(3f, Guard(0f, Right));
        Assert.IsTrue(player.Shield.Guarding);
        Assert.Greater(frontGuards, 0, "근접 공격이 한 번은 와서 막혀야 한다");
        Assert.AreEqual(0, frontHits, "정면 근접 공격은 가드에 막혀야 한다");

        float maxVx = 0f, t = 0f;
        yield return Hold(1.2f, Guard(-1f, Right), () =>
        {
            t += Time.deltaTime;
            if (t > 0.6f) maxVx = Mathf.Max(maxVx, Mathf.Abs(player.GetComponent<Rigidbody2D>().linearVelocity.x));
        });
        Assert.AreEqual(player.Motor.walkSpeed * player.Shield.guardMoveRatio, maxVx, 0.15f, "가드 중 이동은 평소의 70%");
        Assert.AreEqual(1, player.Facing, "뒷걸음질 쳐도 방패는 마우스 쪽을 향한다");
        player.Shield.Defended -= front;
    }

    [UnityTest]
    public IEnumerator MeleeParry_StunsNearbyEnemies_AndParrySlashKillsThem()
    {
        yield return Begin(new Vector2(509.6f, 0f));
        yield return SwitchToHand(Right);
        var melee = EnemiesBetween(510f, 514f);
        Assert.AreEqual(2, melee.Length);

        // 괄호가 노랗게 번쩍이는 것(패링 타이밍)을 보고 0.1초 뒤에 우클릭 (사람이 보고 누르는 시간). 실제 판정은 strikeDelay 뒤라 늦지 않다
        float t = 0f, cueAt = -1f;
        while (t < 6f && !player.Shield.ParrySlashReady)
        {
            bool cue = melee.Any(e => e.GetComponent<EnemyAttacker>().Striking);
            if (cue && cueAt < 0f) cueAt = t;
            if (!cue) cueAt = -1f;
            player.Input.Scripted = new PlayerInput.ScriptedInput { aimPoint = Right, shieldHeld = cueAt >= 0f && t - cueAt >= 0.1f };
            t += Time.deltaTime;
            yield return null;
        }
        Assert.IsTrue(player.Shield.ParrySlashReady, "근접 패링에 성공해야 한다");
        Assert.IsTrue(melee.All(e => e.Stunned), "충격파에 근접 적 2명이 스턴되어야 한다");

        yield return Tap(Input(0f, Right));
        var watch = new DeathWatch(melee);
        var atk = Input(0f, Right); atk.attack = true;
        yield return Tap(atk);
        yield return Hold(0.5f, Input(0f, Right), watch.Tick);
        Assert.AreEqual(2, watch.DeadCount, "패링 베기에 잡몹은 한 방에 죽어야 한다");
    }

    [UnityTest]
    public IEnumerator MeleeParry_WorksWhenEnemyHugsAndAimPointsAway()
    {
        // 2026-12-01 피드백: 바로 앞에 붙은 적의 공격이 패링되지 않았다.
        // 마우스를 반대쪽에 두어 몸이 적을 등지고 있고, 괄호가 번쩍이는 순간 바로 누른다 (가장 이르게 누르는 경우)
        yield return Begin(new Vector2(510.3f, 0f));
        yield return SwitchToHand(Left);
        yield return Hold(0.08f, Input(-1f, Left)); // 왼쪽으로 반 발짝: 오른쪽에 붙은 적을 등진다
        var melee = EnemiesBetween(510f, 514f);
        Assert.AreEqual(-1, player.Facing, "왼쪽을 보고 있어 오른쪽 적을 등진다");

        float t = 0f;
        bool pressed = false;
        while (t < 6f && !player.Shield.ParrySlashReady)
        {
            bool cue = melee.Any(e => e && e.GetComponent<EnemyAttacker>().Striking);
            if (cue) pressed = true;
            player.Input.Scripted = new PlayerInput.ScriptedInput { aimPoint = Left, shieldHeld = cue };
            t += Time.deltaTime;
            yield return null;
        }
        Assert.IsTrue(pressed, "근접 적이 공격해야 한다");
        Assert.IsTrue(player.Shield.ParrySlashReady, "붙은 적의 공격을 번쩍임에 맞춰 누르면 패링되어야 한다");
        Assert.AreEqual(0, hits, "패링했으면 맞지 않아야 한다");
    }

    [UnityTest]
    public IEnumerator ProjectileParry_ReflectsToTheShooter()
    {
        yield return Begin(new Vector2(507f, 0f));
        yield return SwitchToHand(Left);
        var shooter = EnemiesBetween(500.5f, 501.5f).Single();
        int hp0 = shooter.Hp;
        bool tapped = false;
        float t = 0f;
        while (t < 6f && shooter.Alive && shooter.Hp == hp0)
        {
            var pr = Object.FindObjectsByType<Projectile>().FirstOrDefault();
            bool near = !tapped && pr && Mathf.Abs(pr.transform.position.x - player.transform.position.x) < 1.6f;
            if (near) tapped = true;
            player.Input.Scripted = new PlayerInput.ScriptedInput { aimPoint = Left, shieldHeld = near };
            t += Time.deltaTime;
            yield return null;
        }
        Assert.Greater(parried, 0, "투사체를 패링해야 한다");
        Assert.IsTrue(!shooter.Alive || shooter.Hp < hp0, "되돌아간 투사체가 쏜 적을 맞혀야 한다");
    }

    [UnityTest]
    public IEnumerator MeleeStrike_LandsStrikeDelayAfterTheCue()
    {
        // 괄호가 노랗게 번쩍인(패링 타이밍) 뒤 strikeDelay가 지나야 근접 공격이 들어온다
        yield return Begin(new Vector2(509.6f, 0f));
        var attackers = EnemiesBetween(510f, 514f).Select(e => e.GetComponent<EnemyAttacker>()).ToArray();
        Assert.AreEqual(2, attackers.Length);
        float cueAt = -1f, hitAt = -1f;
        System.Action<EnemyAttack, DefenseResult> onDefended = (a, r) => { if (hitAt < 0f && !a.projectile) hitAt = Time.time; };
        player.Shield.Defended += onDefended;
        float t = 0f;
        while (t < 6f && hitAt < 0f)
        {
            if (cueAt < 0f && attackers.Any(a => a.Striking)) cueAt = Time.time;
            player.Input.Scripted = Input(0f, Right);
            t += Time.deltaTime;
            yield return null;
        }
        player.Shield.Defended -= onDefended;
        player.Shield.Defended -= Count;
        Assert.Greater(cueAt, 0f, "패링 타이밍이 와야 한다");
        Assert.Greater(hitAt, 0f, "공격이 들어와야 한다");
        Assert.GreaterOrEqual(hitAt - cueAt, attackers[0].strikeDelay - 0.03f, "판정은 번쩍인 뒤 strikeDelay만큼 늦게 들어간다");
        Assert.IsTrue(attackers.All(a => a.GetComponent<AttackBrace>()), "근접 적에는 공격 예고 괄호가 붙는다");
    }
}
