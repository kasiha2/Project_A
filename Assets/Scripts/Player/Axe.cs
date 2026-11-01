using System.Collections.Generic;
using UnityEngine;

public enum AxeState { Held, Flying, Stuck, Returning }

/// <summary>
/// 사슬 달린 도끼: 보유 → 비행 → 박힘 → 귀환.
/// - holdToFly = true : 던지기 키를 누르는 동안 계속 날아가고, 떼면 돌아온다. 벽에 박히면 떼도 박힌 채로 남는다.
/// - holdToFly = false: 장애물을 만날 때까지 날아가고, 다시 누르면 돌아온다.
/// 사슬 길이가 최대 사거리이며, 끝까지 늘어나면 자동으로 돌아온다.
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
    public bool holdToFly = true;
    public float minFlightTime = 0.12f;  // 짧게 눌러도 이만큼은 날아간다
    public float throwSpeed = 22f;
    public float chainLength = 14f;
    public float radius = 0.25f;
    public float spinSpeed = 1200f;

    [Header("Return")]
    public float returnDuration = 0.4f;
    public float returnArcHeight = 2.5f;

    [Header("Damage")]
    public int damage = 2;
    public float knockback = 7f;

    [Header("Chain")]
    public float linkSpacing = 0.28f;
    public Vector2 linkSize = new(0.18f, 0.1f);
    public Color linkColor = new(0.62f, 0.62f, 0.66f);

    public AxeState State { get; private set; } = AxeState.Held;
    public Vector2 StuckNormal => stuckNormal;
    /// <summary>도끼가 박힌 벽/바닥의 콜라이더.</summary>
    public Collider2D StuckCollider { get; private set; }
    public bool IsStuckInWall => State == AxeState.Stuck && Mathf.Abs(stuckNormal.x) > 0.5f;

    /// <summary>끌어당기기 도착 지점(플레이어 발 위치 기준).</summary>
    public Vector2 PullTarget => IsStuckInWall
        ? (Vector2)platform.transform.position + Vector2.up * 0.15f
        : (Vector2)transform.position + stuckNormal * 0.6f;

    Vector2 dir, stuckNormal, returnStart;
    float returnT, flightTime;
    readonly HashSet<Component> hitSet = new();
    readonly List<SpriteRenderer> links = new();
    Transform chainRoot;

    void Start()
    {
        if (platform) platform.enabled = false;
        chainRoot = new GameObject("Chain").transform;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        switch (State)
        {
            case AxeState.Held:
                transform.position = owner.hand.position;
                // 바라보는 방향에 맞춰 좌우 반전 후 앞쪽으로 기울인다
                visual.localScale = new Vector3(owner.Facing, 1f, 1f);
                visual.localRotation = Quaternion.Euler(0f, 0f, -35f * owner.Facing);
                break;
            case AxeState.Flying:
                Fly(dt);
                break;
            case AxeState.Returning:
                Return(dt);
                break;
        }
    }

    void LateUpdate()
    {
        DrawChain();
    }

    public void Throw(Vector2 origin, Vector2 direction)
    {
        State = AxeState.Flying;
        transform.position = origin;
        dir = direction.normalized;
        flightTime = 0f;
        visual.localScale = Vector3.one;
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

    /// <summary>주인공이 도끼 위치에 도착해 바로 손에 쥔다.</summary>
    public void Catch()
    {
        State = AxeState.Held;
        platform.enabled = false;
        hitSet.Clear();
    }

    void Fly(float dt)
    {
        flightTime += dt;
        if (holdToFly && !owner.ThrowHeld && flightTime >= minFlightTime)
        {
            Recall();
            return;
        }

        Vector2 pos = transform.position;
        float step = throwSpeed * dt;
        RaycastHit2D wall = Physics2D.CircleCast(pos, radius, dir, step, groundMask);
        if (wall.collider)
        {
            transform.position = wall.centroid;
            HitAlong(wall.centroid);
            Stick(wall.normal, wall.collider);
            return;
        }

        pos += dir * step;
        transform.position = pos;
        visual.Rotate(0f, 0f, -spinSpeed * dt * Mathf.Sign(dir.x == 0 ? 1 : dir.x));
        HitAlong(pos);

        // 사슬이 끝까지 풀리면 돌아온다
        if (Vector2.Distance(pos, owner.hand.position) >= chainLength) Recall();
    }

    void Stick(Vector2 normal, Collider2D surface)
    {
        State = AxeState.Stuck;
        stuckNormal = normal;
        StuckCollider = surface;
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

            // 도끼가 날아가는 방향으로 낮게 밀어낸다 (적이 주인공 쪽으로 튀지 않게)
            float side = State == AxeState.Returning
                ? Mathf.Sign(owner.hand.position.x - pos.x)
                : Mathf.Sign(dir.x);
            if (side == 0) side = owner.Facing;
            target.TakeHit(new HitInfo
            {
                damage = damage,
                knockback = new Vector2(side * knockback, 1.5f),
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

    // 손과 도끼 사이에 사슬 고리를 늘어놓는다
    void DrawChain()
    {
        if (!chainRoot) return;
        int needed = 0;
        if (State != AxeState.Held)
        {
            Vector2 a = owner.hand.position;
            Vector2 b = transform.position;
            Vector2 d = b - a;
            float len = d.magnitude;
            needed = Mathf.FloorToInt(len / linkSpacing);
            if (needed > 0)
            {
                float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                for (int i = 0; i < needed; i++)
                {
                    var link = GetLink(i);
                    link.transform.position = a + d * ((i + 0.5f) / needed);
                    // 고리를 번갈아 눕혀서 사슬처럼 보이게
                    link.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                    link.transform.localScale = i % 2 == 0
                        ? new Vector3(linkSize.x, linkSize.y, 1f)
                        : new Vector3(linkSize.x * 0.8f, linkSize.y * 0.45f, 1f);
                    link.enabled = true;
                }
            }
        }
        for (int i = needed; i < links.Count; i++) links[i].enabled = false;
    }

    SpriteRenderer GetLink(int i)
    {
        while (links.Count <= i)
        {
            var sr = Effects.Quad(Vector2.zero, linkSize, linkColor, 7);
            sr.name = "Link";
            sr.transform.SetParent(chainRoot, true);
            links.Add(sr);
        }
        return links[i];
    }
}
