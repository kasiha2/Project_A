using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 도끼 기술.
/// - 던지기: 마우스 쪽으로 (조준 모드에서 누르고 있는 동안 비행, 떼면 회수).
/// - E 발판 오르기: 최고점이 박힌 도끼 발판 바로 위에 오는 포물선으로 튕겨 올라 발판에 쿵 하고 선다. 관절이 있으면 불가.
/// - Q 도끼 돌진: 박힌 도끼(관절이 있으면 첫 관절)로 일직선 돌진. 당긴 순간이 가장 빠르다.
///   벽: 부서지지 않으면 휘말린 적 압사 + 몸이 박힘, 부서지면 벽에 몰린 적과 함께 부수고 관성으로 밀려 나간다.
///   관절이 지형의 위쪽 모서리면 가장자리를 잡고 올라간다.
/// 두 기술 모두 짧게 사슬을 움켜쥐고 몸을 젖히는 예비 동작 뒤에 순간적으로 당긴다.
/// - Q로 방패에 박힌 도끼 쪽으로 돌진: 방패가 가벽처럼 사이의 적을 압사시키고 부서진다. 방패병은 최대 체력의 절반을 잃고 살아남아
///   크게 밀려나며 휘청인다. 주인공은 방패 앞에서 멈춘다 (ShieldImpact). 수치는 초안.
/// </summary>
public class PlayerAxeSkills : PlayerAbility
{
    [Header("Throw")]
    public float throwWindup = 0.1f;
    public float throwRecovery = 0.15f;

    [Header("Yank (E/Q 공통)")]
    [Tooltip("사슬을 움켜쥐고 몸을 젖히는 예비 동작 시간")]
    public float yankWindup = 0.08f;
    [Tooltip("E: 포물선 최고점이 (출발점과 발판 중 높은 쪽)보다 이만큼 위. 최고점에서 발판 위로 떨어진다")]
    public float pullArcHeight = 0.8f;
    [Tooltip("Q: 당긴 순간의 속도 배율 (점점 1로)")]
    public float yankBoost = 1.45f;
    public float yankBoostTime = 0.25f;

    [Header("Axe Dash (Q)")]
    public float axeDashSpeed = 24f;
    public float axeDashMaxTime = 1f;
    public float wallImpactRadius = 2.2f;
    public float wallImpactKnockback = 10f;
    [Tooltip("벽을 부순 뒤 남는 속도 비율 (돌진 속도 대비)")]
    public float breakThroughSpeedRatio = 0.6f;
    [Tooltip("벽을 부순 뒤 관성으로 미끄러지는 시간 (이동안 감속이 약하다)")]
    public float breakThroughSlideTime = 0.45f;
    public float breakThroughDecel = 10f;

    [Header("방패로 돌진 (Q)")]
    [Tooltip("방패가 부서질 때 방패병이 잃는 체력 (최대 체력 배율). 죽지는 않는다")]
    [Range(0, 1)] public float shieldBreakDamageRatio = 0.5f;
    [Tooltip("방패가 부서질 때 방패병이 밀려나는 속도 (돌진 방향, 위)")]
    public Vector2 shieldBreakKnock = new(9f, 4f);
    public float shieldBreakStun = 1f;

    Axe axe;
    bool thrown, yanked;
    Vector2 pullTarget;
    float pullFlightTime;
    bool dashToJoint, dashLedge, dashToShield;
    Enemy dashShield;
    Vector2 dashTarget, dashNormal, dashJoint;
    int ledgeInward;
    Vector2 ledgeTop;
    readonly HashSet<Component> hitSet = new();

    /// <summary>사슬을 움켜쥐고 몸을 젖히는 중 (외형용).</summary>
    public bool YankWindingUp => (State == PlayerState.Pull || State == PlayerState.AxeDash) && !yanked;

    protected override void Awake()
    {
        base.Awake();
        axe = P.axe;
    }

    void YankKick(Vector2 dir)
    {
        yanked = true;
        Sfx.Play("chain_yank");
        CameraRig.Shake(0.18f, 0.12f);
        CameraRig.HitStop(0.03f);
        if (Mathf.Abs(dir.x) > 0.05f) P.SetFacing(dir.x > 0f ? 1 : -1);
    }

    // ───────────────────────── 던지기 ─────────────────────────
    public void StartThrow()
    {
        P.SetState(PlayerState.Throw);
        thrown = false;
        if (In.Aiming)
        {
            Vector2 d = In.AimDir;
            if (Mathf.Abs(d.x) > 0.05f) P.SetFacing(d.x > 0f ? 1 : -1);
        }
        else if (In.Move != 0f) P.SetFacing((int)Mathf.Sign(In.Move));
    }

