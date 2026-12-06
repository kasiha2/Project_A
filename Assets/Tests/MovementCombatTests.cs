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
        // 1번 필드 약한 바닥(x 122~126, 위 0, 3칸 이상 내려찍기)
        var weak = FindInScene("F1_WeakFloor (Slam 3+)");
        yield return TeleportAndSettle(new Vector2(124f, 0f), 0.5f);

        var charge = Input(); charge.jumpHeld = true;
        yield return Hold(1.0f, charge);                       // 서서 점프 키를 누르고 있으면 힘을 모은다
        Assert.AreEqual(PlayerState.SuperJumpCharge, player.State);
        float startY = player.transform.position.y;
        yield return Hold(0.1f, Input());                       // 떼면 뛴다
        float t = 0f, apex = player.transform.position.y, hangTime = 0f;
        while (t < 2f && player.Rb.linearVelocity.y > -0.5f)
        {
            apex = Mathf.Max(apex, player.transform.position.y);
            if (player.Motor.Hanging) hangTime += Time.deltaTime;
            t += Time.deltaTime;
            player.Input.Scripted = Input();
            yield return null;
        }
        Assert.Greater(apex - startY, 4.2f, "가득 모은 슈퍼 점프는 약 4.5칸");
        Assert.Greater(hangTime, 0.2f, "가득 모으면 최고점에서 잠깐 떠 있어야 한다 (내려찍기 최대 타이밍)");

        var slam = Input(); slam.slam = true;
        yield return Tap(slam);
        yield return Hold(1f, Input());
        Assert.IsFalse(weak.activeSelf, "3칸 이상에서 내려찍으면 약한 바닥이 부서져야 한다");
    }

    [UnityTest]
    public IEnumerator Pull_E_LandsOnAxePlatform()
    {
        // 3번 필드: 구덩이 건너편 절벽(x 326, 위 1.8)에 도끼를 박고 E
        yield return TeleportAndSettle(new Vector2(317f, 0f), 0.5f);
        float handY = player.hand.position.y;
        yield return ThrowUntilStuck(() => new Vector2(335f, handY));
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
        // 1번 필드: 높은 단(x 118, 높이 3.5: 꼭대기가 손에 닿지 않아 오를 수 없다)
        yield return TeleportAndSettle(new Vector2(110f, 0f), 0.4f);
        bool embedded = false;
        var s = Input(1f); s.charge = true;
        yield return Hold(3f, s, () => embedded |= player.State == PlayerState.WallStick);
        Assert.IsTrue(embedded, "빠르게 부딪히면 벽에 박혀야 한다");
        Assert.AreEqual(PlayerState.WallStick, player.State, "누르고 있던 방향키로는 바로 빠지지 않는다");

        yield return Hold(0.2f, Input());       // 한 번 떼고
        yield return Hold(0.6f, Input(-1f));    // 반대 방향으로 빠져나온다
        Assert.AreNotEqual(PlayerState.WallStick, player.State);
        Assert.AreNotEqual(PlayerState.WallExit, player.State);
        Assert.Less(player.Col.bounds.max.x, 118f + 0.01f, "벽 밖으로 나와야 한다");
    }

    [UnityTest]
    public IEnumerator MeleeCombo_ChainsThreeHits()
    {
        // 1번 필드 허수아비(107) 앞에서 좌클릭 세 번
        yield return TeleportAndSettle(new Vector2(105.3f, 0f), 0.4f);
        var target = EnemiesBetween(106f, 108f)[0];
        int hp0 = target.Hp;
        var watch = new DeathWatch(new[] { target });
        Vector2 aim = new(115f, 1f);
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
    public IEnumerator MeleeCombo_AllThreeHitsLand()
    {
        // 1·2타에 적이 너무 멀리 밀려 3타가 안 닿던 버그: 세 번 모두 맞아야 한다
        yield return TeleportAndSettle(new Vector2(105.3f, 0f), 0.4f);
        var target = EnemiesBetween(106f, 108f)[0];
        int hits = 0;
        target.Hit += _ => hits++;
        Vector2 aim = new(115f, 1f);
        for (int i = 0; i < 3; i++)
        {
            var atk = Input(0f, aim); atk.attack = true;
            yield return Tap(atk);
            yield return Hold(0.3f, Input(0f, aim));
        }
        yield return Hold(0.8f, Input(0f, aim));
        Assert.AreEqual(3, hits, "평타 3타가 모두 적에게 닿아야 한다");
    }

    [UnityTest]
    public IEnumerator Slam_OntoEnemy_DoesNotGetStuck()
    {
        // 발밑에 적이 있으면 땅에 닿지 못해 내려찍기 상태로 갇히던 버그:
        // 적 위에서 충격파가 터지고, 발밑 적은 옆으로 밀려나 땅에 내려서야 한다
        yield return TeleportAndSettle(new Vector2(105.3f, 0f), 0.3f);
        var target = EnemiesBetween(106f, 108f)[0];
        int hits = 0;
        target.Hit += _ => hits++;
        player.TeleportTo(new Vector2(107f, 4f));
        yield return Hold(0.1f, Input());
        var slam = Input(); slam.slam = true;
        yield return Tap(slam);
        Assert.AreEqual(PlayerState.Slam, player.State);
        yield return Hold(1.0f, Input());
        Assert.AreNotEqual(PlayerState.Slam, player.State, "내려찍기가 끝나야 한다");
        Assert.IsTrue(player.Grounded, "적을 밀어내고 땅에 내려서야 한다");
        Assert.GreaterOrEqual(hits, 1, "발밑 적이 충격파에 맞아야 한다");
    }

    [UnityTest]
    public IEnumerator Slam_OntoImmovableEnemy_DoesNotGetStuck()
    {
        // 2026-11-30 다시 갇힘: 발밑 적이 비켜나지 못하면(벽, 다른 적, 덜 밀리는 적) 적 위에 얹힌 채 내려찍기가 끝나지 않았다.
        // 발밑 적을 못 움직이게 묶어도 내려찍기는 곧 끝나야 한다
        yield return TeleportAndSettle(new Vector2(105.3f, 0f), 0.3f);
        var target = EnemiesBetween(106f, 108f)[0];
        var body = target.GetComponent<Rigidbody2D>();
        body.constraints = RigidbodyConstraints2D.FreezeAll;
        player.TeleportTo(new Vector2(target.transform.position.x, 4f));
        yield return Hold(0.1f, Input());
        var slam = Input(); slam.slam = true;
        yield return Tap(slam);
        Assert.AreEqual(PlayerState.Slam, player.State);
        yield return Hold(1.0f, Input());
        Assert.AreNotEqual(PlayerState.Slam, player.State, "발밑 적이 꼼짝하지 않아도 내려찍기는 끝나야 한다");
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
    }

    [UnityTest]
    public IEnumerator AxeThrow_ReleaseReturnsToHand()
    {
        yield return TeleportAndSettle(new Vector2(204f, 0f), 0.4f);
        var hold = new PlayerInput.ScriptedInput { aimHeld = true, throwHeld = true, aimPoint = new Vector2(214f, 1.05f) };
        yield return Hold(0.35f, hold);
        Assert.AreEqual(AxeState.Flying, axe.State);
        yield return Hold(0.1f, Input());
        Assert.AreEqual(AxeState.Returning, axe.State, "던지기 키를 떼면 돌아온다");
        yield return Hold(1f, Input());
        Assert.AreEqual(AxeState.Held, axe.State);
    }

    [UnityTest]
    public IEnumerator KeyBindings_RebindPersistsAndResets()
    {
        // 키 변경: 바꾼 키는 저장되고, 기본값으로 되돌릴 수 있다. 겹친 키는 막지 않고 알려 준다
        yield return null;
        KeyBindings.ResetDefaults();
        Assert.AreEqual("F", KeyBindings.Label(GameAction.Recall), "회수 기본 키는 F");
        KeyBindings.Set(GameAction.Recall, KeyBindings.Get(GameAction.UseItem)); // G
        Assert.AreEqual("G", KeyBindings.Label(GameAction.Recall));
        Assert.AreEqual(GameAction.UseItem, KeyBindings.Conflict(GameAction.Recall), "같은 키를 쓰는 행동을 알려 준다");
        Assert.AreEqual("k:G", PlayerPrefs.GetString("Anathema.Key.Recall"), "바꾼 키는 저장된다");
        KeyBindings.Set(GameAction.Shield, KeyBindings.Binding.Mouse(3));
        Assert.AreEqual("마우스 뒤로", KeyBindings.Label(GameAction.Shield), "마우스 버튼으로도 바꿀 수 있다");
        KeyBindings.ResetDefaults();
        Assert.AreEqual("F", KeyBindings.Label(GameAction.Recall));
        Assert.AreEqual("우클릭", KeyBindings.Label(GameAction.Shield));
        Assert.IsFalse(KeyBindings.Conflict(GameAction.Recall).HasValue);
    }
}
