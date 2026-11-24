using UnityEngine;

/// <summary>
/// 타이틀 화면: 제목과 메뉴만 보여 준다 (게임 시작 시 아무 설명도 하지 않는다).
/// 처음 항목이 "시작"이라 결정만 눌러도 바로 스테이지 1로 들어간다 (桜井 #141).
/// 배경에는 재가 떠오르고, 가운데 봉인진이 천천히 돈다 (그래픽이 나오기 전 임시).
/// </summary>
public class TitleScreen : MonoBehaviour
{
    static readonly string[] Items = { "시작", "시험 필드", "조작법", "종료" };

    int selected;
    bool showControls;
    float t;

    struct Ember { public float x, y, speed, size, phase; }
    Ember[] embers;

    void Start()
    {
        Time.timeScale = 1f;
        embers = new Ember[60];
        for (int i = 0; i < embers.Length; i++) embers[i] = NewEmber(Random.Range(0f, UiKit.RefHeight));
    }

    static Ember NewEmber(float y) => new()
    {
        x = Random.Range(0f, 1f), y = y, speed = Random.Range(25f, 70f), size = Random.Range(3f, 8f), phase = Random.Range(0f, 6.28f),
    };

    void Update()
    {
        t += Time.unscaledDeltaTime;
        for (int i = 0; i < embers.Length; i++)
        {
            embers[i].y -= embers[i].speed * Time.unscaledDeltaTime;
            if (embers[i].y < -10f) embers[i] = NewEmber(UiKit.RefHeight + 10f);
        }
        if (showControls && UiKit.EscapePressed) showControls = false;
    }

    void OnGUI()
    {
        UiKit.Begin();
        float w = UiKit.Width;
        UiKit.Fill(new Rect(0f, 0f, w, UiKit.RefHeight), new Color(0.05f, 0.04f, 0.05f));
        DrawSeal(new Vector2(w * 0.5f, 380f), 230f);
        foreach (var e in embers)
        {
            float x = e.x * w + Mathf.Sin(t * 1.3f + e.phase) * 14f;
            UiKit.Fill(new Rect(x, e.y, e.size, e.size), new Color(1f, 0.45f + 0.2f * Mathf.Sin(e.phase + t), 0.15f, 0.55f));
        }

        UiKit.Label(250f, 200f, "ANATHEMA", UiKit.Title);

        if (showControls)
        {
            UiKit.Fill(new Rect(w * 0.5f - 640f, 500f, 1280f, 360f), new Color(0f, 0f, 0f, 0.7f));
            GUI.Label(new Rect(w * 0.5f - 610f, 525f, 1220f, 320f), Controls.Text, UiKit.Body);
            int back = 0;
            if (UiKit.Menu(new[] { "돌아가기" }, ref back, 900f) == 0) showControls = false;
        }
        else
        {
            int c = UiKit.Menu(Items, ref selected, 560f);
            if (c == 0) StageFlow.Begin(GameScenes.Stage1);
            else if (c == 1) GameScenes.Load(GameScenes.Prototype);
            else if (c == 2) showControls = true;
            else if (c == 3) Quit();
            float blink = 0.5f + 0.5f * Mathf.Sin(t * 3f);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.4f + 0.4f * blink);
            UiKit.Label(960f, 40f, "Enter / 클릭", UiKit.Small);
            GUI.color = old;
        }
        UiKit.End();
    }

    /// <summary>천천히 도는 봉인 문양 (점으로 그린 두 겹의 원과 별).</summary>
    void DrawSeal(Vector2 c, float r)
    {
        var col = new Color(0.55f, 0.12f, 0.12f, 0.35f + 0.1f * Mathf.Sin(t));
        float rot = t * 0.15f;
        for (int i = 0; i < 90; i++)
        {
            float a = rot + i * Mathf.PI * 2f / 90f;
            UiKit.Fill(new Rect(c.x + Mathf.Cos(a) * r - 3f, c.y + Mathf.Sin(a) * r * 0.42f - 3f, 6f, 6f), col);
            float a2 = -rot * 1.6f + i * Mathf.PI * 2f / 90f;
            UiKit.Fill(new Rect(c.x + Mathf.Cos(a2) * r * 0.78f - 2f, c.y + Mathf.Sin(a2) * r * 0.78f * 0.42f - 2f, 4f, 4f), col);
        }
        for (int k = 0; k < 5; k++)
        {
            float a0 = rot + k * Mathf.PI * 2f / 5f, a1 = rot + (k + 2) * Mathf.PI * 2f / 5f;
            Vector2 p0 = new(Mathf.Cos(a0), Mathf.Sin(a0) * 0.42f), p1 = new(Mathf.Cos(a1), Mathf.Sin(a1) * 0.42f);
            for (int s = 0; s <= 20; s++)
            {
                Vector2 p = c + Vector2.Lerp(p0, p1, s / 20f) * (r * 0.78f);
                UiKit.Fill(new Rect(p.x - 2f, p.y - 2f, 4f, 4f), col);
            }
        }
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
