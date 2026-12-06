using UnityEngine;

/// <summary>
/// 타이틀 화면 (메인 메뉴). 설명 없이 제목과 메뉴만 보여 준다 (게임 시작 시 아무 설명도 하지 않는다).
/// 배경: 숲 배경 두 층이 천천히 흘러가고(시차), 땅 위에 주인공이 서 있고, 재가 떠오른다.
/// 메뉴: 이어하기(기록이 있을 때) / 새 게임 / 시험 필드 / 설정 / 조작법 / 제작진 / 종료.
/// 처음 항목에서 결정만 눌러도 바로 본편에 들어간다 (桜井 #141). 새 게임은 이어하기 기록이 있으면 한 번 묻는다.
/// </summary>
public class TitleScreen : MonoBehaviour
{
    enum Screen { Main, Controls, Credits, ConfirmNew }
    enum Item { Continue, NewGame, Practice, Settings, Controls, Credits, Quit }

    Screen screen;
    int selected;
    readonly SettingsMenu settings = new();
    float t;

    Item[] items;
    string[] labels;

    // 배경 그림 (없으면 단색)
    Texture2D far, mid, ground;
    Rect farUv, midUv, groundUv;
    Sprite hero;

    struct Ember { public float x, y, speed, size, phase; }
    Ember[] embers;

    const string Version = "시연판 0.9";

    void Start()
    {
        Time.timeScale = 1f;
        embers = new Ember[50];
        for (int i = 0; i < embers.Length; i++) embers[i] = NewEmber(Random.Range(0f, UiKit.RefHeight));
        var theme = Resources.Load<StageTheme>("StageThemes/Forest");
        if (theme)
        {
            far = Tex(theme.bgFar, out farUv);
            mid = Tex(theme.bgMid, out midUv);
            ground = Tex(theme.groundTop, out groundUv);
        }
        var set = HeroSprites.Load();
        if (set) hero = set.Get(HeroPose.Idle).sprite;
        BuildMenu();
    }

    static Texture2D Tex(Sprite s, out Rect uv)
    {
        uv = default;
        if (!s) return null;
        var tex = s.texture;
        tex.wrapMode = TextureWrapMode.Repeat; // 가로로 끝없이 흘려보낸다
        var r = s.textureRect;
        uv = new Rect(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height);
        return tex;
    }

    void BuildMenu()
    {
        var list = new System.Collections.Generic.List<Item>();
        if (SaveGame.Exists) list.Add(Item.Continue);
        list.AddRange(new[] { Item.NewGame, Item.Practice, Item.Settings, Item.Controls, Item.Credits, Item.Quit });
        items = list.ToArray();
        labels = new string[items.Length];
        for (int i = 0; i < items.Length; i++)
            labels[i] = items[i] switch
            {
                Item.Continue => "이어하기",
                Item.NewGame => "새 게임",
                Item.Practice => "시험 필드",
                Item.Settings => "설정",
                Item.Controls => "조작법",
                Item.Credits => "제작진",
                _ => "종료",
            };
        selected = 0;
    }

    static Ember NewEmber(float y) => new()
    {
        x = Random.Range(0f, 1f), y = y, speed = Random.Range(25f, 70f), size = Random.Range(3f, 7f), phase = Random.Range(0f, 6.28f),
    };

    void Update()
    {
        t += Time.unscaledDeltaTime;
        for (int i = 0; i < embers.Length; i++)
        {
            embers[i].y -= embers[i].speed * Time.unscaledDeltaTime;
            if (embers[i].y < -10f) embers[i] = NewEmber(UiKit.RefHeight + 10f);
        }
        if (settings.Open) { settings.Tick(); return; }
        if (screen != Screen.Main && UiKit.EscapePressed) Back();
    }

    void Back()
    {
        var from = screen;
        screen = Screen.Main;
        selected = System.Array.IndexOf(items, from switch
        {
            Screen.Controls => Item.Controls,
            Screen.Credits => Item.Credits,
            _ => Item.NewGame,
        });
        if (selected < 0) selected = 0;
    }

