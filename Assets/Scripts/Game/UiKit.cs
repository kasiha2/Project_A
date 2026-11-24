using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 화면 UI(타이틀, 일시정지, 게임오버, 클리어, 수장 체력)의 공용 글꼴·스타일·메뉴.
/// 그래픽이 나오기 전까지는 IMGUI로 그린다. 해상도가 달라도 같은 비율로 보이게 1080p 기준으로 확대/축소한다.
/// 桜井 #104, #141: 키보드(W/S, ↑/↓, Enter/Space)와 마우스 모두로 고를 수 있고, 처음 항목에서 결정만 눌러도 본편에 들어간다.
/// </summary>
public static class UiKit
{
    public const float RefHeight = 1080f;
    static Font font;
    static GUIStyle title, subtitle, item, itemSelected, body, small, box;

    public static Font Font
    {
        get
        {
            if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 32);
            return font;
        }
    }

    /// <summary>1080p 기준 배율. OnGUI 첫 줄에서 Begin을 부르고 끝에서 End를 부른다.</summary>
    public static float Scale => Screen.height / RefHeight;
    public static float Width => Screen.width / Scale;
    static Matrix4x4 saved;

    public static void Begin()
    {
        saved = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
    }

    public static void End() => GUI.matrix = saved;

    static GUIStyle Make(int size, FontStyle fs, Color c, TextAnchor anchor = TextAnchor.MiddleCenter) => new()
    {
        font = Font, fontSize = size, fontStyle = fs, alignment = anchor, wordWrap = true,
        normal = { textColor = c }, richText = true,
    };

    public static GUIStyle Title => title ??= Make(132, FontStyle.Bold, new Color(0.86f, 0.18f, 0.16f));
    public static GUIStyle Subtitle => subtitle ??= Make(34, FontStyle.Normal, new Color(0.85f, 0.8f, 0.72f));
    public static GUIStyle Item => item ??= Make(40, FontStyle.Normal, new Color(0.7f, 0.68f, 0.64f));
    public static GUIStyle ItemSelected => itemSelected ??= Make(44, FontStyle.Bold, new Color(1f, 0.9f, 0.7f));
    public static GUIStyle Body => body ??= Make(28, FontStyle.Normal, new Color(0.88f, 0.86f, 0.82f), TextAnchor.UpperLeft);
    public static GUIStyle Small => small ??= Make(24, FontStyle.Normal, new Color(0.7f, 0.68f, 0.64f));

    public static GUIStyle Box
    {
        get
        {
            if (box != null) return box;
            box = Make(26, FontStyle.Normal, new Color(0.9f, 0.88f, 0.84f), TextAnchor.UpperLeft);
            box.normal.background = Solid(new Color(0f, 0f, 0f, 0.6f));
            box.padding = new RectOffset(18, 18, 14, 14);
            return box;
        }
    }

    static Texture2D white;
    public static Texture2D White => white ? white : white = Solid(Color.white);

    static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    public static void Fill(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, White);
        GUI.color = old;
    }

    /// <summary>화면 전체를 덮는 어두운 막.</summary>
    public static void Dim(float alpha) => Fill(new Rect(0f, 0f, Width, RefHeight), new Color(0f, 0f, 0f, alpha));

    /// <summary>가운데 정렬 글자.</summary>
    public static void Label(float y, float h, string text, GUIStyle style) => GUI.Label(new Rect(0f, y, Width, h), text, style);

    /// <summary>
    /// 세로 메뉴. selected를 키보드로 옮기고, 결정하면 그 번호를 돌려준다 (아니면 -1).
    /// 마우스를 올리면 선택이 옮겨 가고, 누르면 결정한다.
    /// </summary>
    public static int Menu(string[] items, ref int selected, float top, float lineHeight = 70f)
    {
        int chosen = -1;
        var e = Event.current;
        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode is KeyCode.W or KeyCode.UpArrow) { selected = (selected + items.Length - 1) % items.Length; e.Use(); }
            else if (e.keyCode is KeyCode.S or KeyCode.DownArrow) { selected = (selected + 1) % items.Length; e.Use(); }
            else if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Space) { chosen = selected; e.Use(); }
        }
        for (int i = 0; i < items.Length; i++)
        {
            var r = new Rect(Width * 0.5f - 300f, top + i * lineHeight, 600f, lineHeight);
            if (e.type == EventType.MouseMove && r.Contains(e.mousePosition)) selected = i;
            bool sel = i == selected;
            if (sel) Fill(new Rect(r.x + 120f, r.y + 8f, r.width - 240f, r.height - 16f), new Color(0.55f, 0.08f, 0.08f, 0.45f));
            if (GUI.Button(r, sel ? "<  " + items[i] + "  >" : items[i], sel ? ItemSelected : Item)) { selected = i; chosen = i; }
        }
        return chosen;
    }

    /// <summary>Esc가 이번 프레임에 눌렸다 (새 입력 시스템).</summary>
    public static bool EscapePressed => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
}
