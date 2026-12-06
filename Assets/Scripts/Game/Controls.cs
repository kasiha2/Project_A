/// <summary>조작 설명 (타이틀의 조작법, 스테이지의 F1). 키 변경(KeyBindings)을 따라 바뀐다. 조작이 바뀌면 여기와 DebugHud를 함께 고친다.</summary>
public static class Controls
{
    static string K(GameAction a) => KeyBindings.Label(a);

    static string cached;
    static int cachedVersion = -1;

    /// <summary>OnGUI가 한 프레임에 여러 번 읽으므로, 키 설정이 바뀔 때만 다시 만든다.</summary>
    public static string Text
    {
        get
        {
            if (cached == null || cachedVersion != KeyBindings.Version)
            {
                cached = Build();
                cachedVersion = KeyBindings.Version;
            }
            return cached;
        }
    }

    static string Build() =>
        K(GameAction.MoveLeft) + " / " + K(GameAction.MoveRight) + "   이동          " + K(GameAction.Jump) + "   점프 (서서 길게 눌렀다 떼면 슈퍼 점프)\n" +
        K(GameAction.Charge) + " + 이동   관성 돌진          공중에서 " + K(GameAction.Slam) + "   내려찍기\n" +
        K(GameAction.Attack) + "   공격 (마우스 방향, 3타 콤보)     " + K(GameAction.Attack) + " 길게   차지 내리찍기\n" +
        K(GameAction.Aim) + "   조준          " + K(GameAction.Aim) + " + " + K(GameAction.Attack) + " 누르고 있기   도끼 던지기 (마우스로 조종)\n" +
        K(GameAction.Recall) + "   도끼 회수 / 상호작용          " + K(GameAction.UseItem) + "   정화 부적\n" +
        K(GameAction.Pull) + "   벽에 박힌 도끼로 튕겨 올라 발판에 서기          " + K(GameAction.AxeDash) + "   박힌 도끼로 돌진 (방패에 박힌 도끼도)\n" +
        K(GameAction.ShieldSwitch) + "   방패 등 ↔ 손          " + K(GameAction.Shield) + "   패링 (짧게) / 가드 (누르고 있기)\n" +
        "Esc   일시정지 (키 변경)          F1   도움말";
}
