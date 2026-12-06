using UnityEngine;

/// <summary>
/// 관성 돌진 (Shift + 이동): 출발은 느리지만 가속이 붙으면 앞의 적을 휘말리게 해서 밀고 간다.
/// - 적을 밀어도 끊기지 않는다. 2명부터 밀고 있는 수만큼 가속이 느려진다(최저 chargeMinAccelRatio).
/// - 부서지는 벽: chargeBreakMinSpeed(7) 이상이면 부순다. 부수는 순간 속도가 60%로 떨어지고, 계속 누르면 다시 가속, 떼면 관성으로 미끄러진다.
///   그보다 느리면 벽이 흔들리며 금만 가고 몸은 쿵 하고 멈춘다 (도움닫기가 필요하다. 붙어 있는 가벽은 차지 공격이나 Q로 부순다).
/// - 휘말린 적은 PlayerPlow가 몸 앞 2칸 안의 더미로 밀고 간다 (최대 10명, 넘치면 머리 위로 튕겨 넘어간다).
/// - 부서지지 않는 벽: chargeEmbedMinSpeed 이상으로 부딪히면 휘말린 적을 압사하고 몸이 벽에 박힌다.
/// </summary>
public class PlayerCharge : PlayerAbility
{
    public float chargeMaxSpeed = 12f;
    public float chargeAccel = 6f;
    [Tooltip("몸통 앞면 판정 상자 높이 (y만 쓴다)")]
    public Vector2 chargeBoxSize = new(0.6f, 1.5f);
    [Tooltip("이 속도 이상으로 부서지지 않는 벽에 부딪히면 몸이 벽에 박힌다")]
    public float chargeEmbedMinSpeed = 7f;
    [Tooltip("부서지는 벽을 부수는 데 필요한 속도. 이보다 느리면 금만 가고 멈춘다 (초안)")]
    public float chargeBreakMinSpeed = 7f;
    [Tooltip("관성 돌진으로 벽을 부술 때 남는 속도 비율")]
    [Range(0, 1)] public float chargeBreakSpeedRatio = 0.6f;
    [Tooltip("벽을 부순 직후 돌진 키를 뗐을 때: 이 감속으로 관성에 밀려 나간다 (보통 정지 감속 28보다 약하다)")]
    public float chargeBreakSlideDecel = 8f;
    [Tooltip("관성 구간 길이. 이 동안은 걷기 속도 아래로 떨어져도 같은 감속으로 부드럽게 멈춘다")]
    public float chargeBreakSlideTime = 1.2f;
    [Tooltip("밀고 있는 적이 1명 늘 때마다 가속이 줄어드는 정도 (2명부터 적용)")]
    public float chargeResistPerEnemy = 0.4f;
    [Tooltip("적을 아무리 많이 밀어도 이 비율 이상의 가속은 유지한다")]
    [Range(0.1f, 1f)] public float chargeMinAccelRatio = 0.35f;

    int dir;
    int pushingCount;
    bool spent; // 버티는 적을 밀다 힘이 다해 멈췄다: 돌진 키를 한 번 떼야 다시 돌진한다

    /// <summary>돌진을 시작할 수 있는가 (힘이 다해 멈춘 뒤에는 돌진 키를 한 번 떼야 한다).</summary>
    public bool CanBegin => !spent;

    /// <summary>매 물리 스텝 (PlayerController): 돌진 키를 떼면 다시 돌진할 수 있다.</summary>
    public void TrackRelease()
    {
        if (!In.ChargeHeld) spent = false;
    }

    /// <summary>지금 속도가 걷기 속도에서 최대 돌진 속도 사이 어디쯤인지 (0~1).</summary>
    public float ChargeLevel => Mathf.Clamp01((Mathf.Abs(rb.linearVelocity.x) - Motor.walkSpeed) / (chargeMaxSpeed - Motor.walkSpeed));

