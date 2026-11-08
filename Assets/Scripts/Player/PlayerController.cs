using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum PlayerState { Idle, Move, Charge, SuperJumpCharge, Attack, Throw, Pull, AxeDash, WallStick, WallExit, LedgeClimb, Slam }

[System.Serializable]
public class AttackData
{
    public string name;
    public float windup;
    public float active;
    public float recovery;
    public int damage;
    public Vector2 knockback;
    public Vector2 boxOffset;
    public Vector2 boxSize;
    public float lunge;
    public float hitStop;
    public float shake;
}

/// <summary>
/// 중갑 기사 조작 프로토타입.
/// 무겁게 가속하는 이동, 더블 점프/슈퍼 점프, 관성 돌진, 착지 충격파/내려찍기,
/// 도끼(방패) 콤보, 사슬 도끼 투척/회수/몸 날리기, 벽 압사.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public partial class PlayerController : MonoBehaviour
{
    [Header("References")]
    public Transform visual;
    public Transform hand;
    public SpriteRenderer body;
    public Axe axe;
    public LayerMask groundMask;
    public LayerMask hittableMask;

    [Header("Move (heavy)")]
    public float walkSpeed = 4f;
    public float groundAccel = 18f;
    public float groundDecel = 28f;
    public float airAccel = 8f;
    public float coyoteTime = 0.08f;
    public float jumpBuffer = 0.12f;

    [Header("Jump")]
    public float jumpVelocity = 9f;
    [Tooltip("서서 점프 키를 누르고 있으면 힘을 모은다. 이 시간만큼 모으면 최대 높이.")]
    public float superJumpChargeTime = 0.8f;
    [Tooltip("이 시간보다 짧게 누르면 일반 점프")]
    public float superJumpTapTime = 0.12f;
    public float superJumpMaxHeight = 3.5f;

    [Header("Charge (관성 돌진)")]
    public float chargeMaxSpeed = 12f;
    public float chargeAccel = 6f;
    [Range(0, 1)] public float chargeHitLevel = 0.35f;
    public Vector2 chargeBoxSize = new(0.6f, 1.5f);
    [Tooltip("돌진으로 적/벽을 밀기 시작하는 거리 (몸통 앞면 기준)")]
    public float plowContactMargin = 0.1f;
    [Tooltip("이 속도 이상으로 부서지지 않는 벽에 부딪히면 몸이 벽에 박힌다")]
    public float chargeEmbedMinSpeed = 7f;
    [Tooltip("관성 돌진으로 벽을 부술 때 남는 속도 비율")]
    [Range(0, 1)] public float chargeBreakSpeedRatio = 0.6f;
    [Tooltip("벽을 부순 직후 돌진 키를 뗐을 때: 이 감속으로 관성에 밀려 나간다 (보통 정지 감속 28보다 약하다)")]
    public float chargeBreakSlideDecel = 8f;
    [Tooltip("관성 구간 길이. 이 동안은 걷기 속도 아래로 떨어져도 같은 감속으로 부드럽게 멈춘다")]
    public float chargeBreakSlideTime = 1.2f;
    public float chargeKnockback = 14f;
    public float plowRehitDelay = 0.25f;
    [Tooltip("밀고 있는 적이 1명 늘 때마다 가속이 줄어드는 정도 (2명부터 적용)")]
    public float chargeResistPerEnemy = 0.4f;
    [Tooltip("적을 아무리 많이 밀어도 이 비율 이상의 가속은 유지한다")]
    [Range(0.1f, 1f)] public float chargeMinAccelRatio = 0.35f;
    public Color chargeColor = new(1f, 0.55f, 0.2f);

    [Header("Landing / Slam")]
    public float shockwaveFallSpeed = 15f;
    public float slamSpeed = 24f;
    public float shockwaveRadius = 2.5f;
    public float slamShockwaveRadius = 3f;
    public float slamRadiusPerHeight = 0.3f;
    public float shockwaveKnockback = 10f;
    public float slamRecovery = 0.25f;

    [Header("Melee")]
    public float inputBufferTime = 0.25f;
    [Tooltip("공격이 끝나 갈 때(후딜) 이동 입력으로 움직일 수 있는 속도")]
    public float attackMoveSpeed = 2.5f;
    [Tooltip("공격 준비 동작 동안 감속 (서서 치면 멈추고, 걸으며 치면 아래 비율까지만 줄인다)")]
    public float attackBrakeDecel = 40f;
    [Tooltip("걸으며 칠 때 준비 동작 동안 남기는 속도 비율")]
    [Range(0, 1)] public float attackWindupKeepRatio = 0.4f;
    [Tooltip("걸으며 칠 때 공격이 나가는 순간 원래 이동 속도의 이 비율만큼 더 앞으로 쏠린다")]
    [Range(0, 1)] public float attackMomentumCarry = 0.35f;
    [Tooltip("공격이 나갈 때 앞으로 쏠린 몸이 멈추는 감속 (작을수록 더 멀리 미끄러진다)")]
    public float attackLungeDecel = 16f;
    // lunge: 공격이 나가는 순간 무게와 관성으로 몸이 앞으로 쏠리는 속도
    public AttackData[] axeCombo =
    {
        new() { name = "Axe 1", windup = 0.14f, active = 0.08f, recovery = 0.22f, damage = 1, knockback = new(4f, 2f), boxOffset = new(1.1f, 1f), boxSize = new(1.6f, 1.2f), lunge = 3.5f, hitStop = 0.05f, shake = 0.08f },
        new() { name = "Axe 2", windup = 0.14f, active = 0.08f, recovery = 0.24f, damage = 1, knockback = new(5f, 3f), boxOffset = new(1.1f, 1f), boxSize = new(1.6f, 1.2f), lunge = 3.5f, hitStop = 0.05f, shake = 0.1f },
        new() { name = "Axe 3", windup = 0.26f, active = 0.10f, recovery = 0.40f, damage = 3, knockback = new(12f, 6f), boxOffset = new(1.3f, 1f), boxSize = new(2.0f, 1.6f), lunge = 5.5f, hitStop = 0.1f, shake = 0.25f },
    };
    public AttackData[] shieldCombo =
    {
        new() { name = "Shield Bash", windup = 0.10f, active = 0.08f, recovery = 0.20f, damage = 1, knockback = new(8f, 2f), boxOffset = new(0.9f, 1f), boxSize = new(1.0f, 1.4f), lunge = 4.5f, hitStop = 0.04f, shake = 0.1f },
        new() { name = "Shield Slam", windup = 0.18f, active = 0.10f, recovery = 0.35f, damage = 2, knockback = new(14f, 5f), boxOffset = new(1.0f, 1f), boxSize = new(1.2f, 1.6f), lunge = 6f, hitStop = 0.08f, shake = 0.2f },
    };

    [Header("Axe")]
    public float throwWindup = 0.1f;
    public float throwRecovery = 0.15f;
    [Tooltip("사슬을 움켜쥐고 몸을 젖히는 예비 동작 시간 (E/Q 공통)")]
    public float yankWindup = 0.08f;
    [Tooltip("E: 포물선 최고점이 (출발점과 발판 중 높은 쪽)보다 이만큼 위. 최고점에서 발판 위로 떨어진다")]
    public float pullArcHeight = 0.8f;
    [Tooltip("Q: 당긴 순간의 속도 배율 (점점 1로)")]
    public float yankBoost = 1.45f;
    public float yankBoostTime = 0.25f;
    [Header("Ledge Grab (가장자리 잡고 올라가기)")]
    [Tooltip("매달릴 때 발이 모서리보다 이만큼 아래")]
    public float ledgeHangDrop = 1.5f;
    public float ledgeHangTime = 0.1f;
    public float ledgeClimbTime = 0.28f;
    [Tooltip("벽에 박혔을 때 벽 꼭대기가 발에서 이 높이 안이면 가장자리를 잡고 올라갈 수 있다")]
    public float ledgeReach = 2.4f;
    float pullFlightTime;

    [Header("Axe Dash (박힌 도끼로 돌진)")]
    public float axeDashSpeed = 24f;
    public float axeDashMaxTime = 1f;
    public float wallImpactRadius = 2.2f;
    public float wallImpactKnockback = 10f;
    [Tooltip("부서지지 않는 벽에 몸이 파고드는 깊이 (몸 너비 대비)")]
    [Range(0, 0.5f)] public float wallEmbedDepth = 0.25f;
    [Tooltip("박힌 뒤 이 시간이 지나야 빠져나올 수 있다 (충돌 직후 입력으로 바로 빠지는 것 방지)")]
    public float wallStickMinTime = 0.15f;
    [Tooltip("벽에서 몸을 뽑아내는 데 걸리는 시간")]
    public float wallExitTime = 0.18f;
    [Tooltip("벽을 부순 뒤 남는 속도 비율 (돌진 속도 대비)")]
    public float breakThroughSpeedRatio = 0.6f;
    [Tooltip("벽을 부순 뒤 관성으로 미끄러지는 시간 (이동안 감속이 약하다)")]
    public float breakThroughSlideTime = 0.45f;
    public float momentumDecel = 10f;

    [Header("Respawn")]
    public float killY = -12f;
    public Vector3 respawnPoint;

    public PlayerState State => state;
    public int Facing { get; private set; } = 1;
    public bool Grounded => grounded;
    public bool ThrowHeld { get; private set; }
    public float ChargeLevel => Mathf.Clamp01((Mathf.Abs(rb.linearVelocity.x) - walkSpeed) / (chargeMaxSpeed - walkSpeed));
    public float SuperJumpLevel => state == PlayerState.SuperJumpCharge ? SuperJumpT : 0f;
    public string CurrentAttackName => state == PlayerState.Attack && curAttack != null ? curAttack.name : "-";

    /// <summary>자동 테스트/연출용 입력. 설정되어 있으면 키보드 대신 사용한다.
    /// jumpHeld/throwHeld/aimHeld는 누르고 있는 상태, 나머지 버튼은 한 번 읽히면 자동으로 꺼진다.
    /// aimPoint: 마우스 대신 쓸 조준 지점(월드 좌표). (0,0)이면 바라보는 방향으로 조준한다.</summary>
    public struct ScriptedInput
    {
        public float move;
        public bool up, charge, jumpHeld, throwHeld, aimHeld, shieldHeld, attack, pull, axeDash, slam, shieldSwitch;
        public Vector2 aimPoint;
    }
    [System.NonSerialized] public ScriptedInput? scripted;

    [Header("Mouse Aim (마우스 조준)")]
    [Tooltip("켜면: 좌클릭 평타 / Ctrl 조준 모드 + 좌클릭 홀드로 도끼 던지기, 평타와 던지기 모두 마우스 방향.\n" +
             "끄면: 예전 조작 (J/좌클릭 평타는 바라보는 방향, K/우클릭 던지기, W 누르면 위로 던지기)")]
    public bool useMouseAim = true;
    [Tooltip("조준선 길이")]
    public float aimLineLength = 3f;

    /// <summary>Ctrl을 누르고 있는 조준 모드 (카메라가 마우스 쪽으로 옮겨 간다).</summary>
    public bool AimMode { get; private set; }
    /// <summary>마우스(조준 지점)를 향하는 방향. 마우스가 너무 가까우면 바라보는 방향.</summary>
    public Vector2 AimDir
    {
        get
        {
            Vector2 d = aimPoint - AimOrigin;
            return d.sqrMagnitude > 0.09f ? d.normalized : new Vector2(Facing, 0f);
        }
    }
    Vector2 AimOrigin => (Vector2)transform.position + new Vector2(0f, 1.05f);
    /// <summary>지금 조준하고 있는 지점 (월드 좌표).</summary>
    public Vector2 AimPoint => aimPoint;
    /// <summary>조준 모드에서 던지기를 누르고 있다: 날아가는 도끼가 마우스를 따라 방향을 튼다.</summary>
    public bool SteeringAxe => useMouseAim && AimMode && ThrowHeld && hasAimPoint;
    Vector2 aimPoint;
    bool hasAimPoint;
    Camera cachedCam;

    Rigidbody2D rb;
    Collider2D col;
    PlayerState state;
    Color baseColor;
    float defaultGravity;
    float Gravity => Mathf.Abs(Physics2D.gravity.y) * defaultGravity;
    LayerMask EnemyMask => hittableMask & ~groundMask;

    // input
    float moveInput;
    bool upHeld, chargeHeld, jumpHeld;
    float jumpPressedTime = -10f, attackPressedTime = -10f;
    bool throwLatch, pullLatch, axeDashLatch, slamLatch;

    // ground / air
    bool grounded;
    float lastGroundedTime = -10f;
    float maxFallSpeed;
    float apexY;

    // state data
    float stateTimer;
    int chargeDir;
    readonly HashSet<Component> hitSet = new();
    float momentumTimer;
    float momentumDecelNow; // 관성 구간 동안 쓰는 감속 (도끼 돌진 벽 파괴 / 관성 돌진 벽 파괴가 각자 정한다)
    int pushingCount; // 관성 돌진 중 밀고 있는 적 수 (가속 저항)
    int impactDirX;
    Vector2 stickFlushPos, stickNormal, exitFrom;
    SpriteRenderer[] sortedRenderers;
    int[] baseSortingOrders;
    AttackData curAttack;
    int comboIndex;
    bool actionDone;
    Vector2 pullTarget;
    Vector2 dashTarget, dashNormal;
    bool slamLanded;
    bool wasPlowing;

    float SuperJumpT => Mathf.Clamp01((stateTimer - superJumpTapTime) / Mathf.Max(0.01f, superJumpChargeTime - superJumpTapTime));

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        defaultGravity = rb.gravityScale;
        baseColor = body ? body.color : Color.gray;
        respawnPoint = transform.position;
    }

    // ───────────────────────── Input ─────────────────────────
    void Update()
    {
        bool prevJump = jumpHeld, prevThrow = ThrowHeld, prevShield = ShieldHeld;
        bool attackPressed = false, pullPressed = false, dashPressed = false, slamPressed = false, switchPressed = false, throwNow, jumpNow, shieldNow;

        if (scripted.HasValue)
        {
            var s = scripted.Value;
            moveInput = Mathf.Clamp(s.move, -1f, 1f);
            upHeld = s.up;
            chargeHeld = s.charge;
            jumpNow = s.jumpHeld;
            throwNow = s.throwHeld;
            AimMode = useMouseAim && s.aimHeld;
            hasAimPoint = s.aimPoint != Vector2.zero;
            aimPoint = hasAimPoint ? s.aimPoint : AimOrigin + new Vector2(Facing, 0f) * 5f;
            attackPressed = s.attack;
            pullPressed = s.pull;
            dashPressed = s.axeDash;
            slamPressed = s.slam;
            shieldNow = s.shieldHeld;
            switchPressed = s.shieldSwitch;
            s.attack = s.pull = s.axeDash = s.slam = s.shieldSwitch = false;
            scripted = s;
        }
        else
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            var mouse = Mouse.current;

            moveInput = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveInput -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveInput += 1f;
            upHeld = kb.wKey.isPressed || kb.upArrowKey.isPressed;
            chargeHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            jumpNow = kb.spaceKey.isPressed;
            if (useMouseAim)
            {
                // 좌클릭 = 평타, Ctrl = 조준 모드, 조준 모드에서 좌클릭 홀드 = 도끼 던지기(떼면 회수). 우클릭은 비워 둔다.
                bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
                bool lmbHeld = mouse != null && mouse.leftButton.isPressed;
                bool lmbPressed = mouse != null && mouse.leftButton.wasPressedThisFrame;
                AimMode = ctrl;
                throwNow = kb.kKey.isPressed || (ctrl && lmbHeld);
                attackPressed = kb.jKey.wasPressedThisFrame || (!ctrl && lmbPressed);
                shieldNow = mouse != null && mouse.rightButton.isPressed; // 우클릭: 짧게 패링, 누르고 있으면 가드
                UpdateMouseAimPoint(mouse);
            }
            else
            {
                // 예전 조작
                AimMode = false;
                throwNow = kb.kKey.isPressed || (mouse != null && mouse.rightButton.isPressed);
                attackPressed = kb.jKey.wasPressedThisFrame || (mouse != null && mouse.leftButton.wasPressedThisFrame);
                shieldNow = false; // 예전 조작에서는 우클릭이 던지기라 방패는 쓰지 않는다
                hasAimPoint = false;
            }
            pullPressed = kb.eKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame;
            dashPressed = kb.qKey.wasPressedThisFrame;
            slamPressed = kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame;
            switchPressed = kb.rKey.wasPressedThisFrame; // R: 방패 등 ↔ 손 (재시작은 필드 번호 키)
        }

        jumpHeld = jumpNow;
        ThrowHeld = throwNow;
        ShieldHeld = shieldNow;
        if (ShieldHeld && !prevShield) parryLatch = true;
        if (switchPressed) shieldSwitchLatch = true;
        if (jumpHeld && !prevJump) jumpPressedTime = Time.time;
        if (ThrowHeld && !prevThrow) throwLatch = true;
        if (attackPressed) attackPressedTime = Time.time;
        if (pullPressed) pullLatch = true;
        if (dashPressed) axeDashLatch = true;
        if (slamPressed) slamLatch = true;

        // 조준 모드에서는 마우스 쪽을 바라본다 (이동/점프 중에도)
        // 가드 중에도 마우스 쪽을 바라본다 (방패를 마우스 쪽으로 든다)
        if ((AimMode || (Guarding && useMouseAim && hasAimPoint)) && (state == PlayerState.Idle || state == PlayerState.Move))
        {
            float ax = aimPoint.x - transform.position.x;
            if (Mathf.Abs(ax) > 0.1f) SetFacing(ax > 0f ? 1 : -1);
        }

        UpdateVisual();
    }

    void UpdateMouseAimPoint(Mouse mouse)
    {
        if (mouse == null) { hasAimPoint = false; return; }
        if (!cachedCam) cachedCam = Camera.main;
        if (!cachedCam) { hasAimPoint = false; return; }
        Vector3 sp = mouse.position.ReadValue();
        sp.z = -cachedCam.transform.position.z;
        aimPoint = cachedCam.ScreenToWorldPoint(sp);
        hasAimPoint = true;
    }

    /// <summary>평타/던지기 방향: 마우스 조준을 쓰면 마우스 쪽, 아니면 바라보는 방향.</summary>
    Vector2 ActionDir => useMouseAim && hasAimPoint ? AimDir : new Vector2(Facing, 0f);

    // ── 조준선: 조준 모드에서 도끼를 들고 있을 때 손에서 마우스 쪽으로 점선 ──
    readonly List<SpriteRenderer> aimDots = new();

    void LateUpdate()
    {
        bool show = AimMode && axe && axe.State == AxeState.Held && state != PlayerState.WallStick && state != PlayerState.WallExit;
        const int dotCount = 7;
        while (aimDots.Count < dotCount)
        {
            var sr = Effects.Quad(Vector2.zero, new Vector2(0.12f, 0.12f), new Color(1f, 0.9f, 0.6f, 0.7f), 12);
            sr.name = "AimDot";
            sr.transform.SetParent(transform, true);
            aimDots.Add(sr);
        }
        Vector2 from = hand ? (Vector2)hand.position : AimOrigin;
        Vector2 dir = ActionDir;
        for (int i = 0; i < aimDots.Count; i++)
        {
            aimDots[i].enabled = show;
            if (!show) continue;
            float t = (i + 1f) / dotCount;
            aimDots[i].transform.position = from + dir * (aimLineLength * t);
            aimDots[i].transform.localScale = new Vector3(0.12f, 0.12f, 1f) * (1.2f - 0.5f * t);
        }
    }

    void UpdateVisual()
    {
        if (body)
            body.color = ShieldBodyTint(state == PlayerState.Charge ? Color.Lerp(baseColor, chargeColor, ChargeLevel) : baseColor);
        UpdateShieldVisual();
        if (visual)
        {
            if (state == PlayerState.WallStick || state == PlayerState.WallExit)
            {
                // 벽에 박혀 있는 동안은 벽 쪽을 바라본 채 고정 (빠져나올 때 살짝 떨린다)
                float jitter = state == PlayerState.WallExit ? Random.Range(-0.04f, 0.04f) : 0f;
                visual.localScale = new Vector3(impactDirX, 1f, 1f);
                visual.localPosition = new Vector3(jitter, 0f, 0f);
                return;
            }
            if (YankWindingUp)
            {
                // 사슬을 움켜쥐고 몸을 뒤로 젖힌다
                visual.localScale = new Vector3(Facing * 1.06f, 0.9f, 1f);
                visual.localPosition = new Vector3(-Facing * 0.12f, 0f, 0f);
                return;
            }
            // 슈퍼 점프를 모으는 동안 웅크린다
            float squash = state == PlayerState.SuperJumpCharge ? 1f - 0.25f * SuperJumpT : 1f;
            visual.localScale = new Vector3(Facing, squash, 1f);
            visual.localPosition = Vector3.zero;
        }
    }

    // ───────────────────────── Physics / State ─────────────────────────
    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        momentumTimer -= dt;
        UpdateGrounded();
        ShieldUpdate(dt);

        switch (state)
        {
            case PlayerState.Idle:
            case PlayerState.Move:
                Locomotion(dt);
                TryStartActions();
                break;
            case PlayerState.Charge: ChargeUpdate(dt); break;
            case PlayerState.SuperJumpCharge: SuperJumpChargeUpdate(dt); break;
            case PlayerState.Attack: AttackUpdate(dt); break;
            case PlayerState.Throw: ThrowUpdate(dt); break;
            case PlayerState.Pull: PullUpdate(dt); break;
            case PlayerState.AxeDash: AxeDashUpdate(dt); break;
            case PlayerState.WallStick: WallStickUpdate(dt); break;
            case PlayerState.WallExit: WallExitUpdate(dt); break;
            case PlayerState.LedgeClimb: LedgeClimbUpdate(dt); break;
            case PlayerState.Slam: SlamUpdate(dt); break;
        }

        throwLatch = pullLatch = axeDashLatch = slamLatch = parryLatch = shieldSwitchLatch = false;

        // 돌진 중에는 적과 몸이 부딪혀 멈추지 않고, 휘말린 적을 몸 앞에 모아 밀고 간다.
        // 돌진이 끝나는 순간(부딪힘/멈춤/끊김) 남은 적을 25도로 날린다.
        bool plowing = state == PlayerState.Charge || state == PlayerState.Pull || state == PlayerState.AxeDash;
        if (wasPlowing && !plowing) EndPlow();
        wasPlowing = plowing;
        rb.excludeLayers = plowing ? EnemyMask : (LayerMask)0;

        if (transform.position.y < killY) Respawn();
    }

    void UpdateGrounded()
    {
        Bounds b = col.bounds;
        var hit = Physics2D.BoxCast(new Vector2(b.center.x, b.min.y + 0.05f), new Vector2(b.size.x * 0.9f, 0.05f),
            0f, Vector2.down, 0.08f, groundMask);
        bool now = hit.collider && rb.linearVelocity.y <= 0.1f;

        if (!grounded)
        {
            maxFallSpeed = Mathf.Max(maxFallSpeed, -rb.linearVelocity.y);
            apexY = Mathf.Max(apexY, transform.position.y);
        }
        if (now && !grounded) OnLand();
        if (!now && grounded) apexY = transform.position.y; // 땅을 떠난 순간부터 최고점 추적
        grounded = now;
        if (grounded) lastGroundedTime = Time.time;
    }

    void OnLand()
    {
        bool slam = state == PlayerState.Slam;
        float dropHeight = Mathf.Max(0f, apexY - transform.position.y);
        if (slam)
            Shockwave(slamShockwaveRadius + slamRadiusPerHeight * dropHeight, HitType.Slam, dropHeight);
        else if (maxFallSpeed >= shockwaveFallSpeed)
            Shockwave(shockwaveRadius, HitType.Shockwave, dropHeight);

        maxFallSpeed = 0f;
        apexY = transform.position.y;
        if (slam)
        {
            slamLanded = true;
            stateTimer = 0f;
        }
    }

    void Locomotion(float dt)
    {
        float target = moveInput * walkSpeed * GuardMoveMultiplier;
        float accel = grounded ? (Mathf.Abs(target) > 0.01f ? groundAccel : groundDecel) : airAccel;
        // 벽을 부순 직후: 관성으로 밀려 나간다. 끝까지 같은 감속으로 부드럽게 멈춘다
        // (걷기 속도 아래에서 일반 정지 감속으로 바뀌면 마지막에 뚝 멈추는 느낌이 난다)
        // (멈춘 뒤 다시 걷기 시작할 때는 평소대로 가속)
        if (momentumTimer > 0f && grounded && Mathf.Abs(rb.linearVelocity.x) > Mathf.Abs(target)) accel = momentumDecelNow;
        float vx = Mathf.MoveTowards(rb.linearVelocity.x, target, accel * dt);
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        // 조준 모드와 가드 중에는 마우스 쪽을 본다 (마우스 조준을 끄면 가드 중에도 이동 방향)
        if (moveInput != 0f && !AimMode && !(Guarding && useMouseAim && hasAimPoint)) SetFacing((int)Mathf.Sign(moveInput));
        state = Mathf.Abs(vx) > 0.1f ? PlayerState.Move : PlayerState.Idle;
        if (!Guarding) TryJump(true); // 가드 중에는 점프 불가
    }

    /// <summary>
    /// 땅(코요테 타임 포함)에서만 점프. 멈춰 서 있으면 슈퍼 점프 모으기 시작, 움직이고 있으면 바로 일반 점프.
    /// </summary>
    bool TryJump(bool allowSuper)
    {
        if (Time.time - jumpPressedTime > jumpBuffer) return false;
        if (Time.time - lastGroundedTime > coyoteTime) return false;

        jumpPressedTime = -10f;
        bool standing = grounded && Mathf.Abs(moveInput) < 0.01f && Mathf.Abs(rb.linearVelocity.x) < 0.5f;
        if (allowSuper && standing && jumpHeld)
        {
            state = PlayerState.SuperJumpCharge;
            stateTimer = 0f;
            return true;
        }
        Launch(jumpVelocity);
        return true;
    }

    void Launch(float velocity)
    {
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, velocity);
        lastGroundedTime = -10f;
        if (grounded) apexY = transform.position.y;
        grounded = false;
    }

    void SuperJumpChargeUpdate(float dt)
    {
        stateTimer += dt;
        float vx = Mathf.MoveTowards(rb.linearVelocity.x, 0f, groundDecel * dt);
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        if (moveInput != 0f) SetFacing((int)Mathf.Sign(moveInput));

        if (!grounded)
        {
            state = PlayerState.Idle;
            return;
        }
        if (!jumpHeld)
        {
            // 짧게 누르면 일반 점프, 오래 누를수록 최대 높이까지
            float normalHeight = jumpVelocity * jumpVelocity / (2f * Gravity);
            float height = Mathf.Lerp(normalHeight, superJumpMaxHeight, SuperJumpT);
            state = PlayerState.Idle;
            Launch(Mathf.Sqrt(2f * Gravity * height));
            if (SuperJumpT > 0.5f) CameraRig.Shake(0.1f * SuperJumpT, 0.12f);
        }
    }

    void TryStartActions()
    {
        // 방패 전환 동작 동안은 무방비: 다른 행동을 시작하지 않는다 (패링은 ShieldUpdate가 따로 받는다)
        if (ShieldSwitching) return;
        if (shieldSwitchLatch) { StartShieldSwitch(); return; }
        if (slamLatch && !grounded) { StartSlam(); return; }
        if (Time.time - attackPressedTime <= inputBufferTime) { StartAttack(0); return; }
        if (throwLatch)
        {
            if (axe.State == AxeState.Held) StartThrow();
            else axe.Recall();
            return;
        }
        // E(발판 서기)는 사슬이 지형에 걸려 관절이 생기면 쓸 수 없다 (Q로 관절까지 날아가야 한다)
        // 바닥/천장에 박힌 도끼에는 E, Q가 반응하지 않는다 (벽에 박힌 도끼만 발판과 돌진 대상이 된다)
        if (pullLatch && axe.IsStuckInWall && axe.JointCount == 0) { StartPull(); return; }
        if (axeDashLatch && axe.IsStuckInWall) { StartAxeDash(); return; }
        if (chargeHeld && grounded && moveInput != 0f && !Guarding) StartCharge(); // 가드 중에는 관성 돌진 불가
    }

    void SetFacing(int dir)
    {
        if (dir == 0) return;
        Facing = dir;
    }

    // ───────────────────────── Plow (관성 돌진 / 도끼 돌진 / 발판 오르기 공통) ─────────────────────────
    // 규칙
    // 1) 돌진에 휘말린 적은 처음 한 번만 데미지를 받는다. 이 데미지로는 죽지 않는다(체력 1 남김).
    // 2) 휘말린 적은 날려 보내지 않고 몸 앞에 붙여 끝까지 밀고 간다.
    // 3) 줄(플레이어 → 적 → 적 → … → 벽)의 맨 앞이 이번 돌진으로 부술 수 없는 벽에 막히면
    //    적끼리 충돌이 사라지며 벽 쪽으로 포개지고, 플레이어가 더미에 닿는 순간 한꺼번에 압사한다.
    // 4) 돌진이 끝나면(부딪힘 / 중간에 멈춤 / 끊김) 남은 적을 돌진 방향에서 25도 위로 날린다.
    //    날아가다 벽에 부딪히면 죽고, 평지에 착지하면 남은 체력으로 산다(EnemyDummy.LaunchFlying).
    [Header("Plow (돌진에 휘말린 적)")]
    [Tooltip("돌진에 처음 휘말릴 때 한 번 주는 데미지 (죽이지는 않는다)")]
    public int plowDamage = 2;
    [Tooltip("돌진이 끝날 때 적을 날리는 각도 (돌진 방향 기준 위쪽)")]
    public float plowLaunchAngle = 30f;
    [Tooltip("날리는 속도 = 돌진 속도 × 이 값 (최소/최대 사이로 제한)")]
    public float plowLaunchSpeedScale = 1.3f;
    public float plowLaunchMinSpeed = 10f;
    public float plowLaunchMaxSpeed = 22f;

    [Header("Crush (압사)")]
    [Tooltip("적 뒤 벽까지 이 거리 안이면 벽 근처로 본다")]
    public float carryRange = 1.5f;
    [Tooltip("적과 벽 사이가 이 거리 이하로 좁아지면 벽에 끼었다고 본다")]
    public float crushGap = 0.35f;

    readonly List<EnemyDummy> chainBuf = new();
    readonly List<EnemyDummy> boxBuf = new();
    readonly HashSet<EnemyDummy> carried = new();   // 이번 돌진에 휘말린 적
    int plowDirX = 1;
    float plowSpeed;
    bool plowCanBreak;

    void BeginPlow(int dirX, bool canBreakWalls)
    {
        carried.Clear();
        ClearCompress();
        plowDirX = dirX;
        plowCanBreak = canBreakWalls;
        plowSpeed = 0f;
        plowBrokeWall = false;
    }

    /// <summary>이 벽이 이번 돌진을 막는가 (부술 수 있는 벽이면 막지 않는다).</summary>
    bool IsBlockingWall(Collider2D wall)
    {
        if (!wall) return false;
        if (plowCanBreak && wall.TryGetComponent(out Breakable br) && br.Accepts(HitType.Charge)) return false;
        return true;
    }

    /// <summary>first부터 앞쪽으로 맞닿은 적을 따라간다. 마지막 적이 막는 벽에 끼어 있으면 pinned.</summary>
    List<EnemyDummy> BuildChain(EnemyDummy first, int dirX, out bool pinned)
    {
        chainBuf.Clear();
        pinned = false;
        var cur = first;
        for (int i = 0; i < 16 && cur; i++)
        {
            chainBuf.Add(cur);
            float wall = cur.WallDistance(dirX, groundMask, carryRange, out Collider2D wallCol);
            if (wall <= crushGap && IsBlockingWall(wallCol)) { pinned = true; break; }
            var next = cur.NextEnemyAhead(dirX, EnemyMask, crushGap, out _);
            if (!next || chainBuf.Contains(next)) break;
            cur = next;
        }
        return chainBuf;
    }

    /// <summary>줄 전체를 동시에 압사. 히트스톱/흔들림은 한 번만.</summary>
    int CrushChain(List<EnemyDummy> chain, int dirX)
    {
        int count = 0;
        foreach (var e in chain)
        {
            if (!e || !e.Alive) continue;
            e.Crush(dirX, false);
            count++;
        }
        if (count > 0)
        {
            CameraRig.HitStop(0.12f + 0.02f * Mathf.Min(count, 4));
            CameraRig.Shake(0.5f + 0.05f * Mathf.Min(count, 4), 0.35f);
        }
        return count;
    }

    /// <summary>상자 안의 살아 있는 적을 플레이어에게 가까운 순서로.</summary>
    List<EnemyDummy> EnemiesInBox(Vector2 center, Vector2 size, int dirX)
    {
        boxBuf.Clear();
        foreach (var c in Physics2D.OverlapBoxAll(center, size, 0f, EnemyMask))
            if (c.TryGetComponent(out EnemyDummy e) && e.Alive && !boxBuf.Contains(e)) boxBuf.Add(e);
        boxBuf.Sort((a, b) => (a.transform.position.x * dirX).CompareTo(b.transform.position.x * dirX));
        return boxBuf;
    }

    /// <summary>몸 앞쪽 가장자리보다 뒤에 있으면 앞으로 끌어다 붙인다. 벽/앞 적과 겹치지 않는 만큼만.</summary>
    bool PullInFront(EnemyDummy e, int dirX, float frontX, Vector2 velocity)
    {
        float wantX = frontX + dirX * e.HalfWidth;
        float behind = (wantX - e.transform.position.x) * dirX;
        if (behind <= 0f) return false;
        float free = e.FreeDistance(dirX, groundMask, EnemyMask, carryRange);
        e.PushAhead(e.transform.position.x + dirX * Mathf.Min(behind, free), velocity);
        return true;
    }

    /// <summary>처음 휘말린 적: 한 번만 데미지 (죽이지 않는다).</summary>
    bool Catch(EnemyDummy e)
    {
        if (!carried.Add(e)) return false;
        e.Damage(plowDamage, true);
        return true;
    }

    /// <summary>
    /// 돌진 한 스텝: 앞의 적을 휘말리게 하고 몸 앞에서 밀고 간다.
    /// - 맞닿아 밀리는 적들은 앞 적에 바짝 붙여 줄로 쌓는다 (사이에 틈이 생기지 않게).
    /// - 밀리던 적이 막는 벽에 닿는 순간, 그 적은 다른 모든 적과의 충돌이 사라진다.
    ///   뒤의 적은 그 적을 지나쳐 벽에 닿고, 그 적도 충돌이 사라진다 → 벽 앞에 겹겹이 쌓인다.
    /// - 플레이어가 더미에 닿으면 한꺼번에 압사.
    /// 반환값: 지금 밀고 있는 적 수 (가속 저항 계산용).
    /// </summary>
    int PlowStep(Vector2 dir, float speed)
    {
        int dirX = dir.x >= 0f ? 1 : -1;
        plowDirX = dirX;
        plowSpeed = speed;
        if (Mathf.Abs(dir.x) > 0.5f) DropEnemiesBehind(dirX); // 거의 수직으로 날 때는 좌우 앞뒤를 가리지 않는다
        Bounds b = col.bounds;
        float frontX = b.center.x + dirX * b.extents.x;
        // 몸 중심부터 몸통 앞면(+약간)까지 덮는 상자: 도끼 끝이 아니라 몸이 닿은 적부터 밀린다
        Vector2 boxCenter = new(b.center.x + dirX * (b.extents.x + plowContactMargin) * 0.5f, b.center.y);
        Vector2 boxSize = new(b.extents.x + plowContactMargin, b.size.y);
        // 위로 튀지 않도록 수평 속도로만 민다
        Vector2 carryVel = new(dirX * Mathf.Max(speed * Mathf.Abs(dir.x), walkSpeed) * 1.05f, 0f);

        var list = EnemiesInBox(boxCenter, boxSize, dirX);
        if (list.Count == 0)
        {
            PinCarriedAtWall(dirX);
            UpdateCompress(dirX);
            return 0;
        }

        bool caughtNew = false;
        foreach (var e in list) caughtNew |= Catch(e);

        // 몸 앞에서부터 맞닿은 적들의 줄
        var chain = BuildChain(list[0], dirX, out _);
        foreach (var e in chain) if (e.Alive) caughtNew |= Catch(e);

        // 벽에 닿은 적은 다른 적과의 충돌이 사라지며 벽 앞에 쌓인다
        PinCarriedAtWall(dirX);

        int pushing = chain.Count;
        foreach (var e in list)
        {
            if (!chain.Contains(e)) pushing++;
            if (compressing.Contains(e)) continue;
            if (!PullInFront(e, dirX, frontX, carryVel)) e.Carry(carryVel);
        }

        // 줄째로 밀기: 앞 적에 바짝 붙여 쌓는다 (벽 앞 더미에 들어간 적은 건너뛴다 → 뒤 적이 지나쳐 간다)
        EnemyDummy prev = null;
        foreach (var e in chain)
        {
            if (!e.Alive) continue;
            if (compressing.Contains(e)) { prev = null; continue; }
            if (prev != null)
            {
                float want = prev.transform.position.x + dirX * (prev.HalfWidth + e.HalfWidth);
                float delta = (want - e.transform.position.x) * dirX; // >0: 겹침(밀어냄), <0: 틈(당겨 붙임)
                if (Mathf.Abs(delta) > 0.01f)
                {
                    float wallFree = e.WallDistance(dirX, groundMask, carryRange * 2f);
                    float move = Mathf.Min(delta, wallFree);
                    e.PushAhead(e.transform.position.x + dirX * move, carryVel);
                }
                else e.Carry(carryVel);
            }
            else if (!list.Contains(e)) e.Carry(carryVel);
            prev = e;
        }

        UpdateCompress(dirX);

        if (caughtNew)
        {
            CameraRig.HitStop(0.04f);
            CameraRig.Shake(0.15f, 0.12f);
        }
        return pushing;
    }

    // ── 벽 앞 더미: 벽에 닿은 적은 다른 적과의 충돌이 사라지고 벽 앞에 겹겹이 쌓인다 ──
    readonly HashSet<EnemyDummy> compressing = new();

    Collider2D pileWall;      // 더미가 쌓인 벽
    bool plowBrokeWall;       // 이번 스텝에 더미 너머 벽을 부쉈다 (관성 돌진 감속용)

    /// <summary>
    /// 휘말린 적 가운데 벽에 닿은 적을 더미에 넣는다 (다른 적과 충돌 끔).
    /// 부서지는 벽 앞에도 쌓는다: 적이 벽에 막혀 플레이어 몸 뒤로 밀려나지 않게. 플레이어가 더미에 닿는 순간
    /// 막는 벽이면 압사, 이번 돌진으로 부술 수 있는 벽이면 벽을 부수고 적을 계속 밀고 간다(UpdateCompress).
    /// </summary>
    void PinCarriedAtWall(int dirX)
    {
        foreach (var e in carried)
        {
            if (!e || !e.Alive || compressing.Contains(e)) continue;
            float wall = e.WallDistance(dirX, groundMask, carryRange, out Collider2D wallCol);
            if (wall <= crushGap && wallCol) AddToCompress(e, wallCol);
        }
    }

    void AddToCompress(EnemyDummy e, Collider2D wall)
    {
        if (!e || !e.Alive || !compressing.Add(e)) return;
        if (!pileWall || !pileWall.gameObject.activeInHierarchy) pileWall = wall;
        e.SetEnemyCollision(false);
    }

    /// <summary>몸보다 뒤로 빠진 적은 더 이상 휘말린 적이 아니다 (돌진이 끝날 때 날리지 않는다).</summary>
    void DropEnemiesBehind(int dirX)
    {
        float centerX = col.bounds.center.x;
        carried.RemoveWhere(e =>
        {
            if (!e || !e.Alive) return true;
            if ((e.transform.position.x - centerX) * dirX >= 0f) return false;
            if (compressing.Remove(e)) e.SetEnemyCollision(true);
            return true;
        });
    }

    float PileWidth()
    {
        float w = 0f;
        foreach (var e in compressing) if (e) w = Mathf.Max(w, e.HalfWidth * 2f);
        return w;
    }

    /// <summary>더미의 적들을 벽에 붙여 둔다. 플레이어가 더미에 닿으면 한꺼번에 압사. 압사했으면 true.</summary>
    bool UpdateCompress(int dirX)
    {
        if (compressing.Count == 0) return false;
        compressing.RemoveWhere(e => !e || !e.Alive);
        if (compressing.Count == 0) { ClearCompress(); return false; }

        foreach (var e in compressing)
        {
            float w = e.WallDistance(dirX, groundMask, carryRange * 2f);
            if (w > 0.01f && !float.IsInfinity(w)) e.PushAhead(e.transform.position.x + dirX * w, Vector2.zero);
            else e.Carry(Vector2.zero);
        }

        // 플레이어 → 더미 → 벽으로 끼는 순간: 막는 벽이면 한꺼번에 압사,
        // 이번 돌진으로 부술 수 있는 벽이면(관성 돌진) 더미째 벽을 부수고 적은 계속 밀고 간다
        float pile = PileWidth();
        if (PlayerWallDistance(dirX, pile + carryRange) <= pile + crushGap)
        {
            if (pileWall && pileWall.gameObject.activeInHierarchy && !IsBlockingWall(pileWall))
            {
                BreakPileWall();
                return false;
            }
            CrushPile(dirX);
            return true;
        }
        return false;
    }

    void BreakPileWall()
    {
        if (pileWall.TryGetComponent(out Breakable br) && hitSet.Add(br))
            br.TakeHit(new HitInfo { damage = 99, type = HitType.Charge, point = pileWall.bounds.center, power = ChargeLevel });
        plowBrokeWall = true;
        ClearCompress();
    }

    void CrushPile(int dirX)
    {
        chainBuf.Clear();
        foreach (var e in compressing) if (e && e.Alive) chainBuf.Add(e);
        CrushChain(chainBuf, dirX);
        ClearCompress();
    }

    /// <summary>더미 해제: 살아 있는 적은 다른 적과의 충돌을 되살린다.</summary>
    void ClearCompress()
    {
        foreach (var e in compressing)
            if (e && e.Alive) e.SetEnemyCollision(true);
        compressing.Clear();
        pileWall = null;
    }

    /// <summary>플레이어 몸 앞쪽에서 벽까지의 거리.</summary>
    float PlayerWallDistance(int dirX, float maxDistance) => PlayerWallDistance(dirX, maxDistance, out _);

    /// <summary>플레이어 몸 앞쪽에서 벽까지의 거리와 그 벽. 한쪽 방향 발판(도끼 발판 등)은 벽으로 보지 않는다.</summary>
    float PlayerWallDistance(int dirX, float maxDistance, out Collider2D wall)
    {
        wall = null;
        Bounds b = col.bounds;
        Vector2 size = new(b.extents.x, b.size.y * 0.8f);
        float castHalf = b.extents.x * 0.5f;
        float best = float.PositiveInfinity;
        foreach (var hit in Physics2D.BoxCastAll(b.center, size, 0f, new Vector2(dirX, 0f), castHalf + maxDistance, groundMask))
        {
            if (hit.collider.usedByEffector) continue;
            float d = Mathf.Max(0f, hit.distance - castHalf);
            if (d < best) { best = d; wall = hit.collider; }
        }
        return best;
    }

    /// <summary>
    /// 돌진이 끝났다 (부딪힘 / 중간에 멈춤 / 끊김).
    /// 벽 앞에 포개져 있던 더미는 플레이어가 가까이 있으면 압사, 나머지 휘말린 적은 25도로 날린다.
    /// </summary>
    void EndPlow()
    {
        int dirX = plowDirX;
        if (compressing.Count > 0)
        {
            compressing.RemoveWhere(e => !e || !e.Alive);
            float pile = PileWidth();
            bool blocking = !pileWall || !pileWall.gameObject.activeInHierarchy || IsBlockingWall(pileWall);
            if (compressing.Count > 0 && blocking && PlayerWallDistance(dirX, pile + carryRange) <= pile + carryRange)
                CrushPile(dirX);
            else
                ClearCompress();
        }
        LaunchCarried(dirX, plowSpeed);
    }

    /// <summary>휘말린 적을 돌진 방향에서 plowLaunchAngle도 위로 날린다.</summary>
    void LaunchCarried(int dirX, float speed)
    {
        float s = Mathf.Clamp(speed * plowLaunchSpeedScale, plowLaunchMinSpeed, plowLaunchMaxSpeed);
        float rad = plowLaunchAngle * Mathf.Deg2Rad;
        Vector2 v = new Vector2(dirX * Mathf.Cos(rad), Mathf.Sin(rad)) * s;
        // 함께 날려진 적들은 날아가는 동안 서로 부딪히지 않는다 (앞 적에 막혀 벽 앞에서 힘없이 멈추지 않게)
        foreach (var e in carried)
            if (e && e.Alive) e.LaunchFlying(v, groundMask, carried);
        carried.Clear();
    }

    // ───────────────────────── Charge ─────────────────────────
    void StartCharge()
    {
        state = PlayerState.Charge;
        chargeDir = (int)Mathf.Sign(moveInput);
        SetFacing(chargeDir);
        hitSet.Clear();
        // 관성 돌진은 부서지는 벽을 부순다: 그 벽 앞에 쌓인 적은 압사하지 않고 벽째 밀고 나가 끝에 날린다
        BeginPlow(chargeDir, true);
        pushingCount = 0;
    }

    /// <summary>밀고 있는 적 수에 따른 가속 배율. 1명까지는 영향 없음, 2명부터 조금씩 느려진다.</summary>
    float ChargeAccelMultiplier(int pushing)
    {
        if (pushing <= 1) return 1f;
        return Mathf.Max(chargeMinAccelRatio, 1f / (1f + chargeResistPerEnemy * (pushing - 1)));
    }

    void ChargeUpdate(float dt)
    {
        bool keep = chargeHeld && grounded && moveInput != 0f && (int)Mathf.Sign(moveInput) == chargeDir;
        if (!keep)
        {
            // 돌진을 멈춰도 관성은 남는다 (Locomotion이 천천히 감속)
            state = PlayerState.Move;
            TryJump(false);
            return;
        }

        // 적을 밀고 있어도 돌진은 끊기지 않는다. 2명 이상이면 가속만 느려진다.
        float prevSpeed = Mathf.Abs(rb.linearVelocity.x);
        float speed = Mathf.MoveTowards(Mathf.Max(prevSpeed, walkSpeed * 0.5f), chargeMaxSpeed,
            chargeAccel * ChargeAccelMultiplier(pushingCount) * dt);
        float level = Mathf.Clamp01((speed - walkSpeed) / (chargeMaxSpeed - walkSpeed));

        Bounds b = col.bounds;
        // 몸통 앞면에 닿는 얇은 상자 (도끼 끝이 아니라 몸이 닿아야 한다)
        Vector2 frontSize = new(plowContactMargin * 2f, chargeBoxSize.y);
        Vector2 center = new(b.center.x + chargeDir * (b.extents.x + plowContactMargin), b.center.y + 0.1f);

        // 부서지는 벽: 관성 돌진으로 부딪히면 속도와 상관없이 부순다.
        // 물리 충돌로 먼저 멈추지 않도록, 이번 스텝에 닿을 벽을 미리 감지해서 부딪히기 직전에 부순다.
        float reach = Mathf.Max(prevSpeed, speed) * dt * 1.5f + plowContactMargin;
        bool broke = false;
        for (int guard = 0; guard < 4; guard++)
        {
            float d = PlayerWallDistance(chargeDir, reach, out Collider2D ahead);
            if (!ahead || d > reach || !ahead.TryGetComponent(out Breakable br) || !br.Accepts(HitType.Charge) || hitSet.Contains(br)) break;
            hitSet.Add(br);
            br.TakeHit(new HitInfo { damage = 99, type = HitType.Charge, point = center, power = level });
            broke = true;
        }
        foreach (var c in Physics2D.OverlapBoxAll(center, frontSize, 0f, groundMask)) // 이미 닿아 있는 경우
        {
            if (!c.TryGetComponent(out Breakable br) || !br.Accepts(HitType.Charge) || hitSet.Contains(br)) continue;
            hitSet.Add(br);
            br.TakeHit(new HitInfo { damage = 99, type = HitType.Charge, point = center, power = level });
            broke = true;
        }
        if (broke)
        {
            // 벽을 부수며 속도가 60%로 떨어진다. 계속 누르고 있으면 다시 가속,
            // 손을 떼면 그 속도에서 빠르게 줄며 관성으로 밀려 나간다.
            speed = Mathf.Max(prevSpeed, speed) * chargeBreakSpeedRatio;
            momentumTimer = chargeBreakSlideTime;
            momentumDecelNow = chargeBreakSlideDecel;
        }

        // 부서지지 않는 벽: 충분히 빠르면 몸이 벽에 박힌다
        float wallDist = PlayerWallDistance(chargeDir, prevSpeed * dt * 2f + 0.1f, out Collider2D wall);
        if (wall && prevSpeed >= chargeEmbedMinSpeed && wallDist <= prevSpeed * dt * 1.5f + 0.03f
            && !(wall.TryGetComponent(out Breakable wb) && wb.Accepts(HitType.Charge)))
        {
            ChargeWallImpact(wallDist, prevSpeed, wall);
            return;
        }

        // 적: 휘말리게 해서 몸 앞에서 밀고 간다. 관성 돌진은 부서지는 벽을 부수므로 그 벽 앞에서는 압사하지 않는다
        plowBrokeWall = false;
        pushingCount = PlowStep(new Vector2(chargeDir, 0f), speed);
        if (plowBrokeWall && !broke)
        {
            // 적 더미째 부서지는 벽을 부쉈다: 몸으로 직접 부술 때와 같이 60%로 떨어진다
            speed = Mathf.Max(prevSpeed, speed) * chargeBreakSpeedRatio;
            momentumTimer = chargeBreakSlideTime;
            momentumDecelNow = chargeBreakSlideDecel;
        }

        rb.linearVelocity = new Vector2(chargeDir * speed, rb.linearVelocity.y);

        if (TryJump(false)) { state = PlayerState.Move; return; }
        if (Time.time - attackPressedTime <= inputBufferTime) StartAttack(0);
    }

    // ───────────────────────── Melee ─────────────────────────
    AttackData[] CurrentCombo => axe.State == AxeState.Held ? axeCombo : shieldCombo;

    void StartAttack(int index)
    {
        var set = CurrentCombo;
        comboIndex = Mathf.Clamp(index, 0, set.Length - 1);
        curAttack = set[comboIndex];
        TryUseParrySlash(); // 근접 패링 직후의 다음 공격은 패링 베기
        state = PlayerState.Attack;
        stateTimer = 0f;
        actionDone = false;
        attackPressedTime = -10f;
        if (useMouseAim && hasAimPoint)
        {
            // 마우스 쪽을 바라보고, 공격 방향(각도)은 시작할 때 고정한다
            attackAim = AimDir;
            if (Mathf.Abs(attackAim.x) > 0.05f) SetFacing(attackAim.x > 0f ? 1 : -1);
        }
        else
        {
            if (moveInput != 0f) SetFacing((int)Mathf.Sign(moveInput));
            attackAim = new Vector2(Facing, 0f);
        }
        // 앞으로 걷고 있었으면 그 속도를 기억한다: 멈추지 않고 살짝 줄였다가 공격이 나갈 때 관성으로 다시 붙는다
        bool movingForward = moveInput * Facing > 0f;
        attackEntrySpeed = movingForward ? Mathf.Clamp(rb.linearVelocity.x * Facing, 0f, walkSpeed) : 0f;
    }

    float attackEntrySpeed;
    Vector2 attackAim = Vector2.right; // 이번 공격이 나가는 방향 (마우스 조준이면 마우스 쪽)

    void AttackUpdate(float dt)
    {
        var a = curAttack;
        stateTimer += dt;

        if (grounded)
        {
            float vx = rb.linearVelocity.x;
            if (!actionDone)
                // 준비: 서서 치면 멈춰 서고, 걸으며 치면 속도를 살짝만 줄인다
                vx = Mathf.MoveTowards(vx, Facing * attackEntrySpeed * attackWindupKeepRatio, attackBrakeDecel * dt);
            else
                vx = Mathf.MoveTowards(vx, moveInput * attackMoveSpeed, attackLungeDecel * dt); // 쏠린 몸이 멈춘다
            rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        }

        if (!actionDone && stateTimer >= a.windup)
        {
            actionDone = true;
            // 공격이 나가는 순간 무게와 관성으로 몸이 앞으로 쏠린다
            // 걸으며 쳤다면 원래 이동 속도의 일부가 더해져 더 대시하듯 나간다
            float forward = Mathf.Max(rb.linearVelocity.x * Facing, a.lunge + attackEntrySpeed * attackMomentumCarry);
            rb.linearVelocity = new Vector2(Facing * forward, rb.linearVelocity.y);
            DoMeleeHit(a);
        }

        float chainOpen = a.windup + a.active;
        bool buffered = Time.time - attackPressedTime <= inputBufferTime;
        if (stateTimer >= chainOpen && buffered && comboIndex + 1 < CurrentCombo.Length)
        {
            StartAttack(comboIndex + 1);
            return;
        }

        if (stateTimer >= a.windup + a.active + a.recovery)
        {
            state = PlayerState.Idle;
            comboIndex = 0;
        }
    }

    void DoMeleeHit(AttackData a)
    {
        // 공격 범위: 몸(boxOffset.y 높이)에서 공격 방향으로 boxOffset.x만큼, 그 방향 각도로 기울인 상자
        // (마우스 조준을 끄면 attackAim이 바라보는 방향이라 예전과 같다)
        Vector2 dir = attackAim;
        bool isAxe = CurrentCombo == axeCombo;
        int damage = a.damage;
        Vector2 boxOffset = a.boxOffset, boxSize = a.boxSize;
        ShieldAttackModifiers(isAxe, ref damage, ref boxOffset, ref boxSize); // 등에 멘 방패: 양손 1.5배 / 손에 든 방패: 범위 축소
        Vector2 center = (Vector2)transform.position + new Vector2(0f, boxOffset.y) + dir * boxOffset.x;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        if (dir.x < 0f) angle -= 180f; // 상자는 좌우 대칭이므로 뒤집힌 각도로 맞춘다
        if (isParrySlash)
        {
            // 패링 베기: 가늘고 긴 섬광 + 잔상
            Effects.Flash(center, new Vector2(boxSize.x, 0.12f), Color.white, 0.14f, angle);
            Effects.Flash(center, boxSize, new Color(1f, 0.95f, 0.8f, 0.5f), 0.1f, angle);
        }
        else
            Effects.Flash(center, boxSize, isAxe ? new Color(1f, 0.9f, 0.6f, 0.45f) : new Color(0.6f, 0.8f, 1f, 0.45f), 0.08f, angle);

        bool any = false;
        hitSet.Clear();
        foreach (var c in Physics2D.OverlapBoxAll(center, boxSize, angle, hittableMask))
        {
            var target = c.GetComponentInParent<IHittable>();
            if (target == null || !hitSet.Add((Component)target)) continue;
            target.TakeHit(new HitInfo
            {
                damage = damage,
                // 공격 방향으로 밀고, 조금 띄운다
                knockback = dir * a.knockback.x + Vector2.up * a.knockback.y,
                type = HitType.Melee,
                point = center,
            });
            if (!(target is Breakable)) any = true;
        }
        if (any)
        {
            CameraRig.HitStop(a.hitStop);
            CameraRig.Shake(a.shake, 0.12f);
        }
    }

    // ───────────────────────── Slam / Shockwave ─────────────────────────
    void StartSlam()
    {
        state = PlayerState.Slam;
        slamLanded = false;
        stateTimer = 0f;
        rb.linearVelocity = new Vector2(0f, -slamSpeed);
    }

    void SlamUpdate(float dt)
    {
        if (!slamLanded)
        {
            rb.linearVelocity = new Vector2(0f, Mathf.Min(rb.linearVelocity.y, -slamSpeed));
            return;
        }
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        stateTimer += dt;
        if (stateTimer >= slamRecovery) state = PlayerState.Idle;
    }

    void Shockwave(float radius, HitType type, float dropHeight)
    {
        bool slam = type == HitType.Slam;
        Vector2 c = new(transform.position.x, col.bounds.min.y);
        hitSet.Clear();
        foreach (var h in Physics2D.OverlapCircleAll(c, radius, hittableMask))
        {
            var target = h.GetComponentInParent<IHittable>();
            if (target == null || !hitSet.Add((Component)target)) continue;
            float side = Mathf.Sign(((Component)target).transform.position.x - c.x);
            if (side == 0) side = Facing;
            target.TakeHit(new HitInfo
            {
                damage = slam ? 2 : 1,
                knockback = new Vector2(side * shockwaveKnockback * 0.6f, shockwaveKnockback),
                type = type,
                point = c,
                power = dropHeight,
            });
        }
        Effects.Ring(c, radius, new Color(0.9f, 0.85f, 0.7f, 0.6f));
        CameraRig.Shake(slam ? 0.25f + 0.04f * dropHeight : 0.2f, 0.25f);
        CameraRig.HitStop(slam ? 0.08f : 0.04f);
    }

    // ───────────────────────── Axe throw / pull ─────────────────────────
    void StartThrow()
    {
        state = PlayerState.Throw;
        stateTimer = 0f;
        actionDone = false;
        if (useMouseAim && hasAimPoint)
        {
            Vector2 d = AimDir;
            if (Mathf.Abs(d.x) > 0.05f) SetFacing(d.x > 0f ? 1 : -1);
        }
        else if (moveInput != 0f) SetFacing((int)Mathf.Sign(moveInput));
    }

    void ThrowUpdate(float dt)
    {
        stateTimer += dt;
        if (grounded)
        {
            float vx = Mathf.MoveTowards(rb.linearVelocity.x, 0f, groundDecel * dt);
            rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        }
        if (!actionDone && stateTimer >= throwWindup)
        {
            actionDone = true;
            Vector2 dir;
            if (useMouseAim && hasAimPoint)
            {
                // 손에서 마우스 쪽으로 (마우스가 손에 너무 가까우면 몸 기준 조준 방향)
                Vector2 fromHand = aimPoint - (Vector2)hand.position;
                dir = fromHand.sqrMagnitude > 0.25f ? fromHand.normalized : AimDir;
            }
            else
            {
                dir = upHeld ? new Vector2(Facing, 1f) : new Vector2(Facing, 0f); // 예전 조작
            }
            axe.Throw(hand.position, dir);
        }
        if (stateTimer >= throwWindup + throwRecovery) state = PlayerState.Idle;
    }

    // ───────────────────────── 사슬 당기기 (E 발판 서기 / Q 도끼 돌진 공통) ─────────────────────────
    // 짧게 사슬을 움켜쥐고 몸을 젖히는 예비 동작 → 순간적으로 강하게 당겨 몸이 튕겨 나간다.
    bool yankLaunched;
    bool YankWindingUp => (state == PlayerState.Pull || state == PlayerState.AxeDash) && !yankLaunched;

    void YankKick(Vector2 dir)
    {
        yankLaunched = true;
        CameraRig.Shake(0.18f, 0.12f);
        CameraRig.HitStop(0.03f);
        if (Mathf.Abs(dir.x) > 0.05f) SetFacing(dir.x > 0f ? 1 : -1);
    }

    // ───────────────────────── E: 박힌 도끼 위로 튕겨 올라 발판에 서기 ─────────────────────────
    void StartPull()
    {
        state = PlayerState.Pull;
        stateTimer = 0f;
        yankLaunched = false;
        // 도착 지점: 발판 위 (발 기준). 포물선 최고점에서 이 지점으로 떨어지도록 날아간다
        pullTarget = axe.PullTarget;
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
        float dx = pullTarget.x - transform.position.x;
        SetFacing(dx >= 0f ? 1 : -1);
        BeginPlow(dx >= 0f ? 1 : -1, false);
    }

    void PullUpdate(float dt)
    {
        stateTimer += dt;
        if (axe.State != AxeState.Stuck) { EndPull(); return; }

        if (!yankLaunched)
        {
            // 예비 동작: 사슬을 움켜쥐고 버틴다
            rb.linearVelocity = Vector2.zero;
            if (stateTimer < yankWindup) return;

            // 당김: 최고점이 발판 바로 위에 오는 포물선으로 튕겨 오른다.
            // 출발 → (올라가며) 최고점 → (떨어지며) 발판 위. 최고점에서 정확히 발판 쪽으로 떨어지므로 벽을 넘어가지 않는다.
            Vector2 start = transform.position;
            float g = Mathf.Abs(Physics2D.gravity.y) * defaultGravity;
            float peak = Mathf.Max(start.y, pullTarget.y) + pullArcHeight;
            float tUp = Mathf.Sqrt(2f * (peak - start.y) / g);
            float tDown = Mathf.Sqrt(2f * (peak - pullTarget.y) / g);
            float T = tUp + tDown;
            Vector2 v = new((pullTarget.x - start.x) / T, g * tUp);
            rb.gravityScale = defaultGravity;
            rb.linearVelocity = v;
            pullFlightTime = T;
            YankKick(v);
            return;
        }

        float flight = stateTimer - yankWindup;
        Vector2 vel = rb.linearVelocity;
        if (vel.sqrMagnitude > 0.01f) PlowStep(vel.normalized, vel.magnitude);
        if ((grounded && flight > 0.08f) || flight > pullFlightTime + 0.6f) EndPull();
    }

    void EndPull()
    {
        // 휘말린 적 처리(벽 앞 더미 압사 / 나머지 날리기)는 상태가 바뀌는 순간 EndPlow가 한다
        // 착지하는 순간 옆으로 가던 속도를 없앤다: 무거운 몸이 발판 위에 쿵 하고 멈춰 선다 (벽을 넘어가지 않게)
        rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, rb.linearVelocity.y));
        rb.gravityScale = defaultGravity;
        maxFallSpeed = 0f;
        apexY = transform.position.y;
        state = PlayerState.Idle;
    }

    // ───────────────────────── Q: 박힌 도끼(또는 가장 가까운 사슬 관절)로 돌진 ─────────────────────────
    bool dashToJoint, dashLedge;
    Vector2 dashJoint; // 날아가는 대상 관절
    int ledgeInward;
    Vector2 ledgeCorner, ledgeTop;

    void StartAxeDash()
    {
        state = PlayerState.AxeDash;
        stateTimer = 0f;
        yankLaunched = false;
        Bounds b = col.bounds;
        Vector2 ext = b.extents;
        Vector2 centerOffset = (Vector2)b.center - (Vector2)transform.position;
        dashToJoint = axe.JointCount > 0;
        dashLedge = false;

        if (dashToJoint)
        {
            // 사슬이 지형 모서리에 걸려 있으면 그 관절까지만 날아간다
            Vector2 j = axe.Joints[0];
            dashJoint = j;
            var jc = axe.JointCollider(0);
            Bounds jb = jc ? jc.bounds : new Bounds(j, Vector3.zero);
            dashNormal = (j - (Vector2)b.center).normalized * -1f;
            // 관절이 지형 위쪽 모서리면 가장자리를 잡고 올라간다
            dashLedge = jc && j.y >= jb.max.y - 0.01f;
            if (dashLedge)
            {
                ledgeInward = j.x <= jb.center.x ? 1 : -1;
                ledgeCorner = new Vector2(ledgeInward > 0 ? jb.min.x : jb.max.x, jb.max.y);
                ledgeTop = new Vector2(ledgeCorner.x + ledgeInward * (ext.x + 0.15f), jb.max.y + 0.02f);
                // 매달리는 자리: 벽 옆, 손이 모서리에 닿는 높이
                dashTarget = new Vector2(ledgeCorner.x - ledgeInward * (ext.x + 0.06f), ledgeCorner.y - ledgeHangDrop);
            }
            else
            {
                // 가장자리를 잡을 수 없는 모서리(아래쪽 모서리 등): 몸 중심을 모서리에 두면 몸과 손이 지형 속에 파묻혀
                // 사슬 판정이 어긋난다. 모서리 바깥 대각선 쪽에 몸이 모서리에 닿도록 붙인다.
                Vector2 outward = jc
                    ? new Vector2(Mathf.Sign(j.x - jb.center.x), Mathf.Sign(j.y - jb.center.y))
                    : -dashNormal;
                Vector2 corner = jc ? new Vector2(outward.x > 0f ? jb.max.x : jb.min.x, outward.y > 0f ? jb.max.y : jb.min.y) : j;
                Vector2 centerTarget = corner + new Vector2(outward.x * (ext.x + 0.03f), outward.y * (ext.y + 0.03f));
                dashTarget = centerTarget - centerOffset;
            }
        }
        else
        {
            dashNormal = axe.StuckNormal;
            // 몸 중심이 도끼 높이에 오도록, 벽 표면에 몸이 딱 붙는 위치에 도착
            // (도끼 위치는 벽에서 반지름만큼 떨어진 원의 중심이므로 표면으로 되돌린다)
            Vector2 surface = (Vector2)axe.transform.position - dashNormal * axe.radius;
            Vector2 centerTarget = surface + dashNormal * (Mathf.Abs(dashNormal.x) * ext.x + Mathf.Abs(dashNormal.y) * ext.y + 0.01f);
            dashTarget = centerTarget - centerOffset;
        }

        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
        float dirX = dashTarget.x - transform.position.x;
        SetFacing(dirX >= 0f ? 1 : -1);
        // 도끼 돌진은 부서지는 벽 앞에서도 적을 더미로 쌓는다: 벽에 부딪히는 순간 적은 벽과 함께 압사하고, 벽은 부서진다
        BeginPlow(dirX >= 0f ? 1 : -1, false);
    }

    void AxeDashUpdate(float dt)
    {
        stateTimer += dt;
        if (!yankLaunched)
        {
            rb.linearVelocity = Vector2.zero;
            if (stateTimer < yankWindup) return;
            YankKick(dashTarget - (Vector2)transform.position);
        }

        // 당긴 순간이 가장 빠르고, 점점 기본 속도로 (튕겨 나가는 느낌)
        float t = stateTimer - yankWindup;
        float speed = axeDashSpeed * Mathf.Lerp(yankBoost, 1f, Mathf.Clamp01(t / yankBoostTime));
        Vector2 to = dashTarget - (Vector2)transform.position;
        bool arrived = to.magnitude <= speed * dt;
        bool blocked = t > 0.08f && rb.linearVelocity.magnitude < speed * 0.25f;
        if (arrived || blocked || t > axeDashMaxTime || axe.State != AxeState.Stuck)
        {
            if (arrived) rb.position = dashTarget;
            if (dashToJoint) ArriveAtJoint(speed);
            else WallImpact(); // 벽에 정확히 붙인 채로 충돌 처리
            return;
        }
        Vector2 dir = to.normalized;
        rb.linearVelocity = dir * speed;
        PlowStep(dir, speed);
    }

    /// <summary>사슬 관절에 도착: 그 관절은 풀리고, 위쪽 모서리면 가장자리를 잡고 올라간다.</summary>
    void ArriveAtJoint(float speed)
    {
        axe.ConsumeJointAt(dashJoint);
        maxFallSpeed = 0f;
        apexY = transform.position.y;
        if (dashLedge)
        {
            StartLedgeClimb();
            return;
        }
        rb.gravityScale = defaultGravity;
        Vector2 dir = (dashTarget - (Vector2)transform.position).sqrMagnitude > 0.0001f ? (dashTarget - (Vector2)transform.position).normalized : rb.linearVelocity.normalized;
        rb.linearVelocity = dir * speed * 0.3f;
        state = PlayerState.Idle;
    }

    // ───────────────────────── 가장자리 잡고 올라가기 (ledge grab) ─────────────────────────
    Vector2 ledgeFrom;

    void StartLedgeClimb()
    {
        state = PlayerState.LedgeClimb;
        stateTimer = 0f;
        ledgeFrom = rb.position;
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;
        SetFacing(ledgeInward);
        CameraRig.Shake(0.1f, 0.1f);
    }

    void LedgeClimbUpdate(float dt)
    {
        stateTimer += dt;
        if (stateTimer < ledgeHangTime) return; // 잠깐 매달린다
        float k = Mathf.Clamp01((stateTimer - ledgeHangTime) / ledgeClimbTime);
        // 먼저 몸을 끌어올리고(위로 빨리) 나중에 넘어간다(옆으로 늦게)
        float ky = 1f - (1f - k) * (1f - k);
        float kx = k * k;
        rb.MovePosition(new Vector2(Mathf.Lerp(ledgeFrom.x, ledgeTop.x, kx), Mathf.Lerp(ledgeFrom.y, ledgeTop.y, ky)));
        if (k >= 1f)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = defaultGravity;
            rb.linearVelocity = Vector2.zero;
            maxFallSpeed = 0f;
            apexY = ledgeTop.y;
            state = PlayerState.Idle;
        }
    }

    /// <summary>
    /// 벽을 꽝 들이받는다. 도끼는 자동 회수.
    /// - 부서지지 않는 벽: 휘말린 적(벽 앞 더미 포함)을 한꺼번에 압사하고, 몸이 벽에 박힌다.
    /// - 부서지는 벽: 벽에 몰린 적은 벽과 함께 압사하고, 벽을 부순 뒤 관성으로 계속 밀려 나간다.
    ///   (벽에서 먼 휘말린 적만 뚫린 구멍으로 날려 보낸다)
    /// 주변의 다른 적은 벽 충격파로 튕겨 낸다.
    /// </summary>
    void WallImpact()
    {
        int dirX = -dashNormal.x >= 0f ? 1 : -1; // 벽 쪽 방향
        Vector2 dashDir = -dashNormal;
        Vector2 point = axe.transform.position;
        var wallCol = axe.StuckCollider;
        Breakable wall = wallCol ? wallCol.GetComponent<Breakable>() : null;
        bool breaks = wall && wall.gameObject.activeInHierarchy && wall.Accepts(HitType.Charge);

        // 몸 앞/몸과 겹친 적도 휘말린 것으로 본다
        Bounds b = col.bounds;
        foreach (var c in Physics2D.OverlapBoxAll((Vector2)b.center + new Vector2(dirX * b.extents.x * 0.5f, 0f), new Vector2(b.size.x + 1.2f, b.size.y), 0f, EnemyMask))
            if (c.TryGetComponent(out EnemyDummy e) && e.Alive) carried.Add(e);
        foreach (var e in compressing) if (e && e.Alive) carried.Add(e);

        if (breaks)
        {
            // 벽에 몰린 적은 벽과 함께 압사 (벽이 부서지기 전에 벽까지 거리를 잰다). 벽에서 먼 적은 구멍 너머로 날린다
            chainBuf.Clear();
            foreach (var e in carried)
                if (e && e.Alive && (compressing.Contains(e) || e.WallDistance(dirX, groundMask, carryRange * 2f) <= carryRange * 2f))
                    chainBuf.Add(e);
            CrushChain(chainBuf, dirX);
            foreach (var e in chainBuf) carried.Remove(e);
            ClearCompress();
            wall.TakeHit(new HitInfo { damage = 99, type = HitType.Charge, point = point, power = 1f });
            LaunchCarried(dirX, axeDashSpeed * breakThroughSpeedRatio);
        }
        else
        {
            chainBuf.Clear();
            foreach (var e in carried) if (e && e.Alive) chainBuf.Add(e);
            CrushChain(chainBuf, dirX);
            carried.Clear();
            ClearCompress();
        }

        // 벽 충격파: 주변 적을 벽 반대쪽으로 튕겨 낸다
        hitSet.Clear();
        foreach (var c in Physics2D.OverlapCircleAll(point, wallImpactRadius, EnemyMask))
        {
            var target = c.GetComponentInParent<IHittable>();
            if (target == null || !hitSet.Add((Component)target)) continue;
            if (target is EnemyDummy e && (!e.Alive || e.Flying)) continue; // 방금 날려 보낸 적은 그대로 둔다
            target.TakeHit(new HitInfo
            {
                damage = 1,
                knockback = dashNormal * wallImpactKnockback + Vector2.up * 5f,
                type = HitType.Pull,
                point = point,
            });
        }

        Effects.Flash(point, new Vector2(0.35f, 3f), new Color(1f, 0.95f, 0.8f, 0.8f), 0.12f);
        CameraRig.HitStop(0.1f);
        CameraRig.Shake(0.45f, 0.3f);

        axe.Catch();
        maxFallSpeed = 0f;
        apexY = transform.position.y;

        if (breaks)
        {
            // 엄청난 무게 + 속도 = 멈출 수 없는 관성: 벽을 부수고도 계속 밀려 나간다 (벽은 위에서 이미 부쉈다)
            rb.gravityScale = defaultGravity;
            rb.linearVelocity = new Vector2(dashDir.x * axeDashSpeed * breakThroughSpeedRatio, Mathf.Min(0f, dashDir.y * axeDashSpeed));
            momentumTimer = breakThroughSlideTime;
            momentumDecelNow = momentumDecel;
            state = PlayerState.Move;
        }
        else
        {
            EmbedInWall(dirX, dashNormal, point, wallCol);
        }
    }

    static readonly Color WallDebrisColor = new(0.35f, 0.36f, 0.38f);

    /// <summary>
    /// 튕겨 나오지 않고 몸의 일부가 벽 속으로 파고들어 박힌 채 멈춘다 (도끼 돌진 / 관성 돌진 공통).
    /// 물리 엔진이 밀어내지 않도록 박혀 있는 동안은 Kinematic으로 고정한다.
    /// 지금 위치가 벽 표면에 몸이 붙은 위치라고 가정한다.
    /// </summary>
    void EmbedInWall(int dirX, Vector2 wallNormal, Vector2 point, Collider2D wall)
    {
        Effects.Debris(new Bounds(point, new Vector3(0.4f, 1.5f, 0f)), WallDebrisColor, 12, wallNormal * 5f, 0.8f);
        impactDirX = dirX;
        SetFacing(dirX);
        stickFlushPos = rb.position;
        stickNormal = wallNormal;
        rb.linearVelocity = Vector2.zero;
        rb.gravityScale = 0f;
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.position = stickFlushPos + new Vector2(dirX, 0f) * (col.bounds.size.x * wallEmbedDepth);
        SetBehindWall(true);
        state = PlayerState.WallStick;
        stateTimer = 0f;
        stickInputArmed = moveInput == 0f;
        stickLedge = FindWallLedge(wall, dirX);
    }

    bool stickInputArmed;
    bool stickLedge; // 박힌 벽의 꼭대기를 잡고 올라갈 수 있는가

    /// <summary>
    /// 박힌 벽의 꼭대기가 손이 닿는 높이이고 그 위가 비어 있으면 가장자리 잡기 정보를 채운다.
    /// (사슬 관절의 가장자리 잡기와 같은 ledgeInward / ledgeTop 을 쓴다)
    /// </summary>
    bool FindWallLedge(Collider2D wall, int dirX)
    {
        if (!wall) return false;
        Bounds wb = wall.bounds;
        float feet = stickFlushPos.y;
        float rise = wb.max.y - feet;
        if (rise < 0.3f || rise > ledgeReach) return false;
        float faceX = dirX > 0 ? wb.min.x : wb.max.x;
        Vector2 top = new(faceX + dirX * (col.bounds.extents.x + 0.15f), wb.max.y + 0.02f);
        // 올라설 자리가 비어 있어야 한다 (한쪽 방향 발판은 무시)
        foreach (var c in Physics2D.OverlapBoxAll(top + new Vector2(0f, col.bounds.extents.y + 0.05f), new Vector2(col.bounds.size.x * 0.9f, col.bounds.size.y * 0.9f), 0f, groundMask))
            if (!c.usedByEffector) return false;
        ledgeInward = dirX;
        ledgeTop = top;
        return true;
    }

    /// <summary>관성 돌진으로 부서지지 않는 벽에 부딪힘: 휘말린 적은 한꺼번에 압사, 몸은 벽에 박힌다.</summary>
    void ChargeWallImpact(float wallDist, float impactSpeed, Collider2D wall)
    {
        rb.position += new Vector2(chargeDir * wallDist, 0f); // 벽 표면에 딱 붙인다
        Bounds b = col.bounds;
        Vector2 point = new(b.center.x + chargeDir * b.extents.x, b.center.y);

        // 몸 앞/몸과 겹친 적, 벽 앞 더미, 휘말린 적 전부 한꺼번에 압사
        foreach (var c in Physics2D.OverlapBoxAll((Vector2)b.center + new Vector2(chargeDir * b.extents.x * 0.5f, 0f), new Vector2(b.size.x + 1.2f, b.size.y), 0f, EnemyMask))
            if (c.TryGetComponent(out EnemyDummy e) && e.Alive) carried.Add(e);
        foreach (var e in compressing) if (e && e.Alive) carried.Add(e);
        chainBuf.Clear();
        foreach (var e in carried) if (e && e.Alive && e.WallDistance(chargeDir, groundMask, carryRange * 2f) <= carryRange * 2f) chainBuf.Add(e);
        CrushChain(chainBuf, chargeDir);
        ClearCompress();

        float k = Mathf.InverseLerp(chargeEmbedMinSpeed, chargeMaxSpeed, impactSpeed);
        Effects.Flash(point, new Vector2(0.35f, 3f), new Color(1f, 0.95f, 0.8f, 0.8f), 0.12f);
        CameraRig.HitStop(0.06f + 0.05f * k);
        CameraRig.Shake(0.25f + 0.2f * k, 0.3f);
        EmbedInWall(chargeDir, new Vector2(-chargeDir, 0f), point, wall);
    }

    /// <summary>벽에 박혀 있다. 이동하거나 점프 키를 누르면 빠져나오기 시작한다.</summary>
    void WallStickUpdate(float dt)
    {
        stateTimer += dt;
        rb.linearVelocity = Vector2.zero;
        // 박힐 때 누르고 있던 방향키(관성 돌진)로 바로 빠져나오지 않도록: 한 번 뗐다가 다시 누르거나,
        // 벽 반대 방향을 누르거나, 점프를 누르면 빠져나온다
        if (moveInput == 0f) stickInputArmed = true;
        bool pressAway = moveInput * impactDirX < 0f;
        bool pressToward = stickInputArmed && moveInput * impactDirX > 0f;
        bool jumpPressed = Time.time - jumpPressedTime <= jumpBuffer;
        if (stateTimer < wallStickMinTime) return;

        // 벽 꼭대기가 손에 닿으면: 벽 쪽 방향키 / W / 점프 → 가장자리를 잡고 올라간다 (반대 방향키는 빠져나와 떨어진다)
        if (stickLedge && !pressAway && (pressToward || upHeld || jumpPressed))
        {
            jumpPressedTime = -10f;
            SetBehindWall(false);
            Vector2 wallPoint = (Vector2)col.bounds.center + new Vector2(impactDirX * col.bounds.extents.x, 0f);
            Effects.Debris(new Bounds(wallPoint, new Vector3(0.3f, 1.4f, 0f)), WallDebrisColor, 6, stickNormal * 2f + Vector2.up * 2f, 0.6f);
            StartLedgeClimb();
            return;
        }

        bool wantsOut = (stickInputArmed && moveInput != 0f) || pressAway || jumpPressed;
        if (wantsOut)
        {
            jumpPressedTime = -10f;
            exitFrom = rb.position;
            state = PlayerState.WallExit;
            stateTimer = 0f;
            Vector2 wallPoint = (Vector2)col.bounds.center + new Vector2(impactDirX * col.bounds.extents.x, 0f);
            Effects.Debris(new Bounds(wallPoint, new Vector3(0.3f, 1.4f, 0f)), WallDebrisColor, 8, stickNormal * 3f, 0.6f);
            CameraRig.Shake(0.12f, 0.15f);
        }
    }

    /// <summary>벽에서 몸을 뽑아낸다.</summary>
    void WallExitUpdate(float dt)
    {
        stateTimer += dt;
        float t = Mathf.Clamp01(stateTimer / wallExitTime);
        float eased = 1f - (1f - t) * (1f - t);
        rb.MovePosition(Vector2.Lerp(exitFrom, stickFlushPos + stickNormal * 0.05f, eased));
        if (t >= 1f) ReleaseFromWall();
    }

    void ReleaseFromWall()
    {
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = defaultGravity;
        rb.linearVelocity = Vector2.zero;
        SetBehindWall(false);
        state = PlayerState.Idle;
    }

    // 박혀 있는 동안 몸(과 손에 든 도끼)을 벽보다 뒤에 그려서, 파고든 부분이 벽 속에 있는 것처럼 보이게 한다
    void SetBehindWall(bool behind)
    {
        if (sortedRenderers == null)
        {
            var list = new List<SpriteRenderer>();
            list.AddRange(visual.GetComponentsInChildren<SpriteRenderer>(true));
            list.AddRange(axe.visual.GetComponentsInChildren<SpriteRenderer>(true));
            sortedRenderers = list.ToArray();
            baseSortingOrders = new int[sortedRenderers.Length];
            for (int i = 0; i < sortedRenderers.Length; i++) baseSortingOrders[i] = sortedRenderers[i].sortingOrder;
        }
        for (int i = 0; i < sortedRenderers.Length; i++)
            sortedRenderers[i].sortingOrder = baseSortingOrders[i] - (behind ? 20 : 0);
    }

    // ───────────────────────── Misc ─────────────────────────
    /// <summary>순간이동: 그 자리를 부활 지점으로 삼고 모든 상태를 초기화한다.</summary>
    public void TeleportTo(Vector3 position)
    {
        respawnPoint = position;
        Respawn();
        rb.position = position;
        if (axe.State != AxeState.Held) axe.Catch();
    }

    void Respawn()
    {
        if (rb.bodyType != RigidbodyType2D.Dynamic) rb.bodyType = RigidbodyType2D.Dynamic;
        if (sortedRenderers != null) SetBehindWall(false);
        transform.position = respawnPoint;
        rb.linearVelocity = Vector2.zero;
        rb.gravityScale = defaultGravity;
        maxFallSpeed = 0f;
        apexY = respawnPoint.y;
        state = PlayerState.Idle;
        wasPlowing = false;
        momentumTimer = 0f;
        carried.Clear();
        ClearCompress();
        ResetShield();
        if (axe.State != AxeState.Held) axe.Recall();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, shockwaveRadius);
    }
}
