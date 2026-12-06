using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 주인공 입력: 키보드/마우스 또는 자동 테스트 입력(Scripted)을 읽어 상태와 한 번 누름(latch)으로 정리한다.
/// 한 번 누름은 Update에서 켜지고 FixedUpdate가 끝날 때(PlayerController) ConsumeLatches로 꺼진다.
/// 키는 KeyBindings(키 변경 메뉴)에서 읽는다. 방향키 이동과 ↓ 내려찍기, L(E 대체)은 늘 함께 동작한다.
/// </summary>
public class PlayerInput : MonoBehaviour
{
    [Tooltip("켜면: 좌클릭 평타 / Ctrl 조준 모드 + 좌클릭 홀드로 도끼 던지기, 평타와 던지기 모두 마우스 방향, 우클릭 방패.\n" +
             "끄면: 예전 조작 (J/좌클릭 평타는 바라보는 방향, K/우클릭 던지기, W 누르면 위로 던지기)")]
    public bool useMouseAim = true;
    [Tooltip("공격 / 점프 입력을 이 시간 동안 기억했다가 쓸 수 있게 되는 순간 낸다")]
    public float attackBuffer = 0.25f;
    public float jumpBuffer = 0.12f;

    /// <summary>자동 테스트/연출용 입력. 설정되어 있으면 키보드 대신 사용한다.
    /// jumpHeld/throwHeld/aimHeld/shieldHeld/attackHeld는 누르고 있는 상태, 나머지 버튼은 한 번 읽히면 자동으로 꺼진다.
    /// 차지 공격: attack(누름)과 attackHeld(누르고 있음)를 함께 켜고, 뗄 때 attackHeld를 끈다.
    /// aimPoint: 마우스 대신 쓸 조준 지점(월드 좌표). (0,0)이면 바라보는 방향으로 조준한다.</summary>
    public struct ScriptedInput
    {
        public float move;
        public bool up, charge, jumpHeld, throwHeld, aimHeld, shieldHeld, attackHeld, attack, pull, axeDash, slam, shieldSwitch, recall, useItem;
        public Vector2 aimPoint;
    }
    [System.NonSerialized] public ScriptedInput? Scripted;

    PlayerController player;
    Camera cachedCam;

    // ── 누르고 있는 상태 ──
    public float Move { get; private set; }
    public bool UpHeld { get; private set; }
    public bool ChargeHeld { get; private set; }
    public bool JumpHeld { get; private set; }
    public bool ThrowHeld { get; private set; }
    public bool ShieldHeld { get; private set; }
    /// <summary>평타 키를 누르고 있다 (차지 공격: 누르고 있다가 떼면 도끼를 강하게 내리찍는다).</summary>
    public bool AttackHeld { get; private set; }
    /// <summary>Ctrl을 누르고 있는 조준 모드 (카메라가 마우스 쪽으로 옮겨 간다).</summary>
    public bool AimMode { get; private set; }

    // ── 한 번 누름 (FixedUpdate 한 번 동안 유효) ──
    public bool ThrowPressed { get; private set; }
    public bool PullPressed { get; private set; }
    public bool DashPressed { get; private set; }
    public bool SlamPressed { get; private set; }
    public bool ParryPressed { get; private set; }
    public bool SwitchPressed { get; private set; }
    /// <summary>F: 도끼 회수 / 상호작용 (헌금함 등).</summary>
    public bool RecallPressed { get; private set; }
    /// <summary>G: 정화 부적 쓰기.</summary>
    public bool UseItemPressed { get; private set; }
    /// <summary>평타 키를 이번에 눌렀다 (무장 봉쇄 몸부림 등). 공격 시작은 AttackBuffered를 쓴다.</summary>
    public bool AttackPressed { get; private set; }

    float jumpPressedTime = -10f, attackPressedTime = -10f;
    public bool JumpBuffered => Time.time - jumpPressedTime <= jumpBuffer;
    public bool AttackBuffered => Time.time - attackPressedTime <= attackBuffer;
    public void ConsumeJump() => jumpPressedTime = -10f;
    public void ConsumeAttack() => attackPressedTime = -10f;

    // ── 조준 ──
    Vector2 aimPoint;
    public bool HasAimPoint { get; private set; }
    /// <summary>지금 조준하고 있는 지점 (월드 좌표).</summary>
    public Vector2 AimPoint => aimPoint;
    Vector2 AimOrigin => (Vector2)transform.position + new Vector2(0f, 1.05f);
    /// <summary>마우스(조준 지점)를 향하는 방향. 마우스가 너무 가까우면 바라보는 방향.</summary>
    public Vector2 AimDir
    {
        get
        {
            Vector2 d = aimPoint - AimOrigin;
            return d.sqrMagnitude > 0.09f ? d.normalized : new Vector2(player.Facing, 0f);
        }
    }
    /// <summary>마우스 조준을 쓰고 조준 지점이 있는가.</summary>
    public bool Aiming => useMouseAim && HasAimPoint;
    /// <summary>평타/던지기 방향: 마우스 조준을 쓰면 마우스 쪽, 아니면 바라보는 방향.</summary>
    public Vector2 ActionDir => Aiming ? AimDir : new Vector2(player.Facing, 0f);
    /// <summary>조준 모드에서 던지기를 누르고 있다: 날아가는 도끼가 마우스를 따라 방향을 튼다.</summary>
    public bool SteeringAxe => useMouseAim && AimMode && ThrowHeld && HasAimPoint;

    void Awake() => player = GetComponent<PlayerController>();

