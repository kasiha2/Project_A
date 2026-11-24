using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 시험 필드 이동. 숫자 1~6 = 기술 모음 (1 이동·평타·슈퍼 점프 / 2 관성 돌진 / 3 도끼 기본 / 4 도끼 고급 / 5 방패와 적 / 6 디버프), 7 = 종합 교장, 8 = 대응 연습장, 9 = 방패병.
/// 숫자 키를 누르면 씬을 다시 불러와 모든 필드를 초기화한 뒤 그 필드에서 시작한다.
/// 봉인되면 마지막으로 이동한 필드에서 다시 시작한다 (RestartCurrent).
/// </summary>
public class FieldTeleporter : MonoBehaviour
{
    public PlayerController player;
    [Tooltip("1~9번 필드 시작 지점 (0은 비워 둔다)")]
    public Transform[] spawns;

    static int lastField = -1; // 씬을 다시 불러와도 유지
    static readonly Key[] DigitKeys = { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
    static readonly Key[] NumpadKeys = { Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };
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
        // 1 ~ 9: 시험 필드 (누르면 그 필드를 처음부터)
        for (int i = 1; i < spawns.Length && i < DigitKeys.Length; i++)
            if (kb[DigitKeys[i]].wasPressedThisFrame || kb[NumpadKeys[i]].wasPressedThisFrame) SwitchField(i);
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
