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
            var panel = Art("panel");
            if (panel)
            {
                // 쇠판 창 (글자 상자 크기에 맞춰 늘어난다)
                box.normal.background = panel;
                box.border = Border("panel");
                box.padding = new RectOffset(34, 34, 28, 28);
            }
            else
            {
                box.normal.background = Solid(new Color(0f, 0f, 0f, 0.6f));
                box.padding = new RectOffset(18, 18, 14, 14);
            }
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

    // ---------- 그림 UI (Resources/UI, Tools/sprite_pipeline.py ui) ----------
    // 그림 1픽셀 = 1080p 기준 3픽셀로 늘려 둔 텍스처를 GUIStyle.border로 9-slice 해서 그린다. 그림이 없으면 예전 사각형.

    static readonly System.Collections.Generic.Dictionary<string, GUIStyle> frames = new();
    static readonly System.Collections.Generic.Dictionary<string, Texture2D> textures = new();

    /// <summary>UI 그림 (없으면 null).</summary>
    public static Texture2D Art(string name)
    {
        if (!textures.TryGetValue(name, out var t))
        {
            t = Resources.Load<Texture2D>("UI/" + name);
            if (t) t.filterMode = FilterMode.Point;
            textures[name] = t;
        }
        return t;
    }

    /// <summary>9-slice 테두리 (텍스처 픽셀, 3의 배수 = 그림 픽셀 단위).</summary>
    static RectOffset Border(string name) => name switch
    {
        "button" or "button_sel" => new RectOffset(24, 24, 24, 24),
        "panel" => new RectOffset(30, 30, 30, 30),
        "dialog" => new RectOffset(27, 27, 27, 27),
        "header" => new RectOffset(21, 21, 12, 12),
        "track" => new RectOffset(15, 15, 12, 12),
        "boss_frame" => new RectOffset(18, 18, 15, 15),
        "key" => new RectOffset(24, 24, 24, 24),
        "key_wait" => new RectOffset(33, 33, 33, 33),
        "fill" or "boss_fill" => new RectOffset(3, 3, 3, 3),
        _ => new RectOffset(0, 0, 0, 0),
    };

    static GUIStyle FrameStyle(string name)
    {
        if (frames.TryGetValue(name, out var st)) return st;
        var tex = Art(name);
        st = tex ? new GUIStyle { normal = { background = tex }, border = Border(name) } : null;
        frames[name] = st;
        return st;
    }

    /// <summary>
    /// 그림 틀을 r에 맞춰 늘려 그린다. r이 테두리보다 낮으면 틀 전체를 줄여서(테두리도 같이) 그린다.
    /// 그림이 없으면 false (부르는 쪽에서 예전 방식으로).
    /// </summary>
    public static bool Frame(Rect r, string name, Color? tint = null)
    {
        var st = FrameStyle(name);
        if (st == null) return false;
        if (Event.current.type != EventType.Repaint) return true;
        var b = st.border;
        float s = Mathf.Min(1f, r.height / Mathf.Max(1f, b.vertical + 6f), r.width / Mathf.Max(1f, b.horizontal + 6f));
        var oldM = GUI.matrix;
        var oldC = GUI.color;
        if (tint.HasValue) GUI.color = tint.Value;
        if (s < 1f)
        {
            GUIUtility.ScaleAroundPivot(new Vector2(s, s), r.position);
            r = new Rect(r.x, r.y, r.width / s, r.height / s);
        }
        st.Draw(r, false, false, false, false);
        GUI.matrix = oldM;
        GUI.color = oldC;
        return true;
    }

    /// <summary>그림을 원래 크기 × scale로, center를 가운데로 그린다. flip이면 좌우 반전.</summary>
    public static bool Icon(Vector2 center, string name, float scale = 1f, bool flip = false)
    {
        var tex = Art(name);
        if (!tex) return false;
        if (Event.current.type != EventType.Repaint) return true;
        float w = tex.width * scale, h = tex.height * scale;
        GUI.DrawTextureWithTexCoords(new Rect(center.x - w * 0.5f, center.y - h * 0.5f, w, h), tex,
            flip ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f));
        return true;
    }

    /// <summary>창 바탕 (그림이 없으면 반투명 검정).</summary>
    public static void Panel(Rect r, float fallbackAlpha = 0.72f)
    {
        if (!Frame(r, "panel")) Fill(r, new Color(0f, 0f, 0f, fallbackAlpha));
    }

    /// <summary>선택된 줄 표시 (그림이 없으면 붉은 띠).</summary>
    public static void Highlight(Rect r)
    {
        if (!Frame(r, "button_sel")) Fill(r, new Color(0.55f, 0.08f, 0.08f, 0.45f));
    }

    /// <summary>창 제목: 판 위에 글자.</summary>
    public static void Header(float y, float h, string text, GUIStyle style)
    {
        float tw = style.CalcSize(new GUIContent(text)).x + 120f;
        Frame(new Rect(Width * 0.5f - tw * 0.5f, y, tw, h), "header");
        Label(y, h, text, style);
    }

    /// <summary>막대 (수장 체력 등): 틀과 채움. ratio 0~1.</summary>
    public static void Bar(Rect r, float ratio, Color fill, string frame = "boss_frame", string fillArt = "boss_fill")
    {
        if (Frame(r, frame))
        {
            float padX = Mathf.Round(r.height * 0.36f), padY = Mathf.Round(r.height * 0.3f);
            var inner = new Rect(r.x + padX, r.y + padY, (r.width - padX * 2f) * Mathf.Clamp01(ratio), r.height - padY * 2f);
            if (inner.width > 1f && !Frame(inner, fillArt, fill)) Fill(inner, fill);
            return;
        }
        Fill(r, new Color(0f, 0f, 0f, 0.7f));
        Fill(new Rect(r.x + 2f, r.y + 2f, (r.width - 4f) * Mathf.Clamp01(ratio), r.height - 4f), fill);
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
        int chosen = -1, before = selected;
        var e = Event.current;
        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode is KeyCode.W or KeyCode.UpArrow) { selected = (selected + items.Length - 1) % items.Length; e.Use(); }
            else if (e.keyCode is KeyCode.S or KeyCode.DownArrow) { selected = (selected + 1) % items.Length; e.Use(); }
            else if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Space) { chosen = selected; e.Use(); }
        }
        bool art = Art("button");
        // 가장 긴 항목에 맞춰 폭을 넓힌다 (선택 표시 포함, 화면 폭 안에서)
        float w = art ? 440f : 600f;
        foreach (var it in items) w = Mathf.Max(w, ItemSelected.CalcSize(new GUIContent("<  " + it + "  >")).x + (art ? 170f : 60f));
        w = Mathf.Min(w, Width - 40f);
        for (int i = 0; i < items.Length; i++)
        {
            var r = new Rect(Width * 0.5f - w * 0.5f, top + i * lineHeight, w, lineHeight);
            if (e.type == EventType.MouseMove && r.Contains(e.mousePosition)) selected = i;
            bool sel = i == selected;
            if (art)
            {
                // 쇠판 버튼. 고른 것은 붉게 빛나고 양옆에 도끼
                var plate = new Rect(r.x, r.y + 4f, r.width, r.height - 8f);
                Frame(plate, sel ? "button_sel" : "button");
                if (sel)
                {
                    float tw = ItemSelected.CalcSize(new GUIContent(items[i])).x;
                    float cy = r.center.y, gap = tw * 0.5f + 44f;
                    Icon(new Vector2(r.center.x - gap, cy), "cursor", 0.75f, true);
                    Icon(new Vector2(r.center.x + gap, cy), "cursor", 0.75f);
                }
                if (GUI.Button(r, items[i], sel ? ItemSelected : Item)) { selected = i; chosen = i; }
                continue;
            }
            if (sel)
            {
                float tw = ItemSelected.CalcSize(new GUIContent("<  " + items[i] + "  >")).x;
                Fill(new Rect(Width * 0.5f - tw * 0.5f, r.y + 8f, tw, r.height - 16f), new Color(0.55f, 0.08f, 0.08f, 0.45f));
            }
            if (GUI.Button(r, sel ? "<  " + items[i] + "  >" : items[i], sel ? ItemSelected : Item)) { selected = i; chosen = i; }
        }
        if (chosen >= 0) Sfx.Play("ui_select", 0.6f, 1f, 0f);
        else if (selected != before) Sfx.Play("ui_move", 0.5f, 1f, 0f);
        return chosen;
    }

    /// <summary>Esc가 이번 프레임에 눌렸다 (새 입력 시스템).</summary>
    public static bool EscapePressed => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
}