    public void ThrowTick(float dt)
    {
        StateTime += dt;
        if (Motor.Grounded)
        {
            float vx = Mathf.MoveTowards(rb.linearVelocity.x, 0f, Motor.groundDecel * dt);
            rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        }
        if (!thrown && StateTime >= throwWindup)
        {
            thrown = true;
            Vector2 dir;
            if (In.Aiming)
            {
                // 손에서 마우스 쪽으로 (마우스가 손에 너무 가까우면 몸 기준 조준 방향)
                Vector2 fromHand = In.AimPoint - (Vector2)P.hand.position;
                dir = fromHand.sqrMagnitude > 0.25f ? fromHand.normalized : In.AimDir;
            }
            else
            {
                dir = In.UpHeld ? new Vector2(Facing, 1f) : new Vector2(Facing, 0f); // 예전 조작
            }
            axe.Throw(P.hand.position, dir);
        }
        if (StateTime >= throwWindup + throwRecovery) P.SetState(PlayerState.Idle);
    }

    // ───────────────────────── E: 박힌 도끼 위로 튕겨 올라 발판에 서기 ─────────────────────────
    public void StartPull()
    {
        P.SetState(PlayerState.Pull);
        yanked = false;
        pullTarget = axe.PullTarget; // 도착 지점: 발판 위 (발 기준)
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
        float dx = pullTarget.x - transform.position.x;
        P.SetFacing(dx >= 0f ? 1 : -1);
        P.Plow.Begin(dx >= 0f ? 1 : -1, false);
    }

    public void PullTick(float dt)
    {
        StateTime += dt;
        if (axe.State != AxeState.Stuck) { StopHeavy(); return; }

        if (!yanked)
        {
            // 예비 동작: 사슬을 움켜쥐고 버틴다
            rb.linearVelocity = Vector2.zero;
            if (StateTime < yankWindup) return;

            // 당김: 출발 → (올라가며) 최고점 → (떨어지며) 발판 위. 최고점에서 발판 쪽으로 떨어지므로 벽을 넘어가지 않는다.
            Vector2 start = transform.position;
            float g = Motor.Gravity;
            float peak = Mathf.Max(start.y, pullTarget.y) + pullArcHeight;
            float tUp = Mathf.Sqrt(2f * (peak - start.y) / g);
            float tDown = Mathf.Sqrt(2f * (peak - pullTarget.y) / g);
            float T = tUp + tDown;
            Vector2 v = new((pullTarget.x - start.x) / T, g * tUp);
            rb.gravityScale = Motor.DefaultGravity;
            rb.linearVelocity = v;
            pullFlightTime = T;
            YankKick(v);
            return;
        }

        float flight = StateTime - yankWindup;
        Vector2 vel = rb.linearVelocity;
        if (vel.sqrMagnitude > 0.01f) P.Plow.Step(vel.normalized, vel.magnitude);
        if ((Motor.Grounded && flight > 0.08f) || flight > pullFlightTime + 0.6f) StopHeavy();
    }