    void OnGUI()
    {
        UiKit.Begin();
        float w = UiKit.Width, h = UiKit.RefHeight;
        DrawBackground(w, h);

        if (settings.Open) { settings.Draw(); UiKit.End(); return; }

        // 제목: 로고 그림 (19), 없으면 글자
        var logo = UiKit.Art("logo");
        if (logo)
        {
            // 천천히 숨 쉬듯 붉은 빛이 도는 정도만 (그림 1픽셀 = 2화면픽셀 그대로)
            float glow = 0.92f + 0.08f * Mathf.Sin(t * 1.6f);
            var oldC = GUI.color;
            GUI.color = new Color(glow, glow * 0.97f, glow * 0.97f);
            GUI.DrawTexture(new Rect(Mathf.Round(w * 0.5f - logo.width * 0.5f), 100f, logo.width, logo.height), logo);
            GUI.color = oldC;
        }
        else
        {
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            UiKit.Label(126f, 200f, "ANATHEMA", UiKit.Title); // 그림자
            GUI.color = old;
            UiKit.Label(120f, 200f, "ANATHEMA", UiKit.Title);
        }

        switch (screen)
        {
            case Screen.Main: DrawMain(w); break;
            case Screen.Controls: DrawControls(w); break;
            case Screen.Credits: DrawCredits(w); break;
            case Screen.ConfirmNew: DrawConfirm(); break;
        }
        GUI.Label(new Rect(w - 324f, h - 56f, 300f, 40f), Version, UiKit.Small);
        UiKit.End();
    }

    void DrawBackground(float w, float h)
    {
        UiKit.Fill(new Rect(0f, 0f, w, h), new Color(0.05f, 0.06f, 0.07f));
        if (far) Strip(far, farUv, 0f, h, w, t * 6f, new Color(0.75f, 0.75f, 0.8f));
        // 나무줄기 층: 그림 위쪽이 잘려 있어서, 위 끝이 화면 밖으로 나가게 키운다 (아래 끝은 화면 바닥)
        const float midOver = 0.12f;
        if (mid) Strip(mid, midUv, -h * midOver, h * (1f + midOver), w, t * 18f, new Color(0.4f, 0.4f, 0.44f));
        float groundTop = h - 150f;
        if (ground) Strip(ground, groundUv, groundTop, 150f + 20f, w, t * 30f, new Color(0.7f, 0.7f, 0.7f), 4f);
        // 주인공: 땅 위에 서서 숨을 고른다 (왼쪽, 가운데 메뉴와 겹치지 않게)
        if (hero)
        {
            var tex = hero.texture;
            var r = hero.textureRect;
            float s = 6f;
            float breathe = 1f + 0.012f * Mathf.Sin(t * 2f);
            float pw = r.width * s, ph = r.height * s * breathe;
            // 피벗(발)이 캔버스 아래에서 8px 위
            float feet = groundTop + 18f;
            float x = w * 0.2f - pw * 0.5f, y = feet - ph + 8f * s;
            GUI.DrawTextureWithTexCoords(new Rect(x, y, pw, ph), tex,
                new Rect(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height));
        }
        // 아래로 갈수록 어둡게 (글자가 잘 보이게)
        for (int i = 0; i < 12; i++)
            UiKit.Fill(new Rect(0f, Mathf.Round(i * h / 12f), w, Mathf.Round((i + 1) * h / 12f) - Mathf.Round(i * h / 12f)), new Color(0f, 0f, 0f, 0.15f + 0.02f * Mathf.Abs(6 - i)));
        foreach (var e in embers)
        {
            float x = e.x * w + Mathf.Sin(t * 1.3f + e.phase) * 14f;
            UiKit.Fill(new Rect(x, e.y, e.size, e.size), new Color(1f, 0.45f + 0.2f * Mathf.Sin(e.phase + t), 0.15f, 0.55f));
        }
    }

