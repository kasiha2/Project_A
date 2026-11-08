using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 시험용 필드 이동. 숫자 1~5 = 튜토리얼 필드 (5 = 종합 코스), 6 = 방패 시험장, 7 = 디버프 시험장, 0 = 기본 코스.
/// 숫자 키를 누르면 씬을 다시 불러와 모든 필드를 초기화한 뒤 그 필드에서 시작한다.
/// R로 재시작해도 마지막으로 이동한 필드에서 다시 시작한다.
/// </summary>
public class FieldTeleporter : MonoBehaviour
{
    public PlayerController player;
    [Tooltip("0 = 기본 코스, 1~3 = 튜토리얼 필드")]
    public Transform[] spawns;

    static int lastField = -1; // 씬을 다시 불러와도 유지
    static FieldTeleporter instance;

    void Awake() => instance = this;

    /// <summary>지금 필드를 처음부터 다시 시작한다 (봉인 뒤 등).</summary>
    public static void RestartCurrent()
    {
        if (instance && lastField >= 0) instance.SwitchField(lastField);
        else UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    void Start()
    {
        if (lastField >= 0) Teleport(lastField);
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame) SwitchField(0);
        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SwitchField(1);
        if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SwitchField(2);
        if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SwitchField(3);
        if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) SwitchField(4);
        if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) SwitchField(5);
        if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame) SwitchField(6);
        if (kb.digit7Key.wasPressedThisFrame || kb.numpad7Key.wasPressedThisFrame) SwitchField(7);
    }

    /// <summary>
    /// 숫자 키: 씬을 다시 불러와 모든 필드를 초기화(부서진 벽, 적, 도끼)한 뒤 그 필드에서 시작한다.
    /// (R 재시작과 같은 방식. 시작 위치는 Start에서 lastField로 순간이동)
    /// </summary>
    public void SwitchField(int index)
    {
        if (spawns == null || index < 0 || index >= spawns.Length || !spawns[index]) return;
        lastField = index;
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>초기화 없이 그 필드로 순간이동만 한다 (자동 테스트용).</summary>
    public void Teleport(int index)
    {
        if (!player || spawns == null || index < 0 || index >= spawns.Length || !spawns[index]) return;
        lastField = index;
        player.TeleportTo(spawns[index].position);
        CameraRig.Snap();
    }
}
