using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>프로토타입 시연용 조작법/상태 표시. F1로 켜고 끈다.</summary>
public class DebugHud : MonoBehaviour
{
    public PlayerController player;
    bool show = true;
    GUIStyle style;

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.f1Key.wasPressedThisFrame) show = !show;
    }

    void OnGUI()
    {
        if (!show || !player) return;
        style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 15, padding = new RectOffset(10, 10, 8, 8) };

        string text =
            "ANATHEMA - Prototype\n" +
            "A/D  이동      Space  점프\n" +
            "Shift(누른 채 이동)  관성 돌진\n" +
            "공중에서 S  내려찍기\n" +
            "J / 좌클릭  공격 (도끼 없으면 방패)\n" +
            "K / 우클릭  도끼 던지기 / 회수  (W 누르면 위로)\n" +
            "E  박힌 도끼로 끌어당기기\n" +
            "R  재시작    F1  도움말 끄기\n\n" +
            $"State: {player.State}   Attack: {player.CurrentAttackName}\n" +
            $"Charge: {player.ChargeLevel:P0}   Axe: {player.axe.State}";

        GUI.Box(new Rect(10, 10, 430, 230), text, style);
    }
}
