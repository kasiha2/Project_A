using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 시험용 필드 순간이동. 숫자 1~5 = 튜토리얼 필드 (5 = 종합 코스), 0 = 기본 코스.
/// R로 재시작해도 마지막으로 이동한 필드에서 다시 시작한다.
/// </summary>
public class FieldTeleporter : MonoBehaviour
{
    public PlayerController player;
    [Tooltip("0 = 기본 코스, 1~3 = 튜토리얼 필드")]
    public Transform[] spawns;

    static int lastField = -1; // 씬을 다시 불러와도 유지

    void Start()
    {
        if (lastField >= 0) Teleport(lastField);
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame) Teleport(0);
        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Teleport(1);
        if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Teleport(2);
        if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Teleport(3);
        if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) Teleport(4);
        if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) Teleport(5);
    }

    public void Teleport(int index)
    {
        if (!player || spawns == null || index < 0 || index >= spawns.Length || !spawns[index]) return;
        lastField = index;
        player.TeleportTo(spawns[index].position);
        CameraRig.Snap();
    }
}
