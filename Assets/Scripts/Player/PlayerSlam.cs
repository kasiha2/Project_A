using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 무게를 이용한 행동: 공중에서 S로 내려찍기, 높은 곳에서 떨어질 때 착지 충격파.
/// 내려찍기 충격파는 떨어진 높이만큼 넓어지고, 약한 바닥은 일정 높이(Breakable.minSlamHeight) 이상에서만 부서진다.
/// </summary>
public class PlayerSlam : PlayerAbility
{
    [Tooltip("이 속도 이상으로 떨어지다 착지하면 충격파")]
    public float shockwaveFallSpeed = 15f;
    public float slamSpeed = 24f;
    public float shockwaveRadius = 2.5f;
    public float slamShockwaveRadius = 3f;
    [Tooltip("내려찍기 충격파가 떨어진 높이 1칸마다 넓어지는 정도")]
    public float slamRadiusPerHeight = 0.3f;
    public float shockwaveKnockback = 10f;
    public float slamRecovery = 0.25f;

    [Header("Enemies under feet")]
    [Tooltip("적을 밟고 서면(땅이 아니라 적 위) 그 적을 옆으로 밀어내는 속도 (적 머리 위에 얹혀 갇히지 않게)")]
    public float stepOffShove = 7f;
    [Tooltip("내려찍기가 적 위에 떨어지면 발밑 적을 옆으로 쳐내는 속도")]
    public float slamUnderfootShove = 10f;

    bool landed;
    float fallTime; // 내려찍기를 시작한 뒤 아직 착지하지 못한 시간
    bool struckEnemy; // 내려찍기가 땅보다 먼저 적에게 닿아 충격파를 터뜨렸다
    readonly HashSet<Component> hitSet = new();

    public void Begin()
    {
        Motor.EndHang();
        P.SetState(PlayerState.Slam);
        landed = false;
        struckEnemy = false;
        fallTime = 0f;
        rb.linearVelocity = new Vector2(0f, -slamSpeed);
    }

    public void Tick(float dt)
    {
        if (!landed)
        {
            // 땅보다 먼저 적 위에 떨어지면 그 자리에서 충격파가 터지고 발밑 적은 옆으로 쳐낸다.
            // (전에는 땅에 닿을 때까지 내려찍기가 끝나지 않아, 발밑에 적이 있으면 계속 갇혀 있었다)
            if (!struckEnemy && EnemiesUnderFeet() > 0)
            {
                float drop = Mathf.Max(0f, Motor.ApexY - transform.position.y);
                Shockwave(slamShockwaveRadius + slamRadiusPerHeight * drop, HitType.Slam, drop);
                P.Debuffs.NotifySlam(drop);
                ShoveUnderfoot(slamUnderfootShove, 0.4f);
                struckEnemy = true;
            }
            fallTime += dt;
            if (struckEnemy)
            {
                // 적 위에서 터뜨린 뒤에도 그 적이 비켜나지 못하면(벽, 다른 적, 수장처럼 덜 밀리는 적) 그 위에 계속 얹혀 갇힌다:
                // 매번 다시 옆으로 쳐내고, 더 내려가지 못한 채 잠깐 지나면 착지한 것으로 보고 끝낸다 (그 뒤는 StepOffEnemies가 내려선다)
                if (EnemiesUnderFeet() > 0) ShoveUnderfoot(slamUnderfootShove, 0.4f);
                if (fallTime > 0.2f && rb.linearVelocity.y > -1f) { landed = true; StateTime = 0f; return; }
            }
            if (fallTime > 3f) { landed = true; StateTime = 0f; return; } // 무엇에 걸려도 내려찍기에 영영 갇히지 않게
            rb.linearVelocity = new Vector2(0f, Mathf.Min(rb.linearVelocity.y, -slamSpeed));
            return;
        }
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        StateTime += dt;
        if (StateTime >= slamRecovery) P.SetState(PlayerState.Idle);
    }

    /// <summary>착지한 순간 (PlayerMotor가 부른다).</summary>
    public void OnLand(float dropHeight, float maxFallSpeed)
    {
        if (State == PlayerState.Slam)
        {
            if (!struckEnemy) // 적 위에서 이미 터졌으면 땅에서 다시 터뜨리지 않는다
            {
                Shockwave(slamShockwaveRadius + slamRadiusPerHeight * dropHeight, HitType.Slam, dropHeight);
                P.Debuffs.NotifySlam(dropHeight); // 실명: 연기를 흩어 낸다
            }
            landed = true;
            StateTime = 0f;
        }
        else if (maxFallSpeed >= shockwaveFallSpeed)
            Shockwave(shockwaveRadius, HitType.Shockwave, dropHeight);
    }

    /// <summary>
    /// 서 있거나 걷거나 공격하다가 땅이 아닌 적 위에 얹혔으면(무거운 몸이 밟은 것) 그 적을 옆으로 밀어내 땅으로 내려선다.
    /// 적 머리 위에서는 점프도 못 하고 갇히므로 (PlayerController가 매 물리 스텝 부른다).
    /// </summary>
    public void StepOffEnemies()
    {
        if (Motor.Grounded || rb.linearVelocity.y > 0.5f) return;
        var s = State;
        if (s != PlayerState.Idle && s != PlayerState.Move && s != PlayerState.Attack) return;
        if (EnemiesUnderFeet() == 0) return;
        ShoveUnderfoot(stepOffShove, 0.25f);
    }

    /// <summary>발 바로 아래 맞닿은 적 수 (결과는 Phys.Hits).</summary>
    int EnemiesUnderFeet()
    {
        Bounds b = col.bounds;
        return Phys.BoxCast(new Vector2(b.center.x, b.min.y + 0.05f), new Vector2(b.size.x * 0.9f, 0.05f), 0f, Vector2.down, 0.12f, P.EnemyMask);
    }

    /// <summary>발밑 적을 몸 중심에서 먼 쪽 옆으로 쳐낸다 (바로 아래면 바라보는 쪽).</summary>
    void ShoveUnderfoot(float speed, float stagger)
    {
        int n = EnemiesUnderFeet();
        for (int i = 0; i < n; i++)
        {
            var e = Phys.Hits[i].collider.GetComponentInParent<Enemy>();
            if (!e || !e.Alive || e.Motor.Flying) continue;
            float dx = e.transform.position.x - transform.position.x;
            float side = Mathf.Abs(dx) > 0.05f ? Mathf.Sign(dx) : Facing;
            e.Motor.Knock(new Vector2(side * speed, 1.5f), stagger);
        }
    }

    void Shockwave(float radius, HitType type, float dropHeight)
    {
        bool slam = type == HitType.Slam;
        Sfx.Play(slam ? "slam" : "land", slam ? Mathf.Clamp(0.5f + dropHeight * 0.12f, 0.5f, 1f) : 0.8f);
        Vector2 c = new(transform.position.x, col.bounds.min.y);
        hitSet.Clear();
        int n = Phys.OverlapCircle(c, radius, P.hittableMask);
        for (int i = 0; i < n; i++)
        {
            var target = Phys.Overlaps[i].GetComponentInParent<IHittable>();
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
        // 바닥이 갈라지며 흙먼지가 양옆으로 (높이 떨어질수록 크게)
        Effects.Dust(c, Mathf.Clamp01((slam ? 0.4f : 0.2f) + 0.12f * dropHeight), new Color(0.5f, 0.47f, 0.4f, 0.75f));
        if (slam && dropHeight >= 3f) CameraRig.ScreenFlash(Mathf.Clamp01(dropHeight / 5f) * 0.6f);
    }
}
