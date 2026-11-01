using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum PlayerState { Idle, Move, Charge, Attack, Throw, Pull, Slam }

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
/// 무겁게 가속하는 이동, 낮은 점프, 관성 돌진, 착지 충격파/내려찍기, 도끼(방패) 콤보, 도끼 투척/회수/끌어당기기.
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
    public float jumpVelocity = 9f;
    public float coyoteTime = 0.08f;
    public float jumpBuffer = 0.12f;

    [Header("Charge (관성 돌진)")]
    public float chargeMaxSpeed = 12f;
    public float chargeAccel = 6f;
    [Range(0, 1)] public float chargeHitLevel = 0.35f;
    [Range(0, 1)] public float chargeBreakLevel = 0.6f;
    public Vector2 chargeBoxSize = new(0.6f, 1.5f);
    public float chargeKnockback = 14f;
    public float chargeRehitDelay = 0.25f;
    public Color chargeColor = new(1f, 0.55f, 0.2f);

    [Header("Landing / Slam")]
    public float shockwaveFallSpeed = 15f;
    public float slamSpeed = 24f;
    public float shockwaveRadius = 2.5f;
    public float slamShockwaveRadius = 3.5f;
    public float shockwaveKnockback = 10f;
    public float slamRecovery = 0.25f;

    [Header("Melee")]
    public float inputBufferTime = 0.25f;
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

    [Header("Respawn")]
    public float killY = -12f;
    public Vector3 respawnPoint;

    public PlayerState State => state;
    public int Facing { get; private set; } = 1;
    public bool Grounded => grounded;
    public float ChargeLevel => Mathf.Clamp01((Mathf.Abs(rb.linearVelocity.x) - walkSpeed) / (chargeMaxSpeed - walkSpeed));
    public string CurrentAttackName => state == PlayerState.Attack && curAttack != null ? curAttack.name : "-";

    Rigidbody2D rb;
    Collider2D col;
    PlayerState state;
    Color baseColor;
    float defaultGravity;

    // input
    float moveInput;
    bool upHeld, chargeHeld;
    float jumpPressedTime = -10f, attackPressedTime = -10f;
    bool throwLatch, pullLatch, slamLatch;

    // ground
    bool grounded;
    float lastGroundedTime = -10f;
    float maxFallSpeed;

    // state data
    float stateTimer;
    int chargeDir;
    readonly HashSet<Component> hitSet = new();
    readonly Dictionary<Component, float> chargeHitTime = new();
    AttackData curAttack;
    int comboIndex;
    bool actionDone;
    Vector2 pullTarget;
    bool slamLanded;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        defaultGravity = rb.gravityScale;
        baseColor = body ? body.color : Color.gray;
        respawnPoint = transform.position;
    }

    /// <summary>자동 테스트/연출용 입력. 설정되어 있으면 키보드 대신 사용한다.
    /// 버튼(jump/attack/throwAxe/pull/slam)은 한 번 읽히면 자동으로 꺼진다.</summary>
    public struct ScriptedInput
    {
        public float move;
        public bool up, charge, jump, attack, throwAxe, pull, slam;
    }
    [System.NonSerialized] public ScriptedInput? scripted;

    // ───────────────────────── Input ─────────────────────────
    void Update()
    {
        if (scripted.HasValue)
        {
            ReadScripted();
            UpdateTint();
            return;
        }

        var kb = Keyboard.current;
        if (kb == null) return;
        var mouse = Mouse.current;

        moveInput = 0f;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveInput -= 1f;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveInput += 1f;
        upHeld = kb.wKey.isPressed || kb.upArrowKey.isPressed;
        chargeHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;

        if (kb.spaceKey.wasPressedThisFrame) jumpPressedTime = Time.time;
        if (kb.jKey.wasPressedThisFrame || (mouse != null && mouse.leftButton.wasPressedThisFrame)) attackPressedTime = Time.time;
        if (kb.kKey.wasPressedThisFrame || (mouse != null && mouse.rightButton.wasPressedThisFrame)) throwLatch = true;
        if (kb.eKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame) pullLatch = true;
        if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) slamLatch = true;
        if (kb.rKey.wasPressedThisFrame) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        UpdateTint();
    }

    void ReadScripted()
    {
        var s = scripted.Value;
        moveInput = Mathf.Clamp(s.move, -1f, 1f);
        upHeld = s.up;
        chargeHeld = s.charge;
        if (s.jump) jumpPressedTime = Time.time;
        if (s.attack) attackPressedTime = Time.time;
        if (s.throwAxe) throwLatch = true;
        if (s.pull) pullLatch = true;
        if (s.slam) slamLatch = true;
        s.jump = s.attack = s.throwAxe = s.pull = s.slam = false;
        scripted = s;
    }

    void UpdateTint()
    {
        if (body)
            body.color = state == PlayerState.Charge ? Color.Lerp(baseColor, chargeColor, ChargeLevel) : baseColor;
    }

    // ───────────────────────── Physics / State ─────────────────────────
    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        UpdateGrounded();

        switch (state)
        {
            case PlayerState.Idle:
            case PlayerState.Move:
                Locomotion(dt);
                TryStartActions();
                break;
            case PlayerState.Charge: ChargeUpdate(dt); break;
            case PlayerState.Attack: AttackUpdate(dt); break;
            case PlayerState.Throw: ThrowUpdate(dt); break;
            case PlayerState.Pull: PullUpdate(dt); break;
            case PlayerState.Slam: SlamUpdate(dt); break;
        }

        throwLatch = pullLatch = slamLatch = false;

        // 가속이 붙은 돌진 중에는 적과 몸이 부딪혀 멈추지 않고 뚫고 지나가며 날려 버린다
        bool plowing = state == PlayerState.Charge && ChargeLevel >= chargeHitLevel;
        rb.excludeLayers = plowing ? (LayerMask)(hittableMask & ~groundMask) : (LayerMask)0;

        if (transform.position.y < killY) Respawn();
    }

    void UpdateGrounded()
    {
        Bounds b = col.bounds;
        var hit = Physics2D.BoxCast(new Vector2(b.center.x, b.min.y + 0.05f), new Vector2(b.size.x * 0.9f, 0.05f),
            0f, Vector2.down, 0.08f, groundMask);
        bool now = hit.collider && rb.linearVelocity.y <= 0.1f;

        if (!grounded) maxFallSpeed = Mathf.Max(maxFallSpeed, -rb.linearVelocity.y);
        if (now && !grounded) OnLand();
        grounded = now;
        if (grounded) lastGroundedTime = Time.time;
    }

    void OnLand()
    {
        bool slam = state == PlayerState.Slam;
        if (slam || maxFallSpeed >= shockwaveFallSpeed)
            Shockwave(slam ? slamShockwaveRadius : shockwaveRadius, slam);
        maxFallSpeed = 0f;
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
        float vx = Mathf.MoveTowards(rb.linearVelocity.x, target, accel * dt);
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        if (moveInput != 0f) SetFacing((int)Mathf.Sign(moveInput));
        state = Mathf.Abs(vx) > 0.1f ? PlayerState.Move : PlayerState.Idle;
        TryJump();
    }

    bool TryJump()
    {
        if (Time.time - jumpPressedTime > jumpBuffer || Time.time - lastGroundedTime > coyoteTime) return false;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpVelocity);
        jumpPressedTime = -10f;
        lastGroundedTime = -10f;
        grounded = false;
        return true;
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
        if (chargeHeld && grounded && moveInput != 0f) StartCharge();
    }

    void SetFacing(int dir)
    {
        if (dir == 0) return;
        Facing = dir;
        if (visual) visual.localScale = new Vector3(dir, 1f, 1f);
    }

    // ───────────────────────── Charge ─────────────────────────
    void StartCharge()
    {
        state = PlayerState.Charge;
        chargeDir = (int)Mathf.Sign(moveInput);
        SetFacing(chargeDir);
        hitSet.Clear();
        chargeHitTime.Clear();
    }

    void ChargeUpdate(float dt)
    {
        bool keep = chargeHeld && grounded && moveInput != 0f && (int)Mathf.Sign(moveInput) == chargeDir;
        if (!keep)
        {
            // 돌진을 멈춰도 관성은 남는다 (Locomotion이 천천히 감속)
            state = PlayerState.Move;
            TryJump();
            return;
        }

        float speed = Mathf.Abs(rb.linearVelocity.x);
        speed = Mathf.MoveTowards(Mathf.Max(speed, walkSpeed * 0.5f), chargeMaxSpeed, chargeAccel * dt);
        float level = Mathf.Clamp01((speed - walkSpeed) / (chargeMaxSpeed - walkSpeed));

        Bounds b = col.bounds;
        Vector2 center = new(b.center.x + chargeDir * (b.extents.x + chargeBoxSize.x * 0.5f), b.center.y + 0.1f);
        foreach (var c in Physics2D.OverlapBoxAll(center, chargeBoxSize, 0f, hittableMask))
        {
            var target = c.GetComponentInParent<IHittable>();
            if (target == null) continue;
            var comp = (Component)target;
            if (hitSet.Contains(comp)) continue;

            if (target is Breakable br)
            {
                if (!br.Accepts(HitType.Charge)) continue;
                if (level >= chargeBreakLevel)
                {
                    hitSet.Add(comp);
                    br.TakeHit(new HitInfo { damage = 99, type = HitType.Charge, point = center });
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
            else if (level >= chargeHitLevel)
            {
                if (chargeHitTime.TryGetValue(comp, out float last) && Time.time - last < chargeRehitDelay) continue;
                chargeHitTime[comp] = Time.time;
                target.TakeHit(new HitInfo
                {
                    damage = level > 0.8f ? 3 : 2,
                    knockback = new Vector2(chargeDir * chargeKnockback * (0.6f + level), 5f + 5f * level),
                    type = HitType.Charge,
                    point = center,
                });
                speed *= 0.92f;
                CameraRig.HitStop(0.05f);
                CameraRig.Shake(0.15f + 0.15f * level, 0.15f);
            }
        }

        rb.linearVelocity = new Vector2(chargeDir * speed, rb.linearVelocity.y);

        if (TryJump()) { state = PlayerState.Move; return; }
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
            float vx = Mathf.MoveTowards(rb.linearVelocity.x, 0f, groundDecel * 0.5f * dt);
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

    void Shockwave(float radius, bool slam)
    {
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
                type = HitType.Shockwave,
                point = c,
            });
        }
        Effects.Ring(c, radius, new Color(0.9f, 0.85f, 0.7f, 0.6f));
        CameraRig.Shake(slam ? 0.35f : 0.2f, 0.25f);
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
        rb.linearVelocity = to.normalized * pullSpeed;
        if (Mathf.Abs(to.x) > 0.05f) SetFacing((int)Mathf.Sign(to.x));
    }

    void EndPull()
    {
        rb.gravityScale = defaultGravity;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.15f, 2.5f);
        maxFallSpeed = 0f;
        state = PlayerState.Idle;
    }

    // ───────────────────────── Misc ─────────────────────────
    void Respawn()
    {
        transform.position = respawnPoint;
        rb.linearVelocity = Vector2.zero;
        rb.gravityScale = defaultGravity;
        maxFallSpeed = 0f;
        state = PlayerState.Idle;
        if (axe.State != AxeState.Held) axe.Recall();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, shockwaveRadius);
    }
}
