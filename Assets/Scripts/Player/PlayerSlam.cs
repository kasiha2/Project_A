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

    bool landed;
    readonly HashSet<Component> hitSet = new();

    public void Begin()
    {
        Motor.EndHang();
        P.SetState(PlayerState.Slam);
        landed = false;
        rb.linearVelocity = new Vector2(0f, -slamSpeed);
    }

    public void Tick(float dt)
    {
        if (!landed)
        {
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
            Shockwave(slamShockwaveRadius + slamRadiusPerHeight * dropHeight, HitType.Slam, dropHeight);
            P.Debuffs.NotifySlam(dropHeight); // 실명: 연기를 흩어 낸다
            landed = true;
            StateTime = 0f;
        }
        else if (maxFallSpeed >= shockwaveFallSpeed)
            Shockwave(shockwaveRadius, HitType.Shockwave, dropHeight);
    }

    void Shockwave(float radius, HitType type, float dropHeight)
    {
        bool slam = type == HitType.Slam;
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
    }
}
