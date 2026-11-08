using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>도끼: 조종, 바닥에 박힌 도끼, 관절 사슬과 가장자리 잡기.</summary>
public class AxeTests : GameplayTestBase
{
    [UnityTest]
    public IEnumerator FloorStuckAxe_IgnoresPullAndDash()
    {
        yield return TeleportAndSettle(new Vector2(112f, 0f), 0.5f);
        yield return ThrowUntilStuck(() => new Vector2(115f, -1f));
        Assert.Greater(axe.StuckNormal.y, 0.5f, "바닥에 박혀야 한다");

        var e = Input(); e.pull = true;
        yield return Tap(e);
        yield return Hold(0.4f, Input());
        Assert.AreEqual(PlayerState.Idle, player.State, "바닥 도끼에 E가 반응하면 안 된다");

        var q = Input(); q.axeDash = true;
        yield return Tap(q);
        yield return Hold(0.4f, Input());
        Assert.AreEqual(PlayerState.Idle, player.State, "바닥 도끼에 Q가 반응하면 안 된다");
        Assert.AreEqual(AxeState.Stuck, axe.State);
    }

    [UnityTest]
    public IEnumerator Steering_DoesNotOrbitAFixedCursor()
    {
        yield return TeleportAndSettle(new Vector2(204f, 0f), 0.5f);
        Vector2 cursor = new(207f, 3f);
        float turned = 0f;
        Vector2 prevPos = axe.transform.position, prevDir = Vector2.zero;
        var s = new PlayerInput.ScriptedInput { aimHeld = true, throwHeld = true, aimPoint = cursor };
        yield return Hold(0.9f, s, () =>
        {
            Vector2 pos = axe.transform.position;
            Vector2 d = pos - prevPos;
            if (axe.State == AxeState.Flying && d.sqrMagnitude > 1e-5f)
            {
                if (prevDir != Vector2.zero) turned += Mathf.Abs(Vector2.SignedAngle(prevDir, d));
                prevDir = d;
            }
            prevPos = pos;
        });
        Assert.Less(turned, 90f, "마우스를 지나친 도끼는 직진해야 한다 (빙빙 돌면 수백 도)");
    }

    [UnityTest]
    public IEnumerator AxeDash_ToLedgeJoint_ClimbsOntoUpperFloor()
    {
        // 4번 필드: 2층(x 422~430, 위 5) 옆으로 올렸다가 2층 벽(x 430) 쪽으로 꺾어 박는다 → 관절 = 2층 왼쪽 위 모서리
        yield return TeleportAndSettle(new Vector2(418.5f, 0f), 0.6f);
        yield return ThrowUntilStuck(() =>
            axe.State == AxeState.Flying && axe.transform.position.y > 5.8f ? new Vector2(433f, 6.7f) : new Vector2(421.2f, 9.5f));
        Assert.AreEqual(1, axe.JointCount);

        var q = Input(); q.axeDash = true;
        yield return Tap(q);
        yield return Hold(1.6f, Input());
        Assert.AreEqual(PlayerState.Idle, player.State);
        Assert.AreEqual(5f, player.transform.position.y, 0.1f, "2층 위에 올라서야 한다");
    }

    [UnityTest]
    public IEnumerator AxeDash_ToNonLedgeJoint_KeepsTheNextJoint()
    {
        // 2층 아래에서 던져 아래 모서리(가장자리를 못 잡음) → 위 모서리 순으로 사슬을 감는다
        yield return TeleportAndSettle(new Vector2(424.5f, 0f), 0.6f);
        Vector2 prev = axe.transform.position;
        yield return ThrowUntilStuck(() =>
        {
            Vector2 a = axe.transform.position;
            Vector2 v = a - prev; prev = a;
            if (axe.State != AxeState.Flying || (a.x > 420.8f && a.y < 3.9f)) return new Vector2(420f, 4.5f);
            if (a.y < 5.8f) return new Vector2(420.6f, 12.5f);
            if (v.sqrMagnitude > 1e-6f && Vector2.Angle(v, Vector2.right) > 5f)
                return a + (Vector2)(Quaternion.Euler(0, 0, -60f) * v.normalized) * 3f; // 마우스를 오른쪽으로 쓸어 내린다
            return a + new Vector2(3f, 0f);
        });
        Assert.AreEqual(2, axe.JointCount, "아래 모서리와 위 모서리에 관절이 생겨야 한다");
        Vector2 upper = axe.Joints[1];

        var q = Input(); q.axeDash = true;
        yield return Tap(q);
        yield return Hold(1.6f, Input());
        Assert.AreEqual(1, axe.JointCount, "위 모서리 관절만 남아야 한다");
        Assert.Less((axe.Joints[0] - upper).magnitude, 0.05f, "남은 관절은 원래 위 모서리 자리여야 한다");
    }
}