    /// <summary>
    /// E·Q를 끝내고 그 자리에서 쿵 멈춘다: 옆으로 가던 속도를 없애고(발판·방패 앞에서 무거운 몸이 멈춰 선다, 벽을 넘어가지 않게)
    /// 중력을 되돌린다. 휘말린 적 처리는 상태가 바뀌는 순간 PlayerPlow가 한다.
    /// </summary>
    void StopHeavy()
    {
        rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, rb.linearVelocity.y));
        rb.gravityScale = Motor.DefaultGravity;
        Motor.ResetAirTracking();
        dashToShield = false;
        dashShield = null;
        P.SetState(PlayerState.Idle);
    }

    // ───────────────────────── Q: 박힌 도끼(또는 첫 사슬 관절)로 돌진 ─────────────────────────
    public void StartDash()
    {
        P.SetState(PlayerState.AxeDash);
        yanked = false;
        Bounds b = col.bounds;
        Vector2 ext = b.extents;
        Vector2 centerOffset = (Vector2)b.center - (Vector2)transform.position;
        dashToJoint = axe.JointCount > 0;
        dashLedge = false;
        dashToShield = !dashToJoint && axe.StuckInShield;
        dashShield = dashToShield ? axe.StuckEnemy : null;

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
                float cornerX = ledgeInward > 0 ? jb.min.x : jb.max.x;
                ledgeTop = new Vector2(cornerX + ledgeInward * (ext.x + 0.15f), jb.max.y + 0.02f);
                // 매달리는 자리: 벽 옆, 손이 모서리에 닿는 높이
                dashTarget = new Vector2(cornerX - ledgeInward * (ext.x + 0.06f), jb.max.y - P.WallStick.ledgeHangDrop);
            }
            else
            {
                // 가장자리를 잡을 수 없는 모서리(아래쪽 모서리 등): 몸 중심을 모서리에 두면 몸과 손이 지형 속에 파묻혀
                // 사슬 판정이 어긋난다. 모서리 바깥 대각선 쪽에 몸이 모서리에 닿도록 붙인다.
                Vector2 outward = jc ? new Vector2(Mathf.Sign(j.x - jb.center.x), Mathf.Sign(j.y - jb.center.y)) : -dashNormal;
                Vector2 corner = jc ? new Vector2(outward.x > 0f ? jb.max.x : jb.min.x, outward.y > 0f ? jb.max.y : jb.min.y) : j;
                Vector2 centerTarget = corner + new Vector2(outward.x * (ext.x + 0.03f), outward.y * (ext.y + 0.03f));
                dashTarget = centerTarget - centerOffset;
            }
        }
        else if (dashToShield)
        {
            dashTarget = ShieldDashTarget();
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
        P.SetFacing(dirX >= 0f ? 1 : -1);
        // 도끼 돌진은 부서지는 벽 앞에서도 적을 더미로 쌓는다: 벽에 부딪히는 순간 적은 벽과 함께 압사하고, 벽은 부서진다
        P.Plow.Begin(dirX >= 0f ? 1 : -1, false);
    }

    public void DashTick(float dt)
    {
        StateTime += dt;
        if (!yanked)
        {
            rb.linearVelocity = Vector2.zero;
            if (StateTime < yankWindup) return;
            YankKick(dashTarget - (Vector2)transform.position);
        }

        // 방패는 움직인다: 도착 지점을 매번 다시 잡는다
        if (dashToShield)
        {
            if (!axe.StuckInShield || axe.StuckEnemy != dashShield) { StopHeavy(); return; }
            dashTarget = ShieldDashTarget();
        }

        // 당긴 순간이 가장 빠르고, 점점 기본 속도로 (튕겨 나가는 느낌)
        float t = StateTime - yankWindup;
        float speed = axeDashSpeed * Mathf.Lerp(yankBoost, 1f, Mathf.Clamp01(t / yankBoostTime));
        Vector2 to = dashTarget - (Vector2)transform.position;
        bool arrived = to.magnitude <= speed * dt;
        bool blocked = t > 0.08f && rb.linearVelocity.magnitude < speed * 0.25f;
        // 날아가는 중에 도끼가 회수됐다 (박힌 벽이 사라짐, 지형에 묻힘 등의 안전장치): 허공에서 벽 충돌을 일으키지 않고 멈춘다
        if (axe.State != AxeState.Stuck && !arrived && !blocked) { StopHeavy(); return; }
        if (arrived || blocked || t > axeDashMaxTime || axe.State != AxeState.Stuck)
        {
            if (arrived) rb.position = dashTarget;
            if (dashToJoint) ArriveAtJoint(speed);
            else if (dashToShield) { if (axe.StuckInShield) ShieldImpact(); else StopHeavy(); }
            else WallImpact(); // 벽에 정확히 붙인 채로 충돌 처리
            return;
        }
        Vector2 dir = to.normalized;
        rb.linearVelocity = dir * speed;
        P.Plow.Step(dir, speed);
    }

    /// <summary>방패 앞면에 몸이 붙는 자리 (몸 중심이 방패 높이).</summary>
    Vector2 ShieldDashTarget()
    {
        Bounds b = col.bounds;
        Vector2 centerOffset = (Vector2)b.center - (Vector2)transform.position;
        dashNormal = axe.StuckNormal;
        Vector2 face = dashShield.Shield.FacePoint;
        Vector2 centerTarget = new(face.x + dashNormal.x * (b.extents.x + 0.02f), face.y);
        return centerTarget - centerOffset;
    }

    /// <summary>
    /// 방패에 부딪힘: 방패가 가벽처럼 사이의 적을 한꺼번에 압사시키고 부서진다.
    /// 방패병은 최대 체력의 절반을 잃고(죽지 않는다) 크게 밀려나며 휘청인다. 주인공은 그 자리에서 멈춘다. 도끼는 손으로.
    /// </summary>
    void ShieldImpact()
    {
        var e = dashShield;
        int dirX = e.transform.position.x >= transform.position.x ? 1 : -1;
        Vector2 point = e.Shield.FacePoint;

        e.plowImmuneUntil = Time.time + 0.3f; // 방패병은 압사하지 않는다 (사이의 적만)
        var plow = P.Plow;
        plow.GatherAtImpact(dirX);
        plow.CrushCarried(dirX, false);

        e.Shield.Clang(point, 2f);
        e.Shield.SplitBy(dirX);
        int dmg = Mathf.Max(1, Mathf.CeilToInt(e.Health.maxHp * shieldBreakDamageRatio));
        e.Damage(dmg, true);
        e.Motor.Knock(new Vector2(dirX * shieldBreakKnock.x, shieldBreakKnock.y), shieldBreakStun);
        e.Stun(shieldBreakStun);
        e.View.Flash(new Vector2(dirX, 0f));

        Effects.Flash(point, new Vector2(0.35f, 3f), new Color(1f, 0.95f, 0.8f, 0.8f), 0.12f);
        Effects.Debris(e.Col.bounds, e.Shield.shieldColor, 14, new Vector2(dirX * 6f, 4f), 1.3f);
        CameraRig.HitStop(0.12f);
        CameraRig.Shake(0.45f, 0.3f);
        CameraRig.ScreenFlash(0.5f);

        axe.Catch();
        StopHeavy();
    }

    /// <summary>사슬 관절에 도착: 그 관절은 풀리고, 위쪽 모서리면 가장자리를 잡고 올라간다.</summary>
    void ArriveAtJoint(float speed)
    {
        axe.ConsumeJointAt(dashJoint);
        Motor.ResetAirTracking();
        if (dashLedge)
        {
            P.WallStick.StartLedgeClimb(ledgeInward, ledgeTop);
            return;
        }
        rb.gravityScale = Motor.DefaultGravity;
        Vector2 off = dashTarget - (Vector2)transform.position;
        Vector2 dir = off.sqrMagnitude > 0.0001f ? off.normalized : rb.linearVelocity.normalized;
        rb.linearVelocity = dir * speed * 0.3f;
        P.SetState(PlayerState.Idle);
    }

    /// <summary>
    /// 벽을 꽝 들이받는다. 도끼는 자동 회수.
    /// - 부서지지 않는 벽: 휘말린 적(벽 앞 더미 포함)을 한꺼번에 압사하고, 몸이 벽에 박힌다.
    /// - 부서지는 벽: 벽에 몰린 적은 벽과 함께 압사하고, 벽을 부순 뒤 관성으로 계속 밀려 나간다 (벽에서 먼 적만 구멍 너머로 날린다).
    /// 주변의 다른 적은 벽 충격파로 튕겨 낸다.
    /// </summary>
    void WallImpact()
    {
        Sfx.Play("wall_crash");
        int dirX = -dashNormal.x >= 0f ? 1 : -1; // 벽 쪽 방향
        Vector2 dashDir = -dashNormal;
        Vector2 point = axe.transform.position;
        var wallCol = axe.StuckCollider;
        Breakable wall = wallCol ? wallCol.GetComponent<Breakable>() : null;
        bool breaks = wall && wall.gameObject.activeInHierarchy && wall.Accepts(HitType.Charge);

        var plow = P.Plow;
        plow.GatherAtImpact(dirX);
        if (breaks)
        {
            // 벽이 부서지기 전에 벽까지 거리를 재서 벽에 몰린 적만 압사, 나머지는 구멍 너머로 날린다
            plow.CrushCarried(dirX, true);
            wall.TakeHit(new HitInfo { damage = 99, type = HitType.Charge, point = point, power = 1f });
            plow.Launch(dirX, axeDashSpeed * breakThroughSpeedRatio);
        }
        else
        {
            plow.CrushCarried(dirX, false);
        }

        // 벽 충격파: 주변 적을 벽 반대쪽으로 튕겨 낸다
        hitSet.Clear();
        int n = Phys.OverlapCircle(point, wallImpactRadius, P.EnemyMask);
        for (int i = 0; i < n; i++)
        {
            var target = Phys.Overlaps[i].GetComponentInParent<IHittable>();
            if (target == null || !hitSet.Add((Component)target)) continue;
            if (target is Enemy e && (!e.Alive || e.Motor.Flying)) continue; // 방금 날려 보낸 적은 그대로 둔다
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
        CameraRig.ScreenFlash(0.5f);

        axe.Catch();
        Motor.ResetAirTracking();
        P.Debuffs.NotifyAxeDashImpact(); // 중압: 돌판이 깨진다

        if (breaks)
        {
            // 엄청난 무게 + 속도 = 멈출 수 없는 관성: 벽을 부수고도 계속 밀려 나간다 (벽은 위에서 이미 부쉈다)
            rb.gravityScale = Motor.DefaultGravity;
            rb.linearVelocity = new Vector2(dashDir.x * axeDashSpeed * breakThroughSpeedRatio, Mathf.Min(0f, dashDir.y * axeDashSpeed));
            Motor.StartMomentum(breakThroughSlideTime, breakThroughDecel);
            P.SetState(PlayerState.Move);
        }
        else
        {
            P.WallStick.Embed(dirX, dashNormal, point, wallCol);
        }
    }
}