    public void Begin()
    {
        P.SetState(PlayerState.Charge);
        dir = (int)Mathf.Sign(In.Move);
        P.SetFacing(dir);
        // 관성 돌진은 부서지는 벽을 부순다: 그 벽 앞에 쌓인 적은 압사하지 않고 벽째 밀고 나가 끝에 날린다
        P.Plow.Begin(dir, true);
        pushingCount = 0;
    }

    /// <summary>밀고 있는 적 수에 따른 가속 배율. 1명까지는 영향 없음, 2명부터 조금씩 느려진다.</summary>
    float AccelMultiplier(int pushing)
    {
        if (pushing <= 1) return 1f;
        return Mathf.Max(chargeMinAccelRatio, 1f / (1f + chargeResistPerEnemy * (pushing - 1)));
    }

    public void Tick(float dt)
    {
        bool keep = In.ChargeHeld && Motor.Grounded && In.Move != 0f && (int)Mathf.Sign(In.Move) == dir
                    && P.Modifiers.Allows(PlayerAction.Charge);
        if (!keep)
        {
            // 돌진을 멈춰도 관성은 남는다 (Locomotion이 천천히 감속)
            P.SetState(PlayerState.Move);
            Motor.TryJump(false);
            return;
        }

        var plow = P.Plow;
        float prevSpeed = Mathf.Abs(rb.linearVelocity.x);
        float speed = Mathf.MoveTowards(Mathf.Max(prevSpeed, Motor.walkSpeed * 0.5f), chargeMaxSpeed,
            chargeAccel * AccelMultiplier(pushingCount) * dt);
        // 관성 돌진에 버티는 적(방패병 등)을 밀고 있으면 가속하지 못하고 점점 느려진다
        var resist = plow.Resisting;
        if (resist) speed = Mathf.MoveTowards(prevSpeed, 0f, resist.resistDecel * dt);
        float level = Mathf.Clamp01((speed - Motor.walkSpeed) / (chargeMaxSpeed - Motor.walkSpeed));

        Bounds b = col.bounds;
        // 몸통 앞면에 닿는 얇은 상자 (도끼 끝이 아니라 몸이 닿아야 한다)
        Vector2 frontSize = new(plow.contactMargin * 2f, chargeBoxSize.y);
        Vector2 center = new(b.center.x + dir * (b.extents.x + plow.contactMargin), b.center.y + 0.1f);

        // 부서지는 벽: 속도와 상관없이 부순다.
        // 물리 충돌로 먼저 멈추지 않도록, 이번 스텝에 닿을 벽을 미리 감지해서 부딪히기 직전에 부순다.
        // 너무 느리면(chargeBreakMinSpeed 미만) 부서지지 않고 쿵 하고 멈춘다.
        float reach = Mathf.Max(prevSpeed, speed) * dt * 1.5f + plow.contactMargin;
        bool fast = prevSpeed >= chargeBreakMinSpeed;
        bool broke = false;
        for (int guard = 0; guard < 4; guard++)
        {
            float d = Motor.WallDistance(dir, reach, out Collider2D ahead);
            if (!ahead || d > reach || !IsBreakable(ahead)) break;
            if (!fast) { Bump(ahead, center); return; }
            if (!TryBreak(ahead, center, level)) break;
            broke = true;
        }
        int n = Phys.OverlapBox(center, frontSize, 0f, P.groundMask); // 이미 닿아 있는 경우
        for (int i = 0; i < n; i++)
        {
            var c = Phys.Overlaps[i];
            if (!IsBreakable(c)) continue;
            if (!fast) { Bump(c, center); return; }
            broke |= TryBreak(c, center, level);
        }
        if (broke) speed = BreakSlowdown(prevSpeed, speed);

        // 부서지지 않는 벽: 충분히 빠르면 몸이 벽에 박힌다
        float wallDist = Motor.WallDistance(dir, prevSpeed * dt * 2f + 0.1f, out Collider2D wall);
        if (wall && prevSpeed >= chargeEmbedMinSpeed && wallDist <= prevSpeed * dt * 1.5f + 0.03f && !IsBreakable(wall))
        {
            WallImpact(wallDist, prevSpeed, wall);
            return;
        }

        // 적: 휘말리게 해서 몸 앞에서 밀고 간다. 적 더미째 부서지는 벽을 부수면 몸으로 부술 때와 같이 감속
        pushingCount = plow.Step(new Vector2(dir, 0f), speed);
        if (plow.Resisting && speed <= plow.Resisting.stopSpeed)
        {
            // 힘이 다해 멈춘다: 튕겨 나거나 휘청이지 않는다 (밀던 적은 그 자리에 남는다)
            rb.linearVelocity = new Vector2(dir * speed, rb.linearVelocity.y);
            P.SetState(PlayerState.Move);
            spent = true;
            return;
        }
        if (plow.BrokeWallThisStep && !broke) speed = BreakSlowdown(prevSpeed, speed);

        rb.linearVelocity = new Vector2(dir * speed, rb.linearVelocity.y);

        if (Motor.TryJump(false)) { P.SetState(PlayerState.Move); return; }
        if (In.AttackBuffered && P.Modifiers.Allows(PlayerAction.Attack)) P.Melee.StartAttack(0);
    }

