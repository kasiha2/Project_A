using UnityEngine;

/// <summary>
/// 키 변경 화면 (타이틀의 조작법 → 키 변경, 일시정지 → 키 변경). IMGUI 패널이라 부르는 쪽이 Tick과 Draw를 부른다.
/// 행동을 고르고 결정하면 "새 키를 누르세요": 다음에 누른 키나 마우스 버튼이 그 행동의 키가 된다 (Esc는 취소).
/// 겹친 키는 막지 않고 노랗게 경고만 한다. 맨 아래에 기본값으로 / 돌아가기.
/// </summary>
public class KeyBindingMenu
{
    int selected;
    bool capturing;
    int captureFrame;
    float scroll;

    /// <summary>열려 있는가. 돌아가기를 고르면 false가 된다.</summary>
    public bool Open { get; private set; }

    public void Show()
    {
        Open = true;
        capturing = false;
        selected = 0;
    }

    int Count => KeyBindings.All.Length + 2; // + 기본값으로, 돌아가기

    /// <summary>매 프레임 (Update). 키를 기다리는 중이면 새 키를 받는다.</summary>
    public void Tick()
    {
        if (!Open) return;
        if (capturing)
        {
            if (UiKit.EscapePressed) { capturing = false; return; }
            if (Time.frameCount > captureFrame && KeyBindings.TryCapture(out var b))
            {
                KeyBindings.Set(KeyBindings.All[selected], b);
                capturing = false;
            }
            return;
        }
        if (UiKit.EscapePressed) Open = false;
    }

    /// <summary>OnGUI 안에서 (UiKit.Begin 뒤).</summary>
    static GUIStyle leftStyle, leftSel;
    // 왼쪽 정렬, 줄 가운데 높이 (글자가 줄과 창 밖으로 벗어나지 않게)
    static GUIStyle LeftStyle => leftStyle ??= new GUIStyle(UiKit.Small) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
    static GUIStyle LeftSel => leftSel ??= new GUIStyle(UiKit.Body) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };

    public void Draw()
    {
        if (!Open) return;
        float w = UiKit.Width;
        UiKit.Dim(0.75f);
        UiKit.Panel(new Rect(w * 0.5f - 600f, 166f, 1200f, 806f), 0f);
        UiKit.Header(80f, 80f, "키 변경", UiKit.ItemSelected);

        var e = Event.current;
        if (!capturing && e.type == EventType.KeyDown)
        {
            if (e.keyCode is KeyCode.W or KeyCode.UpArrow) { selected = (selected + Count - 1) % Count; e.Use(); }
            else if (e.keyCode is KeyCode.S or KeyCode.DownArrow) { selected = (selected + 1) % Count; e.Use(); }
            else if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) { Choose(selected); e.Use(); }
        }

        const float top = 194f, line = 44f;
        int visible = 17; // 17줄 = 194 ~ 942, 창(166 ~ 972) 안
        float first = Mathf.Clamp(selected - visible / 2, 0, Mathf.Max(0, Count - visible));
        scroll = Mathf.Lerp(scroll, first, 0.3f);
        int start = Mathf.FloorToInt(scroll);
        for (int i = start; i < Mathf.Min(Count, start + visible + 1); i++)
        {
            float y = top + (i - scroll) * line;
            if (y < top - 4f || y > top + (visible - 1) * line + 4f) continue; // 창 밖으로 나가는 줄은 그리지 않는다
            var r = new Rect(w * 0.5f - 560f, y, 1120f, line);
            if (e.type == EventType.MouseMove && r.Contains(e.mousePosition) && !capturing) selected = i;
            bool sel = i == selected;
            if (sel) UiKit.Highlight(new Rect(r.x, r.y + 1f, r.width, r.height - 2f));
            if (capturing && sel) UiKit.Frame(new Rect(r.x + 588f, r.y + 1f, 500f, r.height - 2f), "key_wait");

            string left, right = "";
            if (i < KeyBindings.All.Length)
            {
                var a = KeyBindings.All[i];
                left = KeyBindings.Name(a);
                right = capturing && sel ? "새 키를 누르세요 (Esc 취소)" : KeyBindings.Label(a);
                var c = KeyBindings.Conflict(a);
                if (c.HasValue && !(capturing && sel)) right += "   (겹침: " + KeyBindings.Name(c.Value) + ")";
            }
            else left = i == KeyBindings.All.Length ? "기본값으로" : "돌아가기";

            var style = sel ? LeftSel : LeftStyle;
            GUI.Label(new Rect(r.x + 36f, r.y, 540f, line), left, style);
            var old = GUI.color;
            if (right.Contains("겹침")) GUI.color = new Color(1f, 0.85f, 0.35f);
            GUI.Label(new Rect(r.x + 600f, r.y, 500f, line), right, style);
            GUI.color = old;
            if (!capturing && GUI.Button(r, GUIContent.none, GUIStyle.none)) { selected = i; Choose(i); }
        }
        UiKit.Label(UiKit.RefHeight - 70f, 40f, "Enter / 클릭  바꾸기     Esc  돌아가기     방향키 이동과 ↓ 내려찍기는 늘 함께 쓸 수 있다", UiKit.Small);
    }

    void Choose(int i)
    {
        if (i < KeyBindings.All.Length)
        {
            capturing = true;
            captureFrame = Time.frameCount; // 결정한 키/클릭이 곧바로 새 키로 잡히지 않게
        }
        else if (i == KeyBindings.All.Length) KeyBindings.ResetDefaults();
        else Open = false;
    }
}
