using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// 2026-12-01 피드백: 스테이지 3 성벽 위에서 던진 도끼가 망루(94~100)와 성벽 윗면의 이음매에 끼어 돌아오지도 박히지도 못했다.
/// 원인은 재현하지 못해(그 자리에서 28방향으로 던져 봐도 정상) 어떤 경우에도 도끼가 돌아오게 하는 안전장치를 시험한다.
/// </summary>
public class AxeTerrainProbeTests : GameplayTestBase
{
    protected override string SceneName => "Stage3";

    static readonly Vector2 Stand = new(88.9f, 1.81f), TowerFace = new(97f, 2.9f);

    IEnumerator ThrowIntoTower()
    {
        yield return TeleportAndSettle(Stand, 0.3f);
        float t = 0f;
        while (t < 1f && player.axe.State != AxeState.Stuck)
        {
            player.Input.Scripted = new PlayerInput.ScriptedInput { aimPoint = TowerFace, aimHeld = true, throwHeld = true };
            t += Time.deltaTime;
            yield return null;
        }
        player.Input.Scripted = Input(0f, TowerFace);
        Assert.AreEqual(AxeState.Stuck, player.axe.State, "망루 옆면에 박혀야 한다");
    }

    IEnumerator WaitHeld(float limit)
    {
        float t = 0f;
        while (t < limit && player.axe.State != AxeState.Held) { t += Time.deltaTime; yield return null; }
    }

    [UnityTest]
    public IEnumerator Axe_BuriedInsideTerrain_ComesBackOnItsOwn()
    {
        yield return ThrowIntoTower();
        player.axe.transform.position = new Vector3(96.4f, 1.79f, 0f); // 피드백에서 도끼가 멈춰 있던 자리 (망루 속)
        yield return WaitHeld(1.5f);
        Assert.AreEqual(AxeState.Held, player.axe.State, "지형 속에 묻힌 도끼는 스스로 돌아와야 한다");
    }

    [UnityTest]
    public IEnumerator Axe_StuckSurfaceDisappears_ComesBackOnItsOwn()
    {
        yield return ThrowIntoTower();
        var surface = player.axe.StuckCollider;
        surface.enabled = false; // 박힌 곳이 부서져 사라진 경우
        yield return WaitHeld(1.5f);
        surface.enabled = true;
        Assert.AreEqual(AxeState.Held, player.axe.State, "박힌 곳이 사라지면 도끼가 돌아와야 한다");
    }
}
