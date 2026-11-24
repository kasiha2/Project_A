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

    [UnityTest]
    public IEnumerator ResponseField_FlatAndOneEnemyAtATime()
    {
        // 8번 대응 연습장: 시작부터 끝 벽(x 1185)까지 막는 것이 없는 평지, 적은 앞 적의 사거리보다 넓은 간격으로 한 마리씩
        yield return TeleportAndSettle(new Vector2(1004f, 0f), 0.3f);
        int ground = LayerMask.GetMask("Ground");
        var hit = Physics2D.Raycast(new Vector2(1001f, 0.4f), Vector2.right, 200f, ground);
        Assert.IsTrue(hit.collider, "오른쪽 끝 벽이 있어야 한다");
        Assert.AreEqual(1185f, hit.point.x, 0.1f, "끝 벽 전까지 턱이나 벽이 없어야 한다");
        for (float x = 1000.5f; x < 1185f; x += 1f)
        {
            var down = Physics2D.Raycast(new Vector2(x, 1f), Vector2.down, 3f, ground);
            Assert.IsTrue(down.collider, $"x {x}: 바닥이 끊기면 안 된다 (구덩이 없음)");
            Assert.AreEqual(0f, down.point.y, 0.05f, $"x {x}: 바닥 높이가 0이어야 한다 (턱 없음)");
        }

        var xs = new System.Collections.Generic.List<float>();
        foreach (var a in Object.FindObjectsByType<EnemyAttacker>())
        {
            float x = a.transform.position.x;
            if (x > 1000f && x < 1185f) xs.Add(x);
        }
        xs.Sort();
        Assert.AreEqual(7, xs.Count, "원거리 1 + 디버프 엘리트 5 + 도둑 1");
        for (int i = 1; i < xs.Count; i++)
            Assert.GreaterOrEqual(xs[i] - xs[i - 1], 20f, "적 사이 간격은 원거리 사거리(14)보다 넉넉해야 한다");
    }
}
