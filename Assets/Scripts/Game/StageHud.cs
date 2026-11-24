using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 스테이지 화면 안내: 지금 구간의 짧은 안내(FieldGuide)를 왼쪽 위에 보여 주고, F1로 조작법 전체를 펼친다.
/// 처음 보는 기술이 나오는 구간에서만 안내가 뜨도록 구간을 나눈다 (본편 속에서 배우게, 桜井 #011).
/// </summary>
public class StageHud : MonoBehaviour
{
    public PlayerController player;
    public FieldGuide guide;
    bool showControls;

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.f1Key.wasPressedThisFrame) showControls = !showControls;
    }

    void OnGUI()
    {
        var flow = StageFlow.Instance;
        if (!player || (flow && flow.Current != StageFlow.Phase.Playing)) return;
        UiKit.Begin();
        if (showControls)
        {
            GUI.Label(new Rect(24f, 24f, 1300f, 300f), Controls.Text, UiKit.Box);
        }
        else
        {
            string hint = guide ? guide.ShortHintAt(player.transform.position.x) : "";
            if (!string.IsNullOrEmpty(hint)) GUI.Label(new Rect(24f, 24f, 760f, 260f), hint, UiKit.Box);
            GUI.Label(new Rect(24f, UiKit.RefHeight - 56f, 400f, 40f), "F1 조작법   Esc 일시정지", UiKit.Small);
        }
        UiKit.End();
    }
}
