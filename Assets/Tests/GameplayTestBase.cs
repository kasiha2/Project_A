using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// 프로토타입 씬을 불러와 자동 입력(PlayerController.scripted)으로 기능을 시험하는 테스트의 바탕.
/// 테스트마다 씬을 새로 불러오므로 부서진 벽, 적, 도끼가 모두 초기화된다.
/// </summary>
public abstract class GameplayTestBase
{
    protected PlayerController player;
    protected Axe axe;

    /// <summary>불러올 씬 (스테이지 테스트는 Stage1).</summary>
    protected virtual string SceneName => "Prototype";

    [UnitySetUp]
    public IEnumerator LoadScene()
    {
        SceneManager.LoadScene(SceneName);
        yield return null;
        yield return null;
        player = Object.FindAnyObjectByType<PlayerController>();
        axe = Object.FindAnyObjectByType<Axe>();
        Assert.IsNotNull(player, "Prototype 씬에 Player가 없다 (Anathema > Build Prototype Scene)");
        Assert.IsNotNull(axe);
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (player) player.Input.Scripted = null;
        yield return null;
    }

    // ── 입력 ──

    protected static PlayerInput.ScriptedInput Input(float move = 0f, Vector2 aim = default) => new() { move = move, aimPoint = aim };

    /// <summary>입력을 t초 동안 유지한다. 매 프레임 modify로 바꿀 수 있다.</summary>
    protected IEnumerator Hold(float t, PlayerInput.ScriptedInput s, System.Action onFrame = null)
    {
        float e = 0f;
        while (e < t)
        {
            player.Input.Scripted = s;
            onFrame?.Invoke();
            e += Time.deltaTime;
            yield return null;
        }
    }

    /// <summary>
    /// 한 번 누르는 버튼(공격, E, Q, R 등): 한 프레임 넣어 Update가 읽게 하고,
    /// 행동은 FixedUpdate에서 시작되므로 물리 스텝이 한 번 지날 때까지 기다린다.
    /// </summary>
    protected IEnumerator Tap(PlayerInput.ScriptedInput s)
    {
        player.Input.Scripted = s;
        yield return null;
        yield return new WaitForFixedUpdate();
    }

    /// <summary>조준 모드 + 던지기를 누른 채 도끼가 박힐 때까지 (aimAt이 매 프레임 조준 지점을 정한다).</summary>
    protected IEnumerator ThrowUntilStuck(System.Func<Vector2> aimAt, float timeout = 3f)
    {
        float t = 0f;
        while (axe.State != AxeState.Stuck && t < timeout)
        {
            player.Input.Scripted = new PlayerInput.ScriptedInput { aimHeld = true, throwHeld = true, aimPoint = aimAt() };
            t += Time.deltaTime;
            yield return null;
        }
        player.Input.Scripted = Input();
        yield return null;
        Assert.AreEqual(AxeState.Stuck, axe.State, "도끼가 박히지 않았다");
    }

    // ── 장면 ──

    protected IEnumerator TeleportAndSettle(Vector2 feet, float settle = 0.4f)
    {
        player.TeleportTo(feet);
        yield return Hold(settle, Input());
    }

    protected static Enemy[] EnemiesBetween(float x0, float x1) =>
        Object.FindObjectsByType<Enemy>()
            .Where(e => e.transform.position.x > x0 && e.transform.position.x < x1)
            .OrderBy(e => e.transform.position.x).ToArray();

    protected static void Place(Enemy e, Vector2 center)
    {
        e.transform.position = center;
        e.GetComponent<Rigidbody2D>().position = center;
    }

    protected static GameObject FindInScene(string name) =>
        Resources.FindObjectsOfTypeAll<GameObject>().First(g => g.name == name && g.scene.IsValid());

    /// <summary>적이 한 번이라도 죽었는지 지켜본다 (죽은 적은 잠시 뒤 다시 나타나므로).</summary>
    protected sealed class DeathWatch
    {
        readonly Enemy[] enemies;
        readonly bool[] died;
        public DeathWatch(Enemy[] es) { enemies = es; died = new bool[es.Length]; }
        public void Tick() { for (int i = 0; i < enemies.Length; i++) if (!enemies[i].Alive) died[i] = true; }
        public int DeadCount => died.Count(d => d);
    }
}
