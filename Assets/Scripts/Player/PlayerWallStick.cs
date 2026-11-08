using UnityEngine;

/// <summary>
/// 벽에 박힘 (관성 돌진 / 도끼 돌진으로 부서지지 않는 벽을 들이받았을 때)과 가장자리 잡고 올라가기.
/// - 튕겨 나오지 않고 몸의 일부(wallEmbedDepth)가 벽 속으로 파고들어 박힌 채 멈춘다.
/// - 방향키를 한 번 뗐다 다시 누르거나, 반대 방향, 점프를 누르면 몸을 뽑아내며 빠져나온다.
/// - 벽 꼭대기가 손에 닿는 높이(ledgeReach)이고 그 위가 비어 있으면, 벽 쪽 방향키 / W / 점프로 가장자리를 잡고 올라간다.
/// </summary>
public class PlayerWallStick : PlayerAbility
{
    [Header("Wall Stick")]
    [Tooltip("부서지지 않는 벽에 몸이 파고드는 깊이 (몸 너비 대비)")]
    [Range(0, 0.5f)] public float wallEmbedDepth = 0.25f;
    [Tooltip("박힌 뒤 이 시간이 지나야 빠져나올 수 있다 (충돌 직후 입력으로 바로 빠지는 것 방지)")]
    public float wallStickMinTime = 0.15f;
    [Tooltip("벽에서 몸을 뽑아내는 데 걸리는 시간")]
    public float wallExitTime = 0.18f;

    [Header("Ledge Grab (가장자리 잡고 올라가기)")]
    [Tooltip("매달릴 때 발이 모서리보다 이만큼 아래")]
    public float ledgeHangDrop = 1.5f;
    public float ledgeHangTime = 0.1f;
    public float ledgeClimbTime = 0.28f;
    [Tooltip("벽에 박혔을 때 벽 꼭대기가 발에서 이 높이 안이면 가장자리를 잡고 올라갈 수 있다")]
    public float ledgeReach = 2.4f;

    static readonly Color WallDebrisColor = new(0.35f, 0.36f, 0.38f);

    /// <summary>박힌 벽 쪽 방향 (외형용).</summary>
    public int ImpactDirX { get; private set; } = 1;

    Vector2 stickFlushPos, stickNormal, exitFrom;
    bool inputArmed;   // 박힐 때 누르고 있던 방향키를 한 번 뗐다
    bool canClimb;     // 박힌 벽의 꼭대기를 잡고 올라갈 수 있다
    int ledgeInward;
    Vector2 ledgeTop, ledgeFrom;

    /// <summary>
    /// 몸의 일부가 벽 속으로 파고들어 박힌 채 멈춘다. 지금 위치가 벽 표면에 몸이 붙은 위치라고 가정한다.
    /// 물리 엔진이 밀어내지 않도록 박혀 있는 동안은 Kinematic으로 고정한다.
    /// </summary>
    public void Embed(int dirX, Vector2 wallNormal, Vector2 point, Collider2D wall)
    {
        Effects.Debris(new Bounds(point, new Vector3(0.4f, 1.5f, 0f)), WallDebrisColor, 12, wallNormal * 5f, 0.8f);
        ImpactDirX = dirX;
        P.SetFacing(dirX);
        stickFlushPos = rb.position;
        stickNormal = wallNormal;
        rb.linearVelocity = Vector2.zero;
        rb.gravityScale = 0f;
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.position = stickFlushPos + new Vector2(dirX, 0f) * (col.bounds.size.x * wallEmbedDepth);
        P.View.SetBehindWall(true);
        P.SetState(PlayerState.WallStick);
        inputArmed = In.Move == 0f;
        canClimb = FindWallLedge(wall, dirX);
    }

    /// <summary>박힌 벽의 꼭대기가 손이 닿는 높이이고 그 위가 비어 있으면 가장자리 잡기 정보를 채운다.</summary>
    bool FindWallLedge(Collider2D wall, int dirX)
    {
        if (!wall) return false;
        Bounds wb = wall.bounds;
        float rise = wb.max.y - stickFlushPos.y;
        if (rise < 0.3f || rise > ledgeReach) return false;
        Bounds b = col.bounds;
        float faceX = dirX > 0 ? wb.min.x : wb.max.x;
        Vector2 top = new(faceX + dirX * (b.extents.x + 0.15f), wb.max.y + 0.02f);
        // 올라설 자리가 비어 있어야 한다 (한쪽 방향 발판은 무시)
        int n = Phys.OverlapBox(top + new Vector2(0f, b.extents.y + 0.05f), new Vector2(b.size.x * 0.9f, b.size.y * 0.9f), 0f, P.groundMask);
        for (int i = 0; i < n; i++)
            if (!Phys.Overlaps[i].usedByEffector) return false;
        ledgeInward = dirX;
        ledgeTop = top;
        return true;
    }

