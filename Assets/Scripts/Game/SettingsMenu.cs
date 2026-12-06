using UnityEngine;

/// <summary>
/// 설정 화면 (타이틀 → 설정, 일시정지 → 설정). IMGUI 패널이라 부르는 쪽이 Tick과 Draw를 부른다 (KeyBindingMenu와 같다).
/// 줄마다 왼쪽에 이름, 오른쪽에 값. W/S·↑/↓로 줄을 고르고 A/D·←/→로 값을 바꾼다.
/// 마우스: 줄 위에 올리면 고르고, 값의 왼쪽 절반을 누르면 줄이고 오른쪽 절반을 누르면 늘린다.
/// 바꾼 값은 바로 저장·적용된다 (GameSettings). 키 설정은 KeyBindingMenu를 연다.
/// </summary>
public class SettingsMenu
{
    enum Row { Fullscreen, Resolution, VSync, Master, Music, Sfx, Shake, Guide, Keys, Defaults, Back }
    static readonly Row[] Rows = (Row[])System.Enum.GetValues(typeof(Row));
    static readonly string[] Group = { "화면", "", "", "소리", "", "", "게임", "", "", "", "" };

    int selected;
    readonly KeyBindingMenu keys = new();
    static GUIStyle rowStyle, selStyle;
    // 줄 글자는 왼쪽 정렬, 세로 가운데 (이름과 값이 줄마다 같은 자리에 오게)
    static GUIStyle RowStyle => rowStyle ??= new GUIStyle(UiKit.Small) { alignment = TextAnchor.MiddleLeft, fontSize = 28 };
    static GUIStyle SelStyle => selStyle ??= new GUIStyle(UiKit.Body) { alignment = TextAnchor.MiddleLeft, fontSize = 30, fontStyle = FontStyle.Bold };

    public bool Open { get; private set; }

    public void Show()
    {
        Open = true;
        selected = 0;
    }

    /// <summary>매 프레임 (Update).</summary>
    public void Tick()
    {
        if (!Open) return;
        if (keys.Open) { keys.Tick(); return; }
        if (UiKit.EscapePressed) Open = false;
    }

