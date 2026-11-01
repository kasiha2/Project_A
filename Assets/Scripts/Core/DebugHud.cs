using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>프로토타입 시연용 조작법/상태 표시. F1로 켜고 끈다.</summary>
public class DebugHud : MonoBehaviour
{
    public PlayerController player;
    // 플레이 중 키 설명 (조작이 바뀌면 여기도 함께 고친다)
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
            "A/D  이동\n" +
            "Space  점프\n" +
            "서서 Space 누르고 있다 떼기  슈퍼 점프\n" +
            "Shift(누른 채 이동)  관성 돌진\n" +
            "공중에서 S  내려찍기 (3칸 이상 높이면 약한 바닥 파괴)\n" +
            (player.useMouseAim
                ? "좌클릭  공격 (마우스 방향, 도끼 없으면 방패)\n" +
                  "Ctrl  조준 모드 (화면이 마우스 쪽으로)\n" +
                  "Ctrl + 좌클릭 누르고 있기  도끼 비행(마우스로 조종), 떼면 회수\n" +
                  "   사슬이 지형 모서리에 걸리면 관절(노란 점)이 생긴다\n" +
                  "   박힌 도끼는 Ctrl + 좌클릭을 다시 눌러 회수 (J/K 키로도 가능)\n"
                : "J / 좌클릭  공격 (도끼 없으면 방패)\n" +
                  "K / 우클릭  누르는 동안 도끼 비행, 떼면 회수 (W: 위로)\n" +
                  "   박힌 도끼는 K를 다시 눌러 회수\n") +
            "E  박힌 도끼 위로 튕겨 올라 발판에 서기 (관절이 있으면 불가)\n" +
            "Q  박힌 도끼로 돌진: 적을 모아 벽에 압사, 도끼 자동 회수\n" +
            "   관절이 있으면 첫 관절까지 날아가고, 위쪽 모서리면 가장자리를 잡고 올라간다\n" +
            "1 / 2 / 3 / 4  튜토리얼 필드 이동,  0  기본 코스\n" +
            "R  재시작(현재 필드)    F1  도움말 끄기\n\n" +
            $"State: {player.State}   Attack: {player.CurrentAttackName}\n" +
            $"Charge: {player.ChargeLevel:P0}   Super Jump: {player.SuperJumpLevel:P0}   Axe: {player.axe.State}";

        // 창이 작으면 상자 전체를 축소해 화면 안에 들어오게 한다 (가로는 화면의 절반, 세로는 화면 높이까지)
        var content = new GUIContent(text);
        Vector2 size = style.CalcSize(content);
        float scale = Mathf.Min(1f, (Screen.width * 0.5f) / size.x, (Screen.height - 20f) / size.y);
        scale = Mathf.Max(0.4f, scale);

        Matrix4x4 old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        GUI.Box(new Rect(10f / scale, 10f / scale, size.x, size.y), content, style);
        GUI.matrix = old;
    }
}
