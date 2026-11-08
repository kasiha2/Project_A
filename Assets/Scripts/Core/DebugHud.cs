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

    /// <summary>5번 종합 코스: 지금 구간에서 써 볼 기능 힌트 (구간 경계는 PrototypeSceneBuilder.BuildField5와 같다).</summary>
    static string Field5Hint(float x)
    {
        if (x < 499f || x > 632f) return "";
        string hint =
            x < 518f ? "1/7 시작: 왼쪽 적들에게 평타(마우스 방향), 또는 Shift 관성 돌진으로 왼쪽 벽에 몰아 압사" :
            x < 545f ? "2/7 관성 돌진으로 부서지는 벽을 뚫고, 활주로의 적을 휘말려 밀기. 끝까지 밀면 압사, 중간에 끊으면 30도로 날아감" :
            x < 548f ? "3/7 높은 벽(슈퍼 점프로 못 넘음): Ctrl+좌클릭으로 도끼를 벽 너머로 조종해 박기 → 관절 → Q로 가장자리 잡고 오르기" :
            x < 556f ? "4/7 구덩이: 건너편 절벽에 도끼를 박고 E로 튕겨 올라 발판 → 점프로 절벽 위" :
            x < 577f ? "5/7 약한 바닥: 슈퍼 점프(서서 Space 길게) 후 S로 내려찍기 → 아래 방. 오른쪽 부서지는 벽에 도끼를 박고 Q 돌진" :
            x < 595f ? "6/7 2층: 도끼를 2층 왼쪽 모서리 옆으로 올렸다 꺾어 2층 적 맞히기 / 2층 벽에 박고 Q로 가장자리 잡기" :
                       "7/7 아레나: 모든 기술 자유롭게. 끝 벽에 관성 돌진/Q로 박히기, 적을 벽에 몰아 압사";
        // 도움말 상자가 너무 넓어지지 않게 문장마다 줄을 바꾼다
        return "\n\n[종합 코스] " + hint.Replace(". ", ".\n   ").Replace(", 또는", "\n   또는");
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
                  "   박힌 도끼는 Ctrl + 좌클릭을 다시 눌러 회수 (J/K 키로도 가능)\n" +
                  "R  방패 등 ↔ 손 (전환 중 무방비, 패링만 반응)\n" +
                  "우클릭  방패를 손에 들었을 때: 짧게 패링 / 누르고 있으면 가드\n" +
                  "   등에 메면 도끼 양손(데미지 1.5배) + 뒤 공격 자동 방어\n"
                : "J / 좌클릭  공격 (도끼 없으면 방패)\n" +
                  "K / 우클릭  누르는 동안 도끼 비행, 떼면 회수 (W: 위로)\n" +
                  "   박힌 도끼는 K를 다시 눌러 회수\n") +
            "E  박힌 도끼 위로 튕겨 올라 발판에 서기 (관절이 있으면 불가)\n" +
            "Q  박힌 도끼로 돌진: 적을 모아 벽에 압사, 도끼 자동 회수\n" +
            "   관절이 있으면 첫 관절까지 날아가고, 위쪽 모서리면 가장자리를 잡고 올라간다\n" +
            "벽에 박혔을 때: 꼭대기가 손에 닿으면 벽 쪽 키 / W / Space로 올라가기, 반대 키로 빠져나오기\n" +
            "1 ~ 4  튜토리얼 필드,  5  종합 코스,  6  방패 시험장,  0  기본 코스 (누르면 그 필드를 처음부터)\n" +
            "F1  도움말 끄기\n\n" +
            $"State: {player.State}   Attack: {player.CurrentAttackName}\n" +
            $"Shield: {(player.ShieldSwitching ? "전환 중" : player.shieldPosition == ShieldPosition.Back ? "등" : "손")}" +
            $"{(player.ParryActive ? "  [패링]" : player.Guarding ? "  [가드]" : "")}{(player.ParrySlashReady ? "  패링 베기 준비" : "")}   피격: {player.HitsTaken}\n" +
            $"Charge: {player.ChargeLevel:P0}   Super Jump: {player.SuperJumpLevel:P0}   Axe: {player.axe.State}" +
            Field5Hint(player.transform.position.x);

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
