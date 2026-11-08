using UnityEngine;

/// <summary>
/// 무거운 이동: 걷기(무겁게 가속), 점프 / 슈퍼 점프, 바닥 판정과 착지, 관성(벽을 부순 뒤 미끄러짐), 벽까지 거리.
/// </summary>
public class PlayerMotor : PlayerAbility
{
    [Header("Move (heavy)")]
    public float walkSpeed = 4f;
    public float groundAccel = 18f;
    public float groundDecel = 28f;
    public float airAccel = 8f;
    public float coyoteTime = 0.08f;

    [Header("Jump")]
    public float jumpVelocity = 9f;
    [Tooltip("서서 점프 키를 누르고 있으면 힘을 모은다. 이 시간만큼 모으면 최대 높이.")]
    public float superJumpChargeTime = 0.8f;
    [Tooltip("이 시간보다 짧게 누르면 일반 점프")]
    public float superJumpTapTime = 0.12f;
    public float superJumpMaxHeight = 3.5f;

    public bool Grounded { get; private set; }
    public float DefaultGravity { get; private set; }
    public float Gravity => Mathf.Abs(Physics2D.gravity.y) * DefaultGravity;
    /// <summary>공중에서 낸 가장 빠른 낙하 속도 (착지 충격파 판정).</summary>
    public float MaxFallSpeed { get; private set; }
    /// <summary>땅을 떠난 뒤 가장 높았던 발 높이 (내려찍기 높이).</summary>
    public float ApexY { get; private set; }

    float lastGroundedTime = -10f;
    float momentumTimer, momentumDecel; // 관성 구간: 이 동안은 걷기 속도보다 빠르면 약한 감속으로 미끄러진다

    public float SuperJumpT => Mathf.Clamp01((StateTime - superJumpTapTime) / Mathf.Max(0.01f, superJumpChargeTime - superJumpTapTime));
    public float SuperJumpLevel => State == PlayerState.SuperJumpCharge ? SuperJumpT : 0f;

    protected override void Awake()
    {
        base.Awake();
        DefaultGravity = rb.gravityScale;
    }

    /// <summary>FixedUpdate 시작: 관성 시간, 바닥 판정, 착지.</summary>
    public void BeginStep(float dt)
    {
        momentumTimer -= dt;
        Bounds b = col.bounds;
        var hit = Physics2D.BoxCast(new Vector2(b.center.x, b.min.y + 0.05f), new Vector2(b.size.x * 0.9f, 0.05f),
            0f, Vector2.down, 0.08f, P.groundMask);
        bool now = hit.collider && rb.linearVelocity.y <= 0.1f;

        if (!Grounded)
        {
            MaxFallSpeed = Mathf.Max(MaxFallSpeed, -rb.linearVelocity.y);
            ApexY = Mathf.Max(ApexY, transform.position.y);
        }
        if (now && !Grounded)
        {
            // 착지: 내려찍기 / 높은 곳에서 떨어진 충격파
            P.Slam.OnLand(Mathf.Max(0f, ApexY - transform.position.y), MaxFallSpeed);
            ResetAirTracking();
        }
        if (!now && Grounded) ApexY = transform.position.y; // 땅을 떠난 순간부터 최고점 추적
        Grounded = now;
        if (Grounded) lastGroundedTime = Time.time;
    }

    /// <summary>낙하 속도와 최고점 기록을 지금 위치에서 다시 시작한다 (착지, 순간 이동한 뒤 등).</summary>
    public void ResetAirTracking()
    {
        MaxFallSpeed = 0f;
        ApexY = transform.position.y;
    }

    public void ResetAirTracking(float apexY)
    {
        MaxFallSpeed = 0f;
        ApexY = apexY;
    }

    /// <summary>관성 구간 시작: time 동안 걷기 속도보다 빠르면 decel로 부드럽게 멈춘다.</summary>
    public void StartMomentum(float time, float decel)
    {
        momentumTimer = time;
        momentumDecel = decel;
    }

    public void ResetMotion(float y)
    {
        rb.gravityScale = DefaultGravity;
        momentumTimer = 0f;
        ResetAirTracking(y);
    }

