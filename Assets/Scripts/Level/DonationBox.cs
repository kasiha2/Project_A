using UnityEngine;

/// <summary>
/// 헌금함 (쉬어 가는 구간): F로 열면 세 계열 상품이 늘 같은 자리에 있다 — 정화 부적, 무기 강화, 신체 강화.
/// 금화를 넣고 받는다. 열려 있는 동안은 시간이 멈춘다. 설정(누구에게 바치는지)은 초안이라 이름만 "헌금함"으로 둔다.
/// </summary>
public class DonationBox : Interactable
{
    static readonly PlayerProgress.Family[] Families = { PlayerProgress.Family.Purify, PlayerProgress.Family.Weapon, PlayerProgress.Family.Body };

    bool open;
    int selected;
    PlayerController player;
    string message = "";
    float messageTime;

    public bool IsOpen => open;
    static int openCount;
    /// <summary>헌금함이 열려 있다 (Esc가 일시정지 대신 헌금함을 닫는다).</summary>
    public static bool AnyOpen => openCount > 0;

    void Reset() => prompt = "헌금함";

    protected override void Interact(PlayerController p)
    {
        if (Time.frameCount <= closedFrame + 3) return; // 닫은 키(F)로 바로 다시 열리지 않게
        player = p;
        open = true;
        openedFrame = Time.frameCount;
        selected = 0;
        message = "";
        Time.timeScale = 0f;
        openCount++;
    }

    void Close()
    {
        if (!open) return;
        open = false;
        closedFrame = Time.frameCount;
        openCount = Mathf.Max(0, openCount - 1);
        Time.timeScale = 1f;
    }

    int openedFrame, closedFrame = -10;

    void Update()
    {
        if (!open) return;
        if (Time.frameCount <= openedFrame + 1) return; // 연 키(F)로 바로 닫히지 않게
        if (UiKit.EscapePressed || KeyBindings.Pressed(GameAction.Recall)) Close();
    }

    void OnDestroy() => Close();

    protected override void OnGUI()
    {
        if (!open) { base.OnGUI(); return; }
        GUI.depth = -10; // 적 대사 같은 다른 글자보다 위에
        UiKit.Begin();
        float w = UiKit.Width;
        UiKit.Dim(0.65f);
        UiKit.Label(170f, 80f, "헌금함", UiKit.ItemSelected);
        UiKit.Label(250f, 40f, "금화를 넣으면 무언가가 돌아온다", UiKit.Small);
        UiKit.Label(300f, 50f, "금화  " + PlayerProgress.Coins, UiKit.Subtitle);

        var items = new string[Families.Length + 1];
        for (int i = 0; i < Families.Length; i++)
        {
            var f = Families[i];
            string owned = PlayerProgress.Owned(f);
            string state = !PlayerProgress.CanStock(f) ? "" : "   금화 " + PlayerProgress.Price(f);
            items[i] = PlayerProgress.ItemName(f) + state + (owned.Length > 0 ? "   (" + owned + ")" : "");
        }
        items[Families.Length] = "떠나기";
        int c = UiKit.Menu(items, ref selected, 400f, 80f);
        if (selected < Families.Length)
            UiKit.Label(400f + Families.Length * 80f + 100f, 40f, PlayerProgress.ItemText(Families[selected]), UiKit.Body);
        if (Time.unscaledTime - messageTime < 1.6f) UiKit.Label(860f, 40f, message, UiKit.Small);
        UiKit.Label(UiKit.RefHeight - 70f, 40f, "Enter / 클릭  넣기     Esc / " + KeyBindings.Label(GameAction.Recall) + "  떠나기", UiKit.Small);
        UiKit.End();

        if (c == Families.Length) Close();
        else if (c >= 0) Donate(Families[c]);
    }

    void Donate(PlayerProgress.Family f)
    {
        messageTime = Time.unscaledTime;
        if (!PlayerProgress.CanStock(f)) { message = "이미 받았다."; return; }
        if (PlayerProgress.Coins < PlayerProgress.Price(f)) { message = "금화가 모자란다."; return; }
        PlayerProgress.Buy(f, player);
        message = PlayerProgress.ItemName(f) + "을(를) 받았다.";
        CameraRig.Shake(0.08f, 0.08f);
    }
}
