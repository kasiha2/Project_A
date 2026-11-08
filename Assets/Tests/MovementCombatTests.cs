using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>이동과 기본 전투: 슈퍼 점프 + 내려찍기, E 발판 오르기, 관성 돌진 벽 박힘, 평타 콤보, 도끼 회수.</summary>
public class MovementCombatTests : GameplayTestBase
{
    [UnityTest]
    public IEnumerator SuperJumpAndSlam_BreaksWeakFloor()
    {
        // 2번 필드 약한 바닥(x 208~212, 위 0, 3칸 이상 내려찍기)
        var weak = FindInScene("F2_WeakFloor (Slam 3+)");
        yield return TeleportAndSettle(new Vector2(210f, 0f), 0.5f);

        var charge = Input(); charge.jumpHeld = true;
        yield return Hold(1.0f, charge);                       // 서서 점프 키를 누르고 있으면 힘을 모은다
        Assert.AreEqual(PlayerState.SuperJumpCharge, player.State);
        float startY = player.transform.position.y;
        yield return Hold(0.1f, Input());                       // 떼면 뛴다
        float t = 0f, apex = player.transform.position.y;
        while (t < 2f && player.Rb.linearVelocity.y > -0.5f)
        {
            apex = Mathf.Max(apex, player.transform.position.y);
            t += Time.deltaTime;
            player.Input.Scripted = Input();
            yield return null;
        }
        Assert.Greater(apex - startY, 3f, "슈퍼 점프는 3칸 넘게 뛰어야 한다");

        var slam = Input(); slam.slam = true;
        yield return Tap(slam);
        yield return Hold(1f, Input());
        Assert.IsFalse(weak.activeSelf, "3칸 이상에서 내려찍으면 약한 바닥이 부서져야 한다");
    }

    [UnityTest]
    public IEnumerator Pull_E_LandsOnAxePlatform()
    {
        // 5번 필드 4구간: 구덩이 건너편 절벽(x 556, 위 1.8)에 도끼를 박고 E
        yield return TeleportAndSettle(new Vector2(547f, 0f), 0.5f);
        float handY = player.hand.position.y;
        yield return ThrowUntilStuck(() => new Vector2(565f, handY));
        Assert.IsTrue(axe.IsStuckInWall, "절벽 옆면에 박혀야 한다");

        var e = Input(); e.pull = true;
        yield return Tap(e);
        Assert.AreEqual(PlayerState.Pull, player.State);
        yield return Hold(1.5f, Input());
        Assert.AreEqual(PlayerState.Idle, player.State);
        Assert.IsTrue(player.Grounded, "도끼 발판 위에 서야 한다");
        Assert.Greater(player.transform.position.y, 0.8f, "구덩이에 떨어지지 않고 발판 높이에 있어야 한다");
        Assert.Less(Mathf.Abs(player.transform.position.x - axe.transform.position.x), 1.2f, "발판 위 (벽을 넘어가지 않음)");
    }

    [UnityTest]
    public IEnumerator Charge_IntoSolidWall_EmbedsThenExits()
    {
        // 1번 필드: 왼쪽 부서지지 않는 벽(x 100)
        yield return TeleportAndSettle(new Vector2(112f, 0f), 0.4f);
        bool embedded = false;
        var s = Input(-1f); s.charge = true;
        yield return Hold(3f, s, () => embedded |= player.State == PlayerState.WallStick);
        Assert.IsTrue(embedded, "빠르게 부딪히면 벽에 박혀야 한다");
        Assert.AreEqual(PlayerState.WallStick, player.State, "누르고 있던 방향키로는 바로 빠지지 않는다");

        yield return Hold(0.2f, Input());       // 한 번 떼고
        yield return Hold(0.6f, Input(1f));     // 반대 방향으로 빠져나온다
        Assert.AreNotEqual(PlayerState.WallStick, player.State);
        Assert.AreNotEqual(PlayerState.WallExit, player.State);
        Assert.Greater(player.Col.bounds.min.x, 100f - 0.01f, "벽 밖으로 나와야 한다");
    }

    [UnityTest]
    public IEnumerator MeleeCombo_ChainsThreeHits()
    {
        // 3번 필드 오른쪽 적(328) 앞에서 좌클릭 세 번
        yield return TeleportAndSettle(new Vector2(326.6f, 0f), 0.4f);
        var target = EnemiesBetween(327f, 329f)[0];
        int hp0 = target.Hp;
        var watch = new DeathWatch(new[] { target });
        Vector2 aim = new(335f, 1f);
        bool sawThird = false;
        for (int i = 0; i < 3; i++)
        {
            var atk = Input(0f, aim); atk.attack = true;
            yield return Tap(atk);
            yield return Hold(0.3f, Input(0f, aim), () => { sawThird |= player.Melee.CurrentAttackName == "Axe 3"; watch.Tick(); });
        }
        yield return Hold(0.8f, Input(0f, aim), () => { sawThird |= player.Melee.CurrentAttackName == "Axe 3"; watch.Tick(); });
        Assert.IsTrue(sawThird, "입력 버퍼로 3타까지 이어져야 한다");
        Assert.IsTrue(watch.DeadCount > 0 || target.Hp < hp0, "평타가 적을 맞혀야 한다");
        Assert.AreEqual(PlayerState.Idle, player.State);
    }

    [UnityTest]
    public IEnumerator AxeThrow_ReleaseReturnsToHand()
    {
        yield return TeleportAndSettle(new Vector2(320f, 0f), 0.4f);
        var hold = new PlayerInput.ScriptedInput { aimHeld = true, throwHeld = true, aimPoint = new Vector2(330f, 1.05f) };
        yield return Hold(0.35f, hold);
        Assert.AreEqual(AxeState.Flying, axe.State);
        yield return Hold(0.1f, Input());
        Assert.AreEqual(AxeState.Returning, axe.State, "던지기 키를 떼면 돌아온다");
        yield return Hold(1f, Input());
        Assert.AreEqual(AxeState.Held, axe.State);
    }
}
