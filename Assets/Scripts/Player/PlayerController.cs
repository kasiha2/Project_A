using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum PlayerState { Idle, Move, Charge, SuperJumpCharge, Attack, Throw, Pull, AxeDash, WallStick, WallExit, Slam }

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
public class PlayerController : MonoBehaviour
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
    [Range(0, 1)] public float chargeBreakLevel = 0.6f;
    public Vector2 chargeBoxSize = new(0.6f, 1.5f);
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
    [Tooltip("공격 중에도 느리게 이동할 수 있는 속도")]
    public float attackMoveSpeed = 1.5f;
    public AttackData[] axeCombo =
    {
        new() { name = "Axe 1", windup = 0.14f, active = 0.08f, recovery = 0.22f, damage = 1, knockback = new(4f, 2f), boxOffset = new(1.1f, 1f), boxSize = new(1.6f, 1.2f), lunge = 1.5f, hitStop = 0.05f, shake = 0.08f },
        new() { name = "Axe 2", windup = 0.14f, active = 0.08f, recovery = 0.24f, damage = 1, knockback = new(5f, 3f), boxOffset = new(1.1f, 1f), boxSize = new(1.6f, 1.2f), lunge = 1.5f, hitStop = 0.05f, shake = 0.1f },
        new() { name = "Axe 3", windup = 0.26f, active = 0.10f, recovery = 0.40f, damage = 3, knockback = new(12f, 6f), boxOffset = new(1.3f, 1f), boxSize = new(2.0f, 1.6f), lunge = 3f, hitStop = 0.1f, shake = 0.25f },
    };
    public AttackData[] shieldCombo =
    {
        new() { name = "Shield Bash", windup = 0.10f, active = 0.08f, recovery = 0.20f, damage = 1, knockback = new(8f, 2f), boxOffset = new(0.9f, 1f), boxSize = new(1.0f, 1.4f), lunge = 2.5f, hitStop = 0.04f, shake = 0.1f },
        new() { name = "Shield Slam", windup = 0.18f, active = 0.10f, recovery = 0.35f, damage = 2, knockback = new(14f, 5f), boxOffset = new(1.0f, 1f), boxSize = new(1.2f, 1.6f), lunge = 4f, hitStop = 0.08f, shake = 0.2f },
    };

    [Header("Axe")]
    public float throwWindup = 0.1f;
    public float throwRecovery = 0.15f;
    public float pullSpeed = 18f;
    public float pullMaxTime = 0.9f;
    public int pullDamage = 2;

    [Header("Axe Dash (박힌 도끼로 돌진)")]
    public float axeDashSpeed = 24f;
    public float axeDashMaxTime = 1f;
    public int axeDashDamage = 2;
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
    /// jumpHeld/throwHeld는 누르고 있는 상태, 나머지 버튼은 한 번 읽히면 자동으로 꺼진다.</summary>
    public struct ScriptedInput
    {
        public float move;
        public bool up, charge, jumpHeld, throwHeld, attack, pull, axeDash, slam;
    }
    [System.NonSerialized] public ScriptedInput? scripted;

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
    readonly Dictionary<Component, float> plowHitTime = new();
    readonly HashSet<EnemyDummy> collected = new();
    float momentumTimer;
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
        bool prevJump = jumpHeld, prevThrow = ThrowHeld;
        bool attackPressed = false, pullPressed = false, dashPressed = false, slamPressed = false, throwNow, jumpNow;

        if (scripted.HasValue)
        {
            var s = scripted.Value;
            moveInput = Mathf.Clamp(s.move, -1f, 1f);
            upHeld = s.up;
            chargeHeld = s.charge;
            jumpNow = s.jumpHeld;
            throwNow = s.throwHeld;
            attackPressed = s.attack;
            pullPressed = s.pull;
            dashPressed = s.axeDash;
            slamPressed = s.slam;
            s.attack = s.pull = s.axeDash = s.slam = false;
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
            throwNow = kb.kKey.isPressed || (mouse != null && mouse.rightButton.isPressed);
            attackPressed = kb.jKey.wasPressedThisFrame || (mouse != null && mouse.leftButton.wasPressedThisFrame);
            pullPressed = kb.eKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame;
            dashPressed = kb.qKey.wasPressedThisFrame;
            slamPressed = kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame;
            if (kb.rKey.wasPressedThisFrame) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        jumpHeld = jumpNow;
        ThrowHeld = throwNow;
        if (jumpHeld && !prevJump) jumpPressedTime = Time.time;
        if (ThrowHeld && !prevThrow) throwLatch = true;
        if (attackPressed) attackPressedTime = Time.time;
        if (pullPressed) pullLatch = true;
        if (dashPressed) axeDashLatch = true;
        if (slamPressed) slamLatch = true;

        UpdateVisual();
    }

    void UpdateVisual()
    {
        if (body)
            body.color = state == PlayerState.Charge ? Color.Lerp(baseColor, chargeColor, ChargeLevel) : baseColor;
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
            case PlayerState.Slam: SlamUpdate(dt); break;
        }

        throwLatch = pullLatch = axeDashLatch = slamLatch = false;

        // 가속이 붙은 돌진이나 도끼로 몸을 날릴 때는 적과 몸이 부딪혀 멈추지 않는다
        // (돌진은 적을 날려 버리고, 도끼 쪽으로 날아갈 때는 적을 몸 앞에 모아 밀고 간다)
        bool plowing = state == PlayerState.Charge || state == PlayerState.Pull || state == PlayerState.AxeDash;
        if (wasPlowing && !plowing) CrushOverlapping(Facing);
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
        float target = moveInput * walkSpeed;
        float accel = grounded ? (Mathf.Abs(target) > 0.01f ? groundAccel : groundDecel) : airAccel;
        if (momentumTimer > 0f) accel = momentumDecel; // 벽을 부순 직후: 멈출 수 없는 관성
        float vx = Mathf.MoveTowards(rb.linearVelocity.x, target, accel * dt);
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        if (moveInput != 0f) SetFacing((int)Mathf.Sign(moveInput));
        state = Mathf.Abs(vx) > 0.1f ? PlayerState.Move : PlayerState.Idle;
        TryJump(true);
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
        if (slamLatch && !grounded) { StartSlam(); return; }
        if (Time.time - attackPressedTime <= inputBufferTime) { StartAttack(0); return; }
        if (throwLatch)
        {
            if (axe.State == AxeState.Held) StartThrow();
            else axe.Recall();
            return;
        }
        if (pullLatch && axe.State == AxeState.Stuck) { StartPull(); return; }
        if (axeDashLatch && axe.State == AxeState.Stuck) { StartAxeDash(); return; }
        if (chargeHeld && grounded && moveInput != 0f) StartCharge();
    }

    void SetFacing(int dir)
    {
        if (dir == 0) return;
        Facing = dir;
    }

    // ───────────────────────── Plow (돌진/몸 날리기 공통) ─────────────────────────
    [Header("Crush (압사)")]
    [Tooltip("적 뒤 벽까지 이 거리 안이면 날려 보내지 않고 벽까지 밀고 간다")]
    public float carryRange = 1.5f;
    [Tooltip("적과 벽 사이가 이 거리 이하로 좁아지면 압사")]
    public float crushGap = 0.35f;

    // ── 압사 줄(chain) 판정 ──
    // 플레이어 → 적 → 적 → … → 벽 처럼 서로 맞닿아 한 줄로 끼었을 때만 줄 전체를 한꺼번에 압사시킨다.
    // 평소에는 적끼리 충돌해서 서로 밀린다(포개지지 않는다).
    readonly List<EnemyDummy> chainBuf = new();
    readonly List<EnemyDummy> boxBuf = new();

    /// <summary>first부터 앞쪽으로 맞닿은 적을 따라간다. 마지막 적이 벽에 끼어 있으면 pinned.
    /// nearWall: 줄의 맨 앞 적이 벽 가까이(carryRange 안)에 있다.</summary>
    List<EnemyDummy> BuildChain(EnemyDummy first, int dirX, out bool pinned, out bool nearWall)
    {
        chainBuf.Clear();
        pinned = nearWall = false;
        var cur = first;
        for (int i = 0; i < 16 && cur; i++)
        {
            chainBuf.Add(cur);
            float wall = cur.WallDistance(dirX, groundMask, carryRange);
            if (wall <= crushGap) { pinned = nearWall = true; break; }
            var next = cur.NextEnemyAhead(dirX, EnemyMask, crushGap, out _);
            if (!next || chainBuf.Contains(next)) { nearWall = wall <= carryRange; break; }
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

    // ── 벽에 막힌 줄: 적끼리 충돌을 끄고 벽 쪽으로 포개지며 눌린다 ──
    readonly HashSet<EnemyDummy> compressing = new();
    readonly List<(Collider2D a, Collider2D b)> ignoredPairs = new();

    /// <summary>줄의 맨 앞이 밀리지 않는 벽에 막혔다: 이 줄의 적들끼리 충돌을 끈다.</summary>
    void AddToCompress(List<EnemyDummy> chain)
    {
        foreach (var e in chain)
        {
            if (!e || !e.Alive || !compressing.Add(e)) continue;
            foreach (var o in compressing)
            {
                if (o == e) continue;
                Physics2D.IgnoreCollision(e.Col, o.Col, true);
                ignoredPairs.Add((e.Col, o.Col));
            }
        }
    }

    /// <summary>눌리고 있는 적들을 벽 쪽으로 포개 모은다. 플레이어가 더미에 닿으면 한꺼번에 압사. 압사했으면 true.</summary>
    bool UpdateCompress(int dirX)
    {
        if (compressing.Count == 0) return false;
        compressing.RemoveWhere(e => !e || !e.Alive);
        if (compressing.Count == 0) { ClearCompress(); return false; }

        float pileWidth = 0f;
        foreach (var e in compressing)
        {
            pileWidth = Mathf.Max(pileWidth, e.HalfWidth * 2f);
            float w = e.WallDistance(dirX, groundMask, carryRange * 2f);
            if (w > 0.01f && !float.IsInfinity(w)) e.PushAhead(e.transform.position.x + dirX * w, Vector2.zero);
            else e.Carry(Vector2.zero);
        }

        // 플레이어 → 더미 → 벽으로 끼는 순간 한꺼번에 압사
        if (PlayerWallDistance(dirX, pileWidth + carryRange) <= pileWidth + crushGap)
        {
            chainBuf.Clear();
            chainBuf.AddRange(compressing);
            CrushChain(chainBuf, dirX);
            ClearCompress();
            return true;
        }
        return false;
    }

    /// <summary>눌림 해제: 적끼리 충돌을 원래대로.</summary>
    void ClearCompress()
    {
        foreach (var (a, b) in ignoredPairs)
            if (a && b) Physics2D.IgnoreCollision(a, b, false);
        ignoredPairs.Clear();
        compressing.Clear();
    }

    /// <summary>플레이어 몸 앞쪽에서 벽까지의 거리.</summary>
    float PlayerWallDistance(int dirX, float maxDistance)
    {
        Bounds b = col.bounds;
        Vector2 size = new(b.extents.x, b.size.y * 0.8f);
        float castHalf = b.extents.x * 0.5f;
        var hit = Physics2D.BoxCast(b.center, size, 0f, new Vector2(dirX, 0f), castHalf + maxDistance, groundMask);
        return hit.collider ? Mathf.Max(0f, hit.distance - castHalf) : float.PositiveInfinity;
    }

    /// <summary>
    /// 관성 돌진: 앞의 적을 몸 앞에서 밀고 가고, 속도가 붙으면(canLaunch) 낮고 빠르게 날려 보낸다.
    /// - 몸과 겹친 적은 몸 앞으로 끌어다 붙이고, 앞을 막은 적까지 줄째로 밀어서 뒤로 빠지지 않게 한다.
    /// - 줄이 벽 가까이 있으면 날리지 않고 벽까지 떠밀고 간다.
    /// - 줄의 맨 앞이 벽에 막히면 적끼리 충돌이 사라지며 포개지고, 플레이어가 닿는 순간 한꺼번에 압사.
    /// 반환값: 지금 밀고 있는 적 수 (가속 저항 계산용).
    /// </summary>
    int PlowEnemies(Vector2 pushDir, Vector2 frontSize, float strength, HitType type, int damage, float carrySpeed, bool canLaunch)
    {
        int dirX = pushDir.x >= 0f ? 1 : -1;
        Bounds b = col.bounds;
        float frontX = b.center.x + dirX * b.extents.x;
        // 몸 중심부터 앞쪽 판정 범위까지 덮는 상자
        Vector2 boxCenter = new(b.center.x + dirX * (b.extents.x + frontSize.x) * 0.5f, b.center.y + 0.1f);
        Vector2 boxSize = new(b.extents.x + frontSize.x, frontSize.y);
        // 날아가는 적은 항상 주인공보다 빨라야 다시 따라잡히지 않는다
        float launchX = Mathf.Max(chargeKnockback * (0.6f + strength), carrySpeed * 1.4f);
        Vector2 carryVel = new(dirX * Mathf.Max(carrySpeed, walkSpeed) * 1.1f, 0f);

        var list = EnemiesInBox(boxCenter, boxSize, dirX);
        if (list.Count == 0)
        {
            UpdateCompress(dirX);
            return 0;
        }

        var chain = BuildChain(list[0], dirX, out bool pinned, out bool chainNearWall);
        if (pinned) AddToCompress(chain);
        int pushing = chain.Count;
        foreach (var e in list) if (!chain.Contains(e)) pushing++;

        bool hitAny = false;
        foreach (var e in list)
        {
            if (compressing.Contains(e)) continue;
            bool inChain = chain.Contains(e);
            bool behindFront = PullInFront(e, dirX, frontX, carryVel);

            bool cooling = plowHitTime.TryGetValue(e, out float last) && Time.time - last < plowRehitDelay;
            // 속도가 덜 붙었거나 벽 가까이면 날리지 않고 몸 앞에서 밀고 간다
            bool carry = !canLaunch || (chainNearWall && inChain);
            if (carry || (cooling && behindFront)) e.Carry(carryVel);
            if (cooling) continue;
            plowHitTime[e] = Time.time;

            if (carry)
            {
                // 날리지 않고 피격 표시만
                e.Damage(0);
                if (canLaunch) hitAny = true;
                continue;
            }

            e.TakeHit(new HitInfo
            {
                damage = damage,
                knockback = new Vector2(dirX * launchX, 2f + 2f * strength), // 낮고 빠르게
                type = type,
                point = boxCenter,
                power = strength,
            });
            hitAny = true;
        }

        // 앞을 막고 있는 적까지 줄째로 밀어 준다 (이미 더 빠르게 날아가는 적, 눌리고 있는 적은 그대로)
        foreach (var e in chain)
            if (e.Alive && !compressing.Contains(e) && e.Velocity.x * dirX < carryVel.x * dirX) e.Carry(carryVel);

        UpdateCompress(dirX);

        if (hitAny)
        {
            CameraRig.HitStop(0.05f);
            CameraRig.Shake(0.15f + 0.15f * strength, 0.15f);
        }
        return pushing;
    }

    /// <summary>
    /// 뚫고 지나가기가 끝나는 순간 몸과 겹쳐 있는 적 처리.
    /// 줄이 벽에 끼어 있으면 한꺼번에 압사, 아니면 물리 엔진이 벽 너머로 밀어내지 않도록 앞쪽으로 밀어 낸다.
    /// </summary>
    void CrushOverlapping(int dirX)
    {
        // 벽 쪽에 포개져 눌리던 적: 플레이어가 더미 가까이 있으면 압사, 멀어졌으면 충돌을 되살려 풀어 준다
        if (compressing.Count > 0)
        {
            compressing.RemoveWhere(e => !e || !e.Alive);
            float pileWidth = 0f;
            foreach (var e in compressing) pileWidth = Mathf.Max(pileWidth, e.HalfWidth * 2f);
            if (compressing.Count > 0 && PlayerWallDistance(dirX, pileWidth + carryRange) <= pileWidth + carryRange)
            {
                chainBuf.Clear();
                chainBuf.AddRange(compressing);
                CrushChain(chainBuf, dirX);
            }
            ClearCompress();
        }

        Bounds b = col.bounds;
        var list = EnemiesInBox(b.center, b.size, dirX);
        if (list.Count == 0) return;
        var chain = BuildChain(list[0], dirX, out bool pinned, out bool nearWall);
        if (pinned || nearWall)
        {
            CrushChain(chain, dirX);
            return;
        }
        foreach (var e in list) e.Carry(new Vector2(dirX * 6f, 0f));
    }

    // ───────────────────────── Charge ─────────────────────────
    void StartCharge()
    {
        state = PlayerState.Charge;
        chargeDir = (int)Mathf.Sign(moveInput);
        SetFacing(chargeDir);
        hitSet.Clear();
        plowHitTime.Clear();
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
        float speed = Mathf.Abs(rb.linearVelocity.x);
        speed = Mathf.MoveTowards(Mathf.Max(speed, walkSpeed * 0.5f), chargeMaxSpeed,
            chargeAccel * ChargeAccelMultiplier(pushingCount) * dt);
        float level = Mathf.Clamp01((speed - walkSpeed) / (chargeMaxSpeed - walkSpeed));

        Bounds b = col.bounds;
        Vector2 center = new(b.center.x + chargeDir * (b.extents.x + chargeBoxSize.x * 0.5f), b.center.y + 0.1f);

        // 부서지는 지형
        foreach (var c in Physics2D.OverlapBoxAll(center, chargeBoxSize, 0f, groundMask))
        {
            if (!c.TryGetComponent(out Breakable br) || !br.Accepts(HitType.Charge) || hitSet.Contains(br)) continue;
            if (level >= chargeBreakLevel)
            {
                hitSet.Add(br);
                br.TakeHit(new HitInfo { damage = 99, type = HitType.Charge, point = center, power = level });
                speed *= 0.85f;
            }
            else
            {
                // 속도가 부족하면 튕겨 나온다
                rb.linearVelocity = new Vector2(-chargeDir * 3f, 3f);
                CameraRig.Shake(0.12f, 0.12f);
                state = PlayerState.Idle;
                return;
            }
        }

        // 적: 속도와 상관없이 항상 몸 앞에서 밀고 간다 (일정 속도 이상이면 날려 버린다)
        pushingCount = PlowEnemies(new Vector2(chargeDir, 0f), chargeBoxSize, level, HitType.Charge, level > 0.8f ? 3 : 2, speed,
            level >= chargeHitLevel);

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
        state = PlayerState.Attack;
        stateTimer = 0f;
        actionDone = false;
        attackPressedTime = -10f;
        if (moveInput != 0f) SetFacing((int)Mathf.Sign(moveInput));
        // 돌진 중 공격하면 관성이 일부 실린다
        rb.linearVelocity = new Vector2(Facing * curAttack.lunge + rb.linearVelocity.x * 0.3f, rb.linearVelocity.y);
    }

    void AttackUpdate(float dt)
    {
        var a = curAttack;
        stateTimer += dt;

        if (grounded)
        {
            // 방향은 고정, 이동 입력이 있으면 느리게나마 전진
            float target = moveInput * attackMoveSpeed;
            float vx = Mathf.MoveTowards(rb.linearVelocity.x, target, groundDecel * 0.5f * dt);
            rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        }

        if (!actionDone && stateTimer >= a.windup)
        {
            actionDone = true;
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
        Vector2 center = (Vector2)transform.position + new Vector2(a.boxOffset.x * Facing, a.boxOffset.y);
        bool isAxe = CurrentCombo == axeCombo;
        Effects.Flash(center, a.boxSize, isAxe ? new Color(1f, 0.9f, 0.6f, 0.45f) : new Color(0.6f, 0.8f, 1f, 0.45f), 0.08f);

        bool any = false;
        hitSet.Clear();
        foreach (var c in Physics2D.OverlapBoxAll(center, a.boxSize, 0f, hittableMask))
        {
            var target = c.GetComponentInParent<IHittable>();
            if (target == null || !hitSet.Add((Component)target)) continue;
            target.TakeHit(new HitInfo
            {
                damage = a.damage,
                knockback = new Vector2(a.knockback.x * Facing, a.knockback.y),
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
        if (moveInput != 0f) SetFacing((int)Mathf.Sign(moveInput));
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
            Vector2 dir = upHeld ? new Vector2(Facing, 1f) : new Vector2(Facing, 0f);
            axe.Throw(hand.position, dir);
        }
        if (stateTimer >= throwWindup + throwRecovery) state = PlayerState.Idle;
    }

    void StartPull()
    {
        state = PlayerState.Pull;
        stateTimer = 0f;
        pullTarget = axe.PullTarget;
        rb.gravityScale = 0f;
        plowHitTime.Clear();
        collected.Clear();
        CameraRig.Shake(0.08f, 0.1f);
    }

    void PullUpdate(float dt)
    {
        stateTimer += dt;
        Vector2 to = pullTarget - (Vector2)transform.position;
        if (to.magnitude < 0.35f || stateTimer > pullMaxTime || axe.State != AxeState.Stuck)
        {
            EndPull();
            return;
        }
        Vector2 dir = to.normalized;
        rb.linearVelocity = dir * pullSpeed;
        if (Mathf.Abs(to.x) > 0.05f) SetFacing((int)Mathf.Sign(to.x));

        // 날아가는 경로의 적을 몸 앞에 모아 밀고 간다, 벽에 끼면 압사
        CollectEnemies(dir, pullSpeed, pullDamage);
    }

    /// <summary>
    /// 도끼 쪽으로 날아가는 동안: 앞의 적을 날려 보내지 않고 몸 앞에 붙여 수평으로 함께 밀고 간다.
    /// 적끼리는 부딪혀 줄을 이루며 밀리고, 줄의 맨 앞이 벽에 닿아
    /// 플레이어 → 적 → 적 → 벽으로 끼는 순간 줄 전체가 한꺼번에 압사된다.
    /// </summary>
    void CollectEnemies(Vector2 dir, float speed, int damage)
    {
        int dirX = dir.x >= 0f ? 1 : -1;
        Bounds b = col.bounds;
        float frontX = b.center.x + dirX * b.extents.x;
        // 몸 중심부터 앞쪽까지 덮는 상자: 몸과 겹친 적도 놓치지 않는다
        Vector2 boxCenter = new(b.center.x + dirX * (b.extents.x * 0.5f + 0.4f), b.center.y);
        Vector2 boxSize = new(b.extents.x + 0.8f, b.size.y);
        // 위로 튀어 오르지 않도록 수평 속도만 준다
        Vector2 velocity = new(dirX * Mathf.Max(speed * Mathf.Abs(dir.x), walkSpeed) * 1.05f, 0f);

        var list = EnemiesInBox(boxCenter, boxSize, dirX);
        if (list.Count == 0)
        {
            UpdateCompress(dirX);
            return;
        }
        foreach (var e in list) collected.Add(e);

        // 줄의 맨 앞이 벽에 막히면 적끼리 충돌이 사라지며 벽 쪽으로 포개진다
        var chain = BuildChain(list[0], dirX, out bool pinned, out _);
        if (pinned) AddToCompress(chain);

        bool hitAny = false;
        foreach (var e in list)
        {
            if (compressing.Contains(e)) continue;
            if (!PullInFront(e, dirX, frontX, velocity)) e.Carry(velocity);

            if (plowHitTime.TryGetValue(e, out float last) && Time.time - last < plowRehitDelay) continue;
            plowHitTime[e] = Time.time;
            e.Damage(damage);
            hitAny = true;
        }

        // 앞을 막고 있는 적까지 줄째로 밀어 준다
        foreach (var e in chain)
        {
            if (!e.Alive || compressing.Contains(e)) continue;
            collected.Add(e);
            if (e.WallDistance(dirX, groundMask, carryRange) <= crushGap) e.Carry(Vector2.zero); // 벽에 붙어 대기
            else e.Carry(velocity);
        }
        UpdateCompress(dirX);
        if (hitAny)
        {
            CameraRig.HitStop(0.04f);
            CameraRig.Shake(0.15f, 0.12f);
        }
    }

    // ───────────────────────── Axe Dash (박힌 도끼로 돌진) ─────────────────────────
    void StartAxeDash()
    {
        state = PlayerState.AxeDash;
        stateTimer = 0f;
        dashNormal = axe.StuckNormal;
        Bounds b = col.bounds;
        Vector2 ext = b.extents;
        // 몸 중심이 도끼 높이에 오도록, 벽 표면에 몸이 딱 붙는 위치에 도착
        // (도끼 위치는 벽에서 반지름만큼 떨어진 원의 중심이므로 표면으로 되돌린다)
        Vector2 surface = (Vector2)axe.transform.position - dashNormal * axe.radius;
        Vector2 centerTarget = surface + dashNormal * (Mathf.Abs(dashNormal.x) * ext.x + Mathf.Abs(dashNormal.y) * ext.y + 0.01f);
        Vector2 centerOffset = (Vector2)b.center - (Vector2)transform.position;
        dashTarget = centerTarget - centerOffset;
        rb.gravityScale = 0f;
        plowHitTime.Clear();
        collected.Clear();
        CameraRig.Shake(0.1f, 0.1f);
    }

    /// <summary>
    /// 모아 온 적 처리. 연출(히트스톱/흔들림)은 한 번만.
    /// requireWall=false: 벽을 들이받은 순간이므로 모아 온 적 전부 압사.
    /// requireWall=true : 플레이어와 가장 가까운 적부터 벽까지 맞닿은 줄만 압사, 나머지는 앞으로 풀어 준다.
    /// </summary>
    int CrushCollected(int dirX, bool requireWall)
    {
        int count = 0;
        if (!requireWall)
        {
            chainBuf.Clear();
            foreach (var e in collected) if (e && e.Alive) chainBuf.Add(e);
            count = CrushChain(chainBuf, dirX);
        }
        else
        {
            boxBuf.Clear();
            foreach (var e in collected) if (e && e.Alive) boxBuf.Add(e);
            if (boxBuf.Count > 0)
            {
                boxBuf.Sort((a, b) => (a.transform.position.x * dirX).CompareTo(b.transform.position.x * dirX));
                var chain = BuildChain(boxBuf[0], dirX, out bool pinned, out bool nearWall);
                if (pinned || nearWall) count = CrushChain(chain, dirX);
                foreach (var e in boxBuf) if (e.Alive) e.Carry(new Vector2(dirX * 4f, 0f));
            }
        }
        collected.Clear();
        return count;
    }

    void AxeDashUpdate(float dt)
    {
        stateTimer += dt;
        Vector2 to = dashTarget - (Vector2)transform.position;
        float step = axeDashSpeed * dt;
        bool arrived = to.magnitude <= step;
        bool blocked = stateTimer > 0.08f && rb.linearVelocity.magnitude < axeDashSpeed * 0.25f;
        if (arrived || blocked || stateTimer > axeDashMaxTime || axe.State != AxeState.Stuck)
        {
            // 이번 스텝에 도착하면 벽 표면에 정확히 붙인다
            if (arrived) rb.position = dashTarget;
            WallImpact();
            return;
        }
        Vector2 dir = to.normalized;
        rb.linearVelocity = dir * axeDashSpeed;
        if (Mathf.Abs(to.x) > 0.05f) SetFacing((int)Mathf.Sign(to.x));
        CollectEnemies(dir, axeDashSpeed, axeDashDamage);
    }

    /// <summary>
    /// 벽을 꽝 들이받는다: 모아 온 적과 끼인 적을 한꺼번에 압사, 주변 적은 튕겨 내고, 도끼는 자동 회수.
    /// 부서지는 벽이면 부수고 관성으로 조금 더 밀려 나가고, 아니면 벽에 잠깐 박힌다.
    /// </summary>
    void WallImpact()
    {
        int dirX = -dashNormal.x >= 0f ? 1 : -1; // 벽 쪽 방향
        Vector2 dashDir = -dashNormal;
        Vector2 point = axe.transform.position;
        var wallCol = axe.StuckCollider;
        Breakable wall = wallCol ? wallCol.GetComponent<Breakable>() : null;
        bool breaks = wall && wall.gameObject.activeInHierarchy && wall.Accepts(HitType.Charge);

        // 몸 앞/몸과 겹친 적도 모아서 한꺼번에 압사
        Bounds b = col.bounds;
        foreach (var c in Physics2D.OverlapBoxAll((Vector2)b.center + new Vector2(dirX * b.extents.x * 0.5f, 0f), new Vector2(b.size.x + 1.2f, b.size.y), 0f, EnemyMask))
            if (c.TryGetComponent(out EnemyDummy e) && e.Alive) collected.Add(e);
        foreach (var e in compressing) if (e && e.Alive) collected.Add(e);
        CrushCollected(dirX, false);
        ClearCompress();

        // 벽 충격파: 주변 적을 벽 반대쪽으로 튕겨 낸다
        hitSet.Clear();
        foreach (var c in Physics2D.OverlapCircleAll(point, wallImpactRadius, EnemyMask))
        {
            var target = c.GetComponentInParent<IHittable>();
            if (target == null || !hitSet.Add((Component)target)) continue;
            if (target is EnemyDummy e && !e.Alive) continue;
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
            // 엄청난 무게 + 속도 = 멈출 수 없는 관성: 벽을 부수고도 계속 밀려 나간다
            wall.TakeHit(new HitInfo { damage = 99, type = HitType.Charge, point = point, power = 1f });
            rb.gravityScale = defaultGravity;
            rb.linearVelocity = new Vector2(dashDir.x * axeDashSpeed * breakThroughSpeedRatio, Mathf.Min(0f, dashDir.y * axeDashSpeed));
            momentumTimer = breakThroughSlideTime;
            state = PlayerState.Move;
        }
        else
        {
            // 튕겨 나오지 않고 몸의 일부가 벽 속으로 파고들어 박힌 채 멈춘다.
            // 물리 엔진이 밀어내지 않도록 박혀 있는 동안은 Kinematic으로 고정한다.
            Effects.Debris(new Bounds(point, new Vector3(0.4f, 1.5f, 0f)), WallDebrisColor, 12, dashNormal * 5f, 0.8f);
            impactDirX = dirX;
            stickFlushPos = rb.position;
            stickNormal = dashNormal;
            rb.linearVelocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.position = stickFlushPos + dashDir * (col.bounds.size.x * wallEmbedDepth);
            SetBehindWall(true);
            state = PlayerState.WallStick;
            stateTimer = 0f;
        }
    }

    static readonly Color WallDebrisColor = new(0.35f, 0.36f, 0.38f);

    /// <summary>벽에 박혀 있다. 이동하거나 점프 키를 누르면 빠져나오기 시작한다.</summary>
    void WallStickUpdate(float dt)
    {
        stateTimer += dt;
        rb.linearVelocity = Vector2.zero;
        bool wantsOut = moveInput != 0f || Time.time - jumpPressedTime <= jumpBuffer;
        if (stateTimer >= wallStickMinTime && wantsOut)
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

    void EndPull()
    {
        // 벽 앞까지 몰고 온 적은 한꺼번에 압사, 나머지는 풀어 준다
        CrushCollected(Facing, true);
        CrushOverlapping(Facing); // 벽 쪽에 포개져 있던 적 처리 + 충돌 복구
        rb.gravityScale = defaultGravity;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.15f, 2.5f);
        maxFallSpeed = 0f;
        apexY = transform.position.y;
        state = PlayerState.Idle;
    }

    // ───────────────────────── Misc ─────────────────────────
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
        collected.Clear();
        ClearCompress();
        if (axe.State != AxeState.Held) axe.Recall();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, shockwaveRadius);
    }
}