    /// <summary>매 프레임 (PlayerController.Update에서).</summary>
    public void Read()
    {
        bool prevJump = JumpHeld, prevThrow = ThrowHeld, prevShield = ShieldHeld;
        bool attack, pull, dash, slam, swap, throwNow, jumpNow, shieldNow, recall, useItem;

        if (Scripted.HasValue)
        {
            var s = Scripted.Value;
            Move = Mathf.Clamp(s.move, -1f, 1f);
            UpHeld = s.up;
            ChargeHeld = s.charge;
            jumpNow = s.jumpHeld;
            throwNow = s.throwHeld;
            shieldNow = s.shieldHeld;
            AttackHeld = s.attackHeld;
            AimMode = useMouseAim && s.aimHeld;
            HasAimPoint = s.aimPoint != Vector2.zero;
            aimPoint = HasAimPoint ? s.aimPoint : AimOrigin + new Vector2(player.Facing, 0f) * 5f;
            attack = s.attack; pull = s.pull; dash = s.axeDash; slam = s.slam; swap = s.shieldSwitch; recall = s.recall; useItem = s.useItem;
            s.attack = s.pull = s.axeDash = s.slam = s.shieldSwitch = s.recall = s.useItem = false;
            Scripted = s;
        }
        else
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            var mouse = Mouse.current;

            float move = 0f;
            if (KeyBindings.Held(GameAction.MoveLeft) || kb.leftArrowKey.isPressed) move -= 1f;
            if (KeyBindings.Held(GameAction.MoveRight) || kb.rightArrowKey.isPressed) move += 1f;
            Move = move;
            UpHeld = KeyBindings.Held(GameAction.Up) || kb.upArrowKey.isPressed;
            ChargeHeld = KeyBindings.Held(GameAction.Charge) || kb.rightShiftKey.isPressed;
            jumpNow = KeyBindings.Held(GameAction.Jump);
            if (useMouseAim)
            {
                // 공격(좌클릭) = 평타, 조준(Ctrl) = 조준 모드, 조준 모드에서 공격 홀드 = 도끼 던지기(떼면 회수), 방패(우클릭)
                bool ctrl = KeyBindings.Held(GameAction.Aim) || kb.rightCtrlKey.isPressed;
                bool atkHeld = KeyBindings.Held(GameAction.Attack);
                bool atkPressed = KeyBindings.Pressed(GameAction.Attack);
                AimMode = ctrl;
                throwNow = KeyBindings.Held(GameAction.ThrowKey) || (ctrl && atkHeld);
                attack = KeyBindings.Pressed(GameAction.AttackKey) || (!ctrl && atkPressed);
                AttackHeld = KeyBindings.Held(GameAction.AttackKey) || (!ctrl && atkHeld);
                shieldNow = KeyBindings.Held(GameAction.Shield); // 짧게 패링, 누르고 있으면 가드
                UpdateMouseAimPoint(mouse);
            }
            else
            {
                // 예전 조작 (우클릭이 던지기라 방패는 쓰지 않는다)
                AimMode = false;
                throwNow = kb.kKey.isPressed || (mouse != null && mouse.rightButton.isPressed);
                attack = kb.jKey.wasPressedThisFrame || (mouse != null && mouse.leftButton.wasPressedThisFrame);
                AttackHeld = kb.jKey.isPressed || (mouse != null && mouse.leftButton.isPressed);
                shieldNow = false;
                HasAimPoint = false;
            }
            pull = KeyBindings.Pressed(GameAction.Pull) || kb.lKey.wasPressedThisFrame;
            dash = KeyBindings.Pressed(GameAction.AxeDash);
            slam = KeyBindings.Pressed(GameAction.Slam) || kb.downArrowKey.wasPressedThisFrame;
            swap = KeyBindings.Pressed(GameAction.ShieldSwitch); // R: 방패 등 ↔ 손 (재시작은 필드 번호 키)
            recall = KeyBindings.Pressed(GameAction.Recall);
            useItem = KeyBindings.Pressed(GameAction.UseItem);
        }

        JumpHeld = jumpNow;
        ThrowHeld = throwNow;
        ShieldHeld = shieldNow;
        if (JumpHeld && !prevJump) jumpPressedTime = Time.time;
        if (attack) { attackPressedTime = Time.time; AttackPressed = true; }
        if (ThrowHeld && !prevThrow) ThrowPressed = true;
        if (ShieldHeld && !prevShield) ParryPressed = true;
        if (pull) PullPressed = true;
        if (dash) DashPressed = true;
        if (slam) SlamPressed = true;
        if (swap) SwitchPressed = true;
        if (recall) RecallPressed = true;
        if (useItem) UseItemPressed = true;
    }

    /// <summary>FixedUpdate가 끝날 때: 한 번 누름을 끈다.</summary>
    public void ConsumeLatches()
    {
        ThrowPressed = PullPressed = DashPressed = SlamPressed = ParryPressed = SwitchPressed = AttackPressed = RecallPressed = UseItemPressed = false;
    }

    void UpdateMouseAimPoint(Mouse mouse)
    {
        if (mouse == null) { HasAimPoint = false; return; }
        if (!cachedCam) cachedCam = Camera.main;
        if (!cachedCam) { HasAimPoint = false; return; }
        Vector3 sp = mouse.position.ReadValue();
        sp.z = -cachedCam.transform.position.z;
        aimPoint = cachedCam.ScreenToWorldPoint(sp);
        HasAimPoint = true;
    }
}