    /// <summary>가로로 끝없이 흘러가는 그림 한 층 (높이 h에 맞추고 scroll 픽셀만큼 왼쪽으로 민다).</summary>
    static void Strip(Texture2D tex, Rect uv, float y, float h, float w, float scroll, Color tint, float pixelScale = 0f)
    {
        float aspect = uv.width * tex.width / (uv.height * tex.height);
        float tileW = pixelScale > 0f ? uv.width * tex.width * pixelScale : h * aspect;
        float tileH = pixelScale > 0f ? uv.height * tex.height * pixelScale : h;
        var old = GUI.color;
        GUI.color = tint;
        float u0 = Mathf.Repeat(scroll / tileW, 1f);
        GUI.DrawTextureWithTexCoords(new Rect(0f, y, w, tileH), tex,
            new Rect(uv.x + u0 * uv.width, uv.y, w / tileW * uv.width, uv.height));
        GUI.color = old;
    }

    void DrawMain(float w)
    {
        float top = 420f;
        int c = UiKit.Menu(labels, ref selected, top, 66f);
        if (items[0] == Item.Continue)
            UiKit.Label(top - 44f, 40f, "이어하기  " + SaveGame.SceneTitle, UiKit.Small);
        if (c >= 0) Choose(items[c]);
        float blink = 0.5f + 0.5f * Mathf.Sin(t * 3f);
        var old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.35f + 0.4f * blink);
        GUI.Label(new Rect(24f, UiKit.RefHeight - 56f, 500f, 40f), "W/S  고르기     Enter / 클릭  결정", UiKit.Small);
        GUI.color = old;
    }

    void Choose(Item item)
    {
        switch (item)
        {
            case Item.Continue: SaveGame.Continue(); break;
            case Item.NewGame:
                if (SaveGame.Exists) { screen = Screen.ConfirmNew; selected = 1; }
                else StageFlow.Begin(GameScenes.Stage1);
                break;
            case Item.Practice: GameScenes.Load(GameScenes.Prototype); break;
            case Item.Settings: settings.Show(); break;
            case Item.Controls: screen = Screen.Controls; selected = 0; break;
            case Item.Credits: screen = Screen.Credits; selected = 0; break;
            case Item.Quit: Quit(); break;
        }
    }

    // OnGUI는 한 프레임에 여러 번 불리므로 메뉴 목록과 글자 모양을 매번 새로 만들지 않는다
    static readonly string[] ControlsItems = { "키 설정", "돌아가기" };
    static readonly string[] BackItems = { "돌아가기" };
    static readonly string[] ConfirmItems = { "새로 시작", "취소" };
    static GUIStyle creditsStyle;

    void DrawControls(float w)
    {
        UiKit.Panel(new Rect(w * 0.5f - 660f, 330f, 1320f, 480f));
        GUI.Label(new Rect(w * 0.5f - 610f, 350f, 1220f, 440f), Controls.Text, UiKit.Body);
        int c = UiKit.Menu(ControlsItems, ref selected, 830f, 60f);
        if (c == 0) settings.Show(); // 설정 → 키 설정
        else if (c == 1) Back();
    }

    void DrawCredits(float w)
    {
        UiKit.Panel(new Rect(w * 0.5f - 540f, 340f, 1080f, 500f));
        var style = creditsStyle ??= new GUIStyle(UiKit.Body) { alignment = TextAnchor.UpperCenter, fontSize = 26 };
        GUI.Label(new Rect(w * 0.5f - 500f, 366f, 1000f, 460f),
            "ANATHEMA\n\n기말 프로젝트 (개인 제작)\n\n" +
            "기획 · 레벨 · 게임 디자인\n제작자\n\n" +
            "그림\nGemini(Nano Banana)로 생성해 다듬음\n\n" +
            "개발\nUnity 6 · Claude Code", style);
        if (UiKit.Menu(BackItems, ref selected, 856f, 60f) == 0) Back();
    }

    void DrawConfirm()
    {
        UiKit.Frame(new Rect(UiKit.Width * 0.5f - 440f, 350f, 880f, 380f), "dialog");
        UiKit.Label(380f, 80f, "새로 시작할까?", UiKit.ItemSelected);
        UiKit.Label(460f, 40f, "이어하던 기록(" + SaveGame.SceneTitle + ")이 지워진다", UiKit.Small);
        int c = UiKit.Menu(ConfirmItems, ref selected, 560f);
        if (c == 0) StageFlow.Begin(GameScenes.Stage1);
        else if (c == 1) Back();
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