    /// <summary>OnGUI 안에서 (UiKit.Begin 뒤).</summary>
    public void Draw()
    {
        if (!Open) return;
        if (keys.Open) { keys.Draw(); return; }
        float w = UiKit.Width;
        UiKit.Dim(0.78f);
        UiKit.Panel(new Rect(w * 0.5f - 770f, 160f, 1540f, 830f), 0f);
        UiKit.Header(70f, 80f, "설정", UiKit.ItemSelected);

        var e = Event.current;
        int n = Rows.Length;
        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode is KeyCode.W or KeyCode.UpArrow) { selected = (selected + n - 1) % n; e.Use(); }
            else if (e.keyCode is KeyCode.S or KeyCode.DownArrow) { selected = (selected + 1) % n; e.Use(); }
            else if (e.keyCode is KeyCode.A or KeyCode.LeftArrow) { Change(Rows[selected], -1); e.Use(); }
            else if (e.keyCode is KeyCode.D or KeyCode.RightArrow) { Change(Rows[selected], +1); e.Use(); }
            else if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Space) { Choose(Rows[selected]); e.Use(); }
        }

        const float top = 190f, line = 62f;
        float gap = 0f;
        for (int i = 0; i < n; i++)
        {
            var row = Rows[i];
            if (i > 0 && !string.IsNullOrEmpty(Group[i])) gap += 26f; // 묶음 사이를 띄운다
            if (row == Row.Keys) gap += 26f;
            float y = top + i * line + gap;
            var r = new Rect(w * 0.5f - 560f, y, 1120f, line);
            if (e.type == EventType.MouseMove && r.Contains(e.mousePosition)) selected = i;
            bool sel = i == selected;
            if (sel) UiKit.Highlight(new Rect(r.x, r.y + 2f, r.width, r.height - 4f));
            if (!string.IsNullOrEmpty(Group[i]))
                GUI.Label(new Rect(r.x - 170f, y, 150f, line), Group[i], RowStyle);

            var style = sel ? SelStyle : RowStyle;
            GUI.Label(new Rect(r.x + 28f, y, 460f, line), Name(row), style);
            string v = Value(row);
            if (!string.IsNullOrEmpty(v))
                GUI.Label(new Rect(r.x + 520f, y, 580f, line), sel && Adjustable(row) ? "<   " + v + "   >" : v, style);

            // 마우스: 값의 왼쪽 절반은 줄이기, 오른쪽 절반은 늘리기, 값이 없는 줄은 결정
            if (GUI.Button(r, GUIContent.none, GUIStyle.none))
            {
                selected = i;
                if (Adjustable(row)) Change(row, e.mousePosition.x < r.x + 520f + 290f ? -1 : +1);
                else Choose(row);
            }
        }
        UiKit.Label(UiKit.RefHeight - 70f, 40f, "←/→  값 바꾸기     Enter / 클릭  고르기     Esc  돌아가기", UiKit.Small);
    }

    static string Name(Row r) => r switch
    {
        Row.Fullscreen => "화면 모드",
        Row.Resolution => "해상도",
        Row.VSync => "수직 동기화",
        Row.Master => "전체 음량",
        Row.Music => "음악",
        Row.Sfx => "효과음",
        Row.Shake => "화면 흔들림",
        Row.Guide => "구간 안내 표시",
        Row.Keys => "키 설정",
        Row.Defaults => "기본값으로",
        _ => "돌아가기",
    };

    static bool Adjustable(Row r) => r <= Row.Guide;

    static string Value(Row r) => r switch
    {
        Row.Fullscreen => GameSettings.Fullscreen ? "전체 화면" : "창 모드",
        Row.Resolution => GameSettings.ResolutionLabel(GameSettings.ResolutionIndex),
        Row.VSync => GameSettings.VSync ? "켬" : "끔",
        Row.Master => Bar(GameSettings.MasterVolume),
        Row.Music => Bar(GameSettings.MusicVolume),
        Row.Sfx => Bar(GameSettings.SfxVolume),
        Row.Shake => GameSettings.ShakeScale <= 0f ? "끔" : Mathf.RoundToInt(GameSettings.ShakeScale * 100f) + "%",
        Row.Guide => GameSettings.ShowGuide ? "켬" : "끔",
        _ => "",
    };

    /// <summary>음량 막대: ■■■■□□□□□□ 40</summary>
    static string Bar(float v)
    {
        int k = Mathf.RoundToInt(v * 10f);
        return new string('■', k) + new string('□', 10 - k) + "  " + k * 10;
    }

    static void Change(Row r, int d)
    {
        switch (r)
        {
            case Row.Fullscreen: GameSettings.SetFullscreen(!GameSettings.Fullscreen); break;
            case Row.Resolution:
            {
                int count = GameSettings.Resolutions.Length;
                if (count == 0) break;
                int i = GameSettings.ResolutionIndex < 0 ? count - 1 : GameSettings.ResolutionIndex;
                GameSettings.SetResolution((i + d + count) % count);
                break;
            }
            case Row.VSync: GameSettings.SetVSync(!GameSettings.VSync); break;
            case Row.Master: GameSettings.SetMaster(GameSettings.MasterVolume + d * 0.1f); break;
            case Row.Music: GameSettings.SetMusic(GameSettings.MusicVolume + d * 0.1f); break;
            case Row.Sfx: GameSettings.SetSfx(GameSettings.SfxVolume + d * 0.1f); break;
            case Row.Shake: GameSettings.SetShake(GameSettings.ShakeScale + d * 0.25f); break;
            case Row.Guide: GameSettings.SetGuide(!GameSettings.ShowGuide); break;
        }
    }

    void Choose(Row r)
    {
        switch (r)
        {
            case Row.Keys: keys.Show(); break;
            case Row.Defaults: GameSettings.ResetDefaults(); break;
            case Row.Back: Open = false; break;
            default: Change(r, +1); break;
        }
    }
}
