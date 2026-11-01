using System.Collections.Generic;
using UnityEngine;

public enum AxeState { Held, Flying, Stuck, Returning }

/// <summary>
/// 도끼: 보유 → 비행 → 박힘 → 귀환.
/// 벽에 박히면 One-way 발판이 되고, 회수할 때는 베지어 곡선으로 돌아오며 경로상의 적을 친다.
/// </summary>
public class Axe : MonoBehaviour
{
    public PlayerController owner;
    public Transform visual;
    public Collider2D platform;          // 벽에 박혔을 때만 켜지는 One-way 발판 (Ground 레이어)
    public LayerMask groundMask;
    public LayerMask hittableMask;

    [Header("Throw")]
    public float throwSpeed = 22f;
    public float maxDistance = 13f;
    public float radius = 0.25f;
    public float spinSpeed = 1200f;

    [Header("Return")]
    public float returnDuration = 0.4f;
    public float returnArcHeight = 2.5f;

    [Header("Damage")]
    public int damage = 2;
    public float knockback = 7f;

    public AxeState State { get; private set; } = AxeState.Held;
    public bool IsStuckInWall => State == AxeState.Stuck && Mathf.Abs(stuckNormal.x) > 0.5f;

    /// <summary>끌어당기기 도착 지점(플레이어 발 위치 기준).</summary>
    public Vector2 PullTarget => IsStuckInWall
        ? (Vector2)platform.transform.position + Vector2.up * 0.15f
        : (Vector2)transform.position + stuckNormal * 0.6f;

    Vector2 dir, throwOrigin, stuckNormal, returnStart;
    float returnT;
    readonly HashSet<Component> hitSet = new();

    void Start()
    {
        if (platform) platform.enabled = false;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        switch (State)
        {
            case AxeState.Held:
                transform.position = owner.hand.position;
                visual.localRotation = Quaternion.Euler(0f, 0f, owner.Facing > 0 ? -35f : 35f);
                break;
            case AxeState.Flying:
                Fly(dt);
                break;
            case AxeState.Returning:
                Return(dt);
                break;
        }
    }

    public void Throw(Vector2 origin, Vector2 direction)
    {
        State = AxeState.Flying;
        transform.position = origin;
        throwOrigin = origin;
        dir = direction.normalized;
        hitSet.Clear();
        platform.enabled = false;
    }

    public void Recall()
    {
        if (State != AxeState.Flying && State != AxeState.Stuck) return;
        State = AxeState.Returning;
        returnStart = transform.position;
        returnT = 0f;
        hitSet.Clear();
        platform.enabled = false;
    }

    void Fly(float dt)
    {
        Vector2 pos = transform.position;
        float step = throwSpeed * dt;
        RaycastHit2D wall = Physics2D.CircleCast(pos, radius, dir, step, groundMask);
        if (wall.collider)
        {
            transform.position = wall.centroid;
            HitAlong(wall.centroid);
            Stick(wall.normal);
            return;
        }

        pos += dir * step;
        transform.position = pos;
        visual.Rotate(0f, 0f, -spinSpeed * dt * Mathf.Sign(dir.x == 0 ? 1 : dir.x));
        HitAlong(pos);

        if (Vector2.Distance(pos, throwOrigin) >= maxDistance) Recall();
    }

    void Stick(Vector2 normal)
    {
        State = AxeState.Stuck;
        stuckNormal = normal;
        // 날이 벽 쪽, 자루가 바깥으로 나오게
        visual.up = -normal;

        if (IsStuckInWall)
        {
            platform.transform.position = (Vector2)transform.position + normal * 0.55f;
            platform.enabled = true;
        }
        CameraRig.Shake(0.08f, 0.08f);
    }

    void Return(float dt)
    {
        returnT += dt / returnDuration;
        Vector2 end = owner.hand.position;
        Vector2 ctrl = (returnStart + end) * 0.5f + Vector2.up * returnArcHeight;
        float t = Mathf.Clamp01(returnT);
        float u = 1f - t;
        Vector2 pos = u * u * returnStart + 2f * u * t * ctrl + t * t * end;
        transform.position = pos;
        visual.Rotate(0f, 0f, spinSpeed * dt * owner.Facing);
        HitAlong(pos);

        if (returnT >= 1f)
        {
            State = AxeState.Held;
            CameraRig.Shake(0.05f, 0.06f);
        }
    }

    void HitAlong(Vector2 pos)
    {
        bool any = false;
        foreach (var c in Physics2D.OverlapCircleAll(pos, radius + 0.25f, hittableMask))
        {
            var target = c.GetComponentInParent<IHittable>();
            if (target == null || target is Breakable) continue;
            var comp = (Component)target;
            if (!hitSet.Add(comp)) continue;

            float side = Mathf.Sign(comp.transform.position.x - pos.x);
            if (side == 0) side = owner.Facing;
            target.TakeHit(new HitInfo
            {
                damage = damage,
                knockback = new Vector2(side * knockback, 4f),
                type = HitType.Axe,
                point = pos,
            });
            any = true;
        }
        if (any)
        {
            CameraRig.HitStop(0.04f);
            CameraRig.Shake(0.1f, 0.1f);
        }
    }
}
