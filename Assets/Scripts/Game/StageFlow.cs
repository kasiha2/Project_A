using System.Collections;
using UnityEngine;

/// <summary>
/// 스테이지 한 판의 흐름: 시작 표시 → 플레이 (Esc 일시정지) → 봉인되면 게임오버 / 수장을 모두 쓰러뜨리면 클리어.
/// - 체크포인트를 지나면 다시 시작할 자리를 기억한다 (씬을 다시 불러와도 유지).
/// - 게임오버의 "다시 도전"은 씬을 다시 불러와(적, 부서진 벽 초기화) 마지막 체크포인트에서 시작한다.
/// - 타이틀에서 스테이지를 시작하면(Begin) 기억한 자리를 지우고 처음부터 시작한다.
/// 시험 필드(Prototype 씬)에는 없다. 그때 봉인은 FieldTeleporter가 필드를 다시 시작한다.
/// </summary>
public class StageFlow : MonoBehaviour
{
    public enum Phase { Intro, Playing, Paused, GameOver, Clear }

    public static StageFlow Instance { get; private set; }

    public PlayerController player;
    public string stageName = "STAGE 1";
    public string stageTitle = "무법자의 숲";
    [Tooltip("시작할 때 스테이지 이름을 보여 주는 시간")]
    public float introTime = 2.4f;

    public Phase Current { get; private set; } = Phase.Intro;
    public string GameOverReason { get; private set; } = "";

    // 씬을 다시 불러와도 남는다
    static string savedScene;
    static Vector3 savedPoint;
    static bool hasSaved;
    static int retries;

    float screenTime;
    int selected;
    bool resumedFromCheckpoint;

    static readonly string[] PauseItems = { "계속하기", "마지막 체크포인트에서 다시", "타이틀로" };
    static readonly string[] GameOverItems = { "다시 도전", "타이틀로" };
    static readonly string[] ClearItems = { "타이틀로" };

    /// <summary>스테이지를 처음부터 시작한다 (타이틀 메뉴).</summary>
    public static void Begin(string scene)
    {
        hasSaved = false;
        retries = 0;
        GameScenes.Load(scene);
    }

    void Awake()
    {
        Instance = this;
        if (hasSaved && savedScene != GameScenes.Active) hasSaved = false;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Time.timeScale = 1f;
    }

    void Start()
    {
        if (hasSaved && player)
        {
            player.TeleportTo(savedPoint);
            CameraRig.Snap();
            resumedFromCheckpoint = true;
        }
        SetScreen(resumedFromCheckpoint ? Phase.Playing : Phase.Intro);
    }

    /// <summary>체크포인트를 지났다: 게임오버 뒤 다시 시작할 자리.</summary>
    public static void NotifyCheckpoint(Vector3 point)
    {
        if (!Instance) return;
        savedScene = GameScenes.Active;
        savedPoint = point;
        hasSaved = true;
    }

    void SetScreen(Phase s)
    {
        Current = s;
        screenTime = 0f;
        selected = 0;
        Time.timeScale = s == Phase.Paused ? 0f : 1f;
    }

    void Update()
    {
        screenTime += Time.unscaledDeltaTime;
        switch (Current)
        {
            case Phase.Intro:
                if (screenTime >= introTime) SetScreen(Phase.Playing);
                if (UiKit.EscapePressed) SetScreen(Phase.Paused);
                break;
            case Phase.Playing:
                if (UiKit.EscapePressed) SetScreen(Phase.Paused);
                break;
            case Phase.Paused:
                if (UiKit.EscapePressed) SetScreen(Phase.Playing);
                break;
        }
    }

    /// <summary>봉인되었다 (DebuffManager가 봉인 연출 뒤에 부른다).</summary>
    public void ShowGameOver(string reason)
    {
        if (Current == Phase.Clear) return;
        GameOverReason = reason;
        SetScreen(Phase.GameOver);
    }

    /// <summary>스테이지 클리어 (수장전이 끝나면 BossArena가 부른다).</summary>
    public void StageCleared() => StartCoroutine(ClearRoutine());

    IEnumerator ClearRoutine()
    {
        yield return new WaitForSecondsRealtime(2.5f);
        hasSaved = false;
        SetScreen(Phase.Clear);
    }

    public void Retry()
    {
        retries++;
        GameScenes.Load(GameScenes.Active);
    }

    public static void ToTitle()
    {
        hasSaved = false;
        GameScenes.Load(GameScenes.Title);
    }

    void OnGUI()
    {
        UiKit.Begin();
        switch (Current)
        {
            case Phase.Intro: DrawIntro(); break;
            case Phase.Paused: DrawPause(); break;
            case Phase.GameOver: DrawGameOver(); break;
            case Phase.Clear: DrawClear(); break;
        }
        UiKit.End();
    }

    void DrawIntro()
    {
        // 천천히 떠올랐다가 사라진다 (설명 없이 이름만)
        float a = Mathf.Clamp01(screenTime / 0.4f) * Mathf.Clamp01((introTime - screenTime) / 0.6f);
        var old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, a);
        UiKit.Fill(new Rect(0f, 380f, UiKit.Width, 220f), new Color(0f, 0f, 0f, 0.55f));
        UiKit.Label(400f, 60f, stageName, UiKit.Subtitle);
        UiKit.Label(460f, 110f, stageTitle, UiKit.ItemSelected);
        GUI.color = old;
    }

    void DrawPause()
    {
        UiKit.Dim(0.6f);
        UiKit.Label(250f, 120f, "일시정지", UiKit.ItemSelected);
        int c = UiKit.Menu(PauseItems, ref selected, 420f);
        if (c == 0) SetScreen(Phase.Playing);
        else if (c == 1) Retry();
        else if (c == 2) ToTitle();
        UiKit.Label(900f, 40f, "Esc  계속하기", UiKit.Small);
    }

    void DrawGameOver()
    {
        float a = Mathf.Clamp01(screenTime / 0.8f);
        UiKit.Dim(0.75f * a);
        UiKit.Label(250f, 170f, "봉 인", UiKit.Title);
        UiKit.Label(430f, 50f, GameOverReason, UiKit.Subtitle);
        if (screenTime < 0.6f) return; // 연출 중 실수로 넘기지 않게
        int c = UiKit.Menu(GameOverItems, ref selected, 560f);
        if (c == 0) Retry();
        else if (c == 1) ToTitle();
        if (retries > 0) UiKit.Label(900f, 40f, "다시 도전 " + retries + "회", UiKit.Small);
    }

    void DrawClear()
    {
        float a = Mathf.Clamp01(screenTime / 1f);
        UiKit.Dim(0.7f * a);
        UiKit.Label(260f, 80f, stageName + " CLEAR", UiKit.Subtitle);
        UiKit.Label(340f, 150f, "토벌 완료", UiKit.Title);
        if (screenTime < 1f) return;
        int c = UiKit.Menu(ClearItems, ref selected, 600f);
        if (c == 0) ToTitle();
    }
}