    /// <summary>벽에 박혀 있다. 이동하거나 점프 키를 누르면 빠져나오기 시작한다.</summary>
    public void StickTick(float dt)
    {
        StateTime += dt;
        rb.linearVelocity = Vector2.zero;
        // 박힐 때 누르고 있던 방향키(관성 돌진)로 바로 빠져나오지 않도록: 한 번 뗐다가 다시 누르거나,
        // 벽 반대 방향을 누르거나, 점프를 누르면 빠져나온다
        if (In.Move == 0f) inputArmed = true;
        bool pressAway = In.Move * ImpactDirX < 0f;
        bool pressToward = inputArmed && In.Move * ImpactDirX > 0f;
        bool jumpPressed = In.JumpBuffered;
        if (StateTime < wallStickMinTime) return;

        Vector2 wallPoint = (Vector2)col.bounds.center + new Vector2(ImpactDirX * col.bounds.extents.x, 0f);

        // 벽 꼭대기가 손에 닿으면: 벽 쪽 방향키 / W / 점프 → 가장자리를 잡고 올라간다 (반대 방향키는 빠져나와 떨어진다)
        if (canClimb && !pressAway && (pressToward || In.UpHeld || jumpPressed))
        {
            In.ConsumeJump();
            P.View.SetBehindWall(false);
            Effects.Debris(new Bounds(wallPoint, new Vector3(0.3f, 1.4f, 0f)), WallDebrisColor, 6, stickNormal * 2f + Vector2.up * 2f, 0.6f);
            StartLedgeClimb(ledgeInward, ledgeTop);
            return;
        }

        if ((inputArmed && In.Move != 0f) || pressAway || jumpPressed)
        {
            In.ConsumeJump();
            exitFrom = rb.position;
            P.SetState(PlayerState.WallExit);
            Effects.Debris(new Bounds(wallPoint, new Vector3(0.3f, 1.4f, 0f)), WallDebrisColor, 8, stickNormal * 3f, 0.6f);
            CameraRig.Shake(0.12f, 0.15f);
        }
    }

    /// <summary>벽에서 몸을 뽑아낸다.</summary>
    public void ExitTick(float dt)
    {
        StateTime += dt;
        float t = Mathf.Clamp01(StateTime / wallExitTime);
        float eased = 1f - (1f - t) * (1f - t);
        rb.MovePosition(Vector2.Lerp(exitFrom, stickFlushPos + stickNormal * 0.05f, eased));
        if (t >= 1f) Release();
    }

    void Release()
    {
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = Motor.DefaultGravity;
        rb.linearVelocity = Vector2.zero;
        P.View.SetBehindWall(false);
        P.SetState(PlayerState.Idle);
    }

    // ───────────────────────── 가장자리 잡고 올라가기 ─────────────────────────
    /// <summary>모서리에 잠깐 매달렸다가 몸을 끌어올려 top(발 위치)에 선다. inward: 올라서는 쪽 방향.</summary>
    public void StartLedgeClimb(int inward, Vector2 top)
    {
        P.SetState(PlayerState.LedgeClimb);
        ledgeInward = inward;
        ledgeTop = top;
        ledgeFrom = rb.position;
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;
        P.SetFacing(inward);
        CameraRig.Shake(0.1f, 0.1f);
    }

    public void ClimbTick(float dt)
    {
        StateTime += dt;
        if (StateTime < ledgeHangTime) return; // 잠깐 매달린다
        float k = Mathf.Clamp01((StateTime - ledgeHangTime) / ledgeClimbTime);
        // 먼저 몸을 끌어올리고(위로 빨리) 나중에 넘어간다(옆으로 늦게)
        float ky = 1f - (1f - k) * (1f - k);
        float kx = k * k;
        rb.MovePosition(new Vector2(Mathf.Lerp(ledgeFrom.x, ledgeTop.x, kx), Mathf.Lerp(ledgeFrom.y, ledgeTop.y, ky)));
        if (k >= 1f)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = Motor.DefaultGravity;
            rb.linearVelocity = Vector2.zero;
            Motor.ResetAirTracking(ledgeTop.y);
            P.SetState(PlayerState.Idle);
        }
    }
}
