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

        // 근접 적의 예고가 끝나 갈 때 우클릭 탭
        float t = 0f;
        while (t < 6f && !player.Shield.ParrySlashReady)
        {
            player.Input.Scripted = new PlayerInput.ScriptedInput { aimPoint = Right, shieldHeld = melee.Any(e => e.telegraph > 0.8f) };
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
}