    static bool IsBreakable(Collider2D c) => c && c.gameObject.activeInHierarchy && c.TryGetComponent(out Breakable br) && br.Accepts(HitType.Charge);

    /// <summary>느리게 부서지는 벽에 닿음: 벽이 흔들리며 금만 가고, 몸은 쿵 하고 멈춘다. 돌진 키를 한 번 떼야 다시 돌진한다.</summary>
    void Bump(Collider2D wall, Vector2 point)
    {
        if (wall.TryGetComponent(out Breakable br)) br.Bump(point);
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        P.SetState(PlayerState.Move);
        spent = true;
    }

    bool TryBreak(Collider2D c, Vector2 point, float level)
    {
        if (!c.TryGetComponent(out Breakable br) || !br.Accepts(HitType.Charge) || !P.Plow.BrokenWalls.Add(br)) return false;
        br.TakeHit(new HitInfo { damage = 99, type = HitType.Charge, point = point, power = level });
        return true;
    }

    /// <summary>벽을 부수며 속도가 60%로 떨어진다. 계속 누르고 있으면 다시 가속, 손을 떼면 그 속도에서 빠르게 줄며 관성으로 밀려 나간다.</summary>
    float BreakSlowdown(float prevSpeed, float speed)
    {
        Motor.StartMomentum(chargeBreakSlideTime, chargeBreakSlideDecel);
        return Mathf.Max(prevSpeed, speed) * chargeBreakSpeedRatio;
    }

    /// <summary>부서지지 않는 벽에 부딪힘: 휘말린 적은 한꺼번에 압사, 몸은 벽에 박힌다.</summary>
    void WallImpact(float wallDist, float impactSpeed, Collider2D wall)
    {
        Sfx.Play("wall_crash");
        rb.position += new Vector2(dir * wallDist, 0f); // 벽 표면에 딱 붙인다
        Bounds b = col.bounds;
        Vector2 point = new(b.center.x + dir * b.extents.x, b.center.y);

        var plow = P.Plow;
        plow.GatherAtImpact(dir);
        plow.CrushCarried(dir, true);

        float k = Mathf.InverseLerp(chargeEmbedMinSpeed, chargeMaxSpeed, impactSpeed);
        Effects.Flash(point, new Vector2(0.35f, 3f), new Color(1f, 0.95f, 0.8f, 0.8f), 0.12f);
        CameraRig.HitStop(0.06f + 0.05f * k);
        CameraRig.Shake(0.25f + 0.2f * k, 0.3f);
        P.WallStick.Embed(dir, new Vector2(-dir, 0f), point, wall);
    }
}
