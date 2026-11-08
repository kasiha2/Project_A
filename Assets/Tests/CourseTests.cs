using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>7번 종합 교장의 지형이 의도한 기술로 통과되는지 (높이와 거리 확인).</summary>
public class CourseTests : GameplayTestBase
{
    /// <summary>벽 앞에 서서 슈퍼 점프를 가득 모아 뛰고, 최고점 근처에서 dir 쪽으로 움직인다.</summary>
    IEnumerator SuperJumpOver(int dir, float duration = 2f)
    {
        var charge = Input(); charge.jumpHeld = true;
        yield return Hold(1f, charge);
        Assert.AreEqual(PlayerState.SuperJumpCharge, player.State);
        float t = 0f;
        while (t < duration)
        {
            // 올라가는 동안은 벽에 붙어 있고, 최고점(떠 있는 동안)부터 옆으로
            bool nearTop = player.Motor.Hanging || player.Rb.linearVelocity.y < 3f;
            player.Input.Scripted = Input(nearTop ? dir : 0f);
            t += Time.deltaTime;
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator SuperJump_ReachesTheHighBlock()
    {
        // 7-4: 절벽 위(1.8)에서 높은 단(x 762~768, 위 5.8)으로
        yield return TeleportAndSettle(new Vector2(760.8f, 1.8f), 0.5f);
        yield return SuperJumpOver(1);
        Assert.IsTrue(player.Grounded);
        Assert.AreEqual(5.8f, player.transform.position.y, 0.15f, "높은 단 위에 올라서야 한다");
    }

    [UnityTest]
    public IEnumerator SuperJump_CannotClearTheTallWall()
    {
        // 7-6: 높이 5 벽(x 800)은 슈퍼 점프로 못 넘는다 (도끼 관절과 가장자리 잡기로 넘는다)
        yield return TeleportAndSettle(new Vector2(798.5f, -0.8f), 0.5f);
        yield return SuperJumpOver(1);
        Assert.Less(player.transform.position.x, 800f, "높이 5 벽은 넘으면 안 된다");
    }

    [UnityTest]
    public IEnumerator RoomExitWall_ChargeEmbedThenClimb()
    {
        // 7-5: 방(바닥 -3) 끝 벽(x 790, 높이 2.2)에 관성 돌진으로 박혀 꼭대기를 잡고 오른다
        yield return TeleportAndSettle(new Vector2(783f, -3f), 0.4f);
        bool embedded = false;
        var s = Input(1f); s.charge = true;
        yield return Hold(2f, s, () => embedded |= player.State == PlayerState.WallStick);
        Assert.IsTrue(embedded, "방 끝 벽에 박혀야 한다");
        yield return Hold(0.2f, Input());
        var up = Input(); up.up = true;
        yield return Hold(1f, up);
        Assert.AreEqual(-0.8f, player.transform.position.y, 0.15f, "벽 꼭대기로 올라서야 한다");
    }

    [UnityTest]
    public IEnumerator SuperJump_ClearsTheThiefDeadEndWall()
    {
        // 7-9: 높이 3.5 막다른 벽(x 880)은 도둑은 못 넘지만 주인공은 슈퍼 점프로 넘는다
        yield return TeleportAndSettle(new Vector2(878.6f, -0.8f), 0.5f);
        yield return SuperJumpOver(1, 2.5f);
        Assert.Greater(player.transform.position.x, 881f, "슈퍼 점프로 넘어가야 한다");
    }
}