    /// <summary>서 있거나 걷는 중.</summary>
    public void Locomotion(float dt)
    {
        float target = In.Move * walkSpeed * P.Modifiers.MoveSpeedScale;
        float accel = Grounded ? (Mathf.Abs(target) > 0.01f ? groundAccel : groundDecel) : airAccel;
        // 벽을 부순 직후: 관성으로 밀려 나간다. 끝까지 같은 감속으로 부드럽게 멈춘다
        // (걷기 속도 아래에서 일반 정지 감속으로 바뀌면 마지막에 뚝 멈추는 느낌이 난다. 멈춘 뒤 다시 걸을 때는 평소대로 가속)
        if (momentumTimer > 0f && Grounded && Mathf.Abs(rb.linearVelocity.x) > Mathf.Abs(target)) accel = momentumDecel;
        float vx = Mathf.MoveTowards(rb.linearVelocity.x, target, accel * dt);
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        if (In.Move != 0f && !P.LooksAtAim) P.SetFacing((int)Mathf.Sign(In.Move)); // 조준 모드와 가드 중에는 마우스 쪽을 본다
        P.SetState(Mathf.Abs(vx) > 0.1f ? PlayerState.Move : PlayerState.Idle);
        if (P.Modifiers.Allows(PlayerAction.Jump)) TryJump(true);
    }

    /// <summary>땅(코요테 타임 포함)에서만 점프. 멈춰 서 있으면 슈퍼 점프 모으기 시작, 움직이고 있으면 바로 일반 점프.</summary>
    public bool TryJump(bool allowSuper)
    {
        if (!In.JumpBuffered) return false;
        if (Time.time - lastGroundedTime > coyoteTime) return false;

        In.ConsumeJump();
        bool standing = Grounded && Mathf.Abs(In.Move) < 0.01f && Mathf.Abs(rb.linearVelocity.x) < 0.5f;
        if (allowSuper && standing && In.JumpHeld && P.Modifiers.Allows(PlayerAction.SuperJump))
        {
            P.SetState(PlayerState.SuperJumpCharge);
            return true;
        }
        Launch(jumpVelocity * Mathf.Sqrt(P.Modifiers.JumpScale)); // 높이 배율이므로 속도는 제곱근
        return true;
    }

    void Launch(float velocity)
    {
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, velocity);
        lastGroundedTime = -10f;
        if (Grounded) ApexY = transform.position.y;
        Grounded = false;
    }

    public void SuperJumpTick(float dt)
    {
        StateTime += dt;
        float vx = Mathf.MoveTowards(rb.linearVelocity.x, 0f, groundDecel * dt);
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        if (In.Move != 0f) P.SetFacing((int)Mathf.Sign(In.Move));

        if (!Grounded)
        {
            P.SetState(PlayerState.Idle);
            return;
        }
        if (!In.JumpHeld)
        {
            // 짧게 누르면 일반 점프, 오래 누를수록 최대 높이까지
            float t = SuperJumpT;
            float normalHeight = jumpVelocity * jumpVelocity / (2f * Gravity);
            float height = Mathf.Lerp(normalHeight, superJumpMaxHeight, t);
            P.SetState(PlayerState.Idle);
            Launch(Mathf.Sqrt(2f * Gravity * height));
            if (t > 0.5f) CameraRig.Shake(0.1f * t, 0.12f);
        }
    }

    /// <summary>몸 앞쪽에서 벽까지의 거리와 그 벽. 한쪽 방향 발판(도끼 발판 등)은 벽으로 보지 않는다.</summary>
    public float WallDistance(int dirX, float maxDistance, out Collider2D wall)
    {
        wall = null;
        Bounds b = col.bounds;
        Vector2 size = new(b.extents.x, b.size.y * 0.8f);
        float castHalf = b.extents.x * 0.5f;
        float best = float.PositiveInfinity;
        int n = Phys.BoxCast(b.center, size, 0f, new Vector2(dirX, 0f), castHalf + maxDistance, P.groundMask);
        for (int i = 0; i < n; i++)
        {
            var hit = Phys.Hits[i];
            if (hit.collider.usedByEffector) continue;
            float d = Mathf.Max(0f, hit.distance - castHalf);
            if (d < best) { best = d; wall = hit.collider; }
        }
        return best;
    }

    public float WallDistance(int dirX, float maxDistance) => WallDistance(dirX, maxDistance, out _);
}
