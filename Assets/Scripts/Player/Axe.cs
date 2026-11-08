using System.Collections.Generic;
using UnityEngine;

public enum AxeState { Held, Flying, Stuck, Returning }

/// <summary>
/// 사슬 달린 도끼: 보유 → 비행 → 박힘 → 귀환.
/// - holdToFly = true : 던지기 키를 누르는 동안 계속 날아가고, 떼면 돌아온다. 벽에 박히면 떼도 박힌 채로 남는다.
/// - holdToFly = false: 장애물을 만날 때까지 날아가고, 다시 누르면 돌아온다.
/// - 조종: 조준 모드에서 던지기를 누르고 있는 동안 날아가는 도끼가 마우스 쪽으로 방향을 튼다.
/// - 관절 사슬: 사슬이 지형 모서리에 걸리면 그 모서리가 관절로 고정되고, 관절과 도끼 사이는 다시 직선이다.
///   (플레이어 쪽 / 도끼 쪽 모두 감기고, 다시 직선으로 보이게 되면 풀린다)
/// - 사슬 경로 길이가 최대 사거리이며(관절 하나마다 jointBonusLength만큼 늘어난다), 끝까지 늘어나면 자동으로 돌아온다.
/// - 회수할 때는 사슬 경로(관절)를 거꾸로 따라 돌아오며 경로상의 적을 친다.
/// 벽에 박히면 One-way 발판이 된다.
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
    [Tooltip("관절이 없을 때 최대 사거리 (사슬 경로 길이)")]
    public float chainLength = 16f;
    [Tooltip("관절이 하나 생길 때마다 늘어나는 사거리 (모서리를 감아 던지는 플레이 보상)")]
    public float jointBonusLength = 4f;
    [Tooltip("사거리 보너스를 주는 최대 관절 수")]
    public int maxBonusJoints = 3;
    public float radius = 0.25f;
    public float spinSpeed = 1200f;

    [Header("Steering (마우스로 조종)")]
    [Tooltip("날아가는 도끼가 마우스 쪽으로 방향을 트는 속도 (도/초)")]
    public float steerTurnRate = 900f;
    [Tooltip("마우스에 이만큼 가까워지면 더 꺾지 않고 지금 방향으로 계속 날아간다")]
    public float steerArriveRadius = 0.6f;
    [Tooltip("마우스가 진행 방향에서 이 각도 안(앞쪽)에 있을 때만 방향을 튼다. 도끼는 늘 앞으로 나아가고 마우스는 궤도만 고친다 " +
             "(마우스를 지나치면 그대로 직진해서, 마우스 주위를 빙빙 돌지 않는다)")]
    [Range(10f, 89f)] public float steerMaxAngle = 80f;

    [Header("Return")]
    [Tooltip("사슬 경로를 따라 돌아오는 속도")]
    public float returnSpeed = 28f;

    [Header("Damage")]
    public int damage = 2;
    public float knockback = 7f;

    [Header("Chain")]
    public float linkSpacing = 0.28f;
    public Vector2 linkSize = new(0.18f, 0.1f);
    public Color linkColor = new(0.62f, 0.62f, 0.66f);
    public Color jointColor = new(0.85f, 0.75f, 0.45f);

    public AxeState State { get; private set; } = AxeState.Held;
    public Vector2 StuckNormal => stuckNormal;
    /// <summary>도끼가 박힌 벽/바닥의 콜라이더.</summary>
    public Collider2D StuckCollider { get; private set; }
    public bool IsStuckInWall => State == AxeState.Stuck && Mathf.Abs(stuckNormal.x) > 0.5f;

    /// <summary>사슬 관절 (플레이어 쪽 → 도끼 쪽 순서).</summary>
    public IReadOnlyList<Vector2> Joints => joints;
    public int JointCount => joints.Count;
    /// <summary>관절의 지형 콜라이더 (가장자리 잡기 판정용).</summary>
    public Collider2D JointCollider(int i) => jointColliders[i];

    /// <summary>끌어당기기 도착 지점(플레이어 발 위치 기준).</summary>
    public Vector2 PullTarget => IsStuckInWall
        ? (Vector2)platform.transform.position + Vector2.up * 0.15f
        : (Vector2)transform.position + stuckNormal * 0.6f;

    /// <summary>지금 사슬이 늘어날 수 있는 최대 길이: 기본 + 관절 수 × 보너스.</summary>
    public float MaxChainLength => chainLength + Mathf.Min(joints.Count, maxBonusJoints) * jointBonusLength;

    /// <summary>손 → 관절들 → 도끼 사슬 경로 길이.</summary>
    public float PathLength
    {
        get
        {
            float len = 0f;
            Vector2 prev = owner.hand.position;
            foreach (var j in joints) { len += Vector2.Distance(prev, j); prev = j; }
            return len + Vector2.Distance(prev, transform.position);
        }
    }

    Vector2 dir, stuckNormal;
    float flightTime;
    readonly HashSet<Component> hitSet = new();
    readonly List<SpriteRenderer> links = new();
    readonly List<SpriteRenderer> jointMarks = new();
    readonly List<Vector2> joints = new();
    readonly List<Collider2D> jointColliders = new();
    readonly RaycastHit2D[] castBuf = new RaycastHit2D[8];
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
        if (State == AxeState.Flying || State == AxeState.Stuck) UpdateJoints();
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
        ClearJoints();
        platform.enabled = false;
    }

    public void Recall()
    {
        if (State != AxeState.Flying && State != AxeState.Stuck) return;
        State = AxeState.Returning;
        hitSet.Clear();
        platform.enabled = false;
    }

    /// <summary>주인공이 도끼 위치에 도착해 바로 손에 쥔다.</summary>
    public void Catch()
    {
        State = AxeState.Held;
        platform.enabled = false;
        hitSet.Clear();
        ClearJoints();
    }

    void Fly(float dt)
    {
        flightTime += dt;
        if (holdToFly && !owner.ThrowHeld && flightTime >= minFlightTime)
        {
            Recall();
            return;
        }

        // 조종: 조준 모드에서 던지기를 누르고 있으면 마우스 쪽으로 방향을 튼다.
        // 도끼는 늘 앞으로 나아가고, 마우스가 진행 방향 앞쪽(steerMaxAngle 안)에 있을 때만 궤도를 고친다.
        // 마우스를 지나쳐 옆/뒤에 두게 되면 그대로 직진한다 (마우스 주위를 빙빙 돌지 않는다).
        if (owner.SteeringAxe)
        {
            Vector2 toAim = owner.AimPoint - (Vector2)transform.position;
            float cur = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float want = Mathf.Atan2(toAim.y, toAim.x) * Mathf.Rad2Deg;
            if (toAim.magnitude > steerArriveRadius && Mathf.Abs(Mathf.DeltaAngle(cur, want)) <= steerMaxAngle)
            {
                float next = Mathf.MoveTowardsAngle(cur, want, steerTurnRate * dt);
                dir = new Vector2(Mathf.Cos(next * Mathf.Deg2Rad), Mathf.Sin(next * Mathf.Deg2Rad));
            }
        }

        Vector2 pos = transform.position;
        float step = throwSpeed * dt;
        RaycastHit2D wall = CircleCastSolid(pos, radius, dir, step);
        if (wall.collider)
        {
            transform.position = wall.centroid;
            HitAlong(wall.centroid, dir);
            Stick(wall.normal, wall.collider);
            return;
        }

        pos += dir * step;
        transform.position = pos;
        visual.Rotate(0f, 0f, -spinSpeed * dt * Mathf.Sign(dir.x == 0 ? 1 : dir.x));
        HitAlong(pos, dir);

        // 사슬이 끝까지 풀리면 돌아온다 (관절을 따라 잰 길이, 관절마다 사거리 보너스)
        if (PathLength >= MaxChainLength) Recall();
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

    /// <summary>사슬 경로를 거꾸로 따라 돌아온다 (도끼 → 관절들 → 손).</summary>
    void Return(float dt)
    {
        float remaining = returnSpeed * dt;
        Vector2 pos = transform.position;
        Vector2 travel = Vector2.zero;
        int guard = 0;
        while (remaining > 0f && guard++ < 8)
        {
            Vector2 target = joints.Count > 0 ? joints[^1] : (Vector2)owner.hand.position;
            Vector2 to = target - pos;
            float d = to.magnitude;
            if (d <= remaining)
            {
                travel += to;
                pos = target;
                remaining -= d;
                if (joints.Count > 0) { joints.RemoveAt(joints.Count - 1); jointColliders.RemoveAt(jointColliders.Count - 1); continue; }
                // 손에 도착
                transform.position = pos;
                State = AxeState.Held;
                CameraRig.Shake(0.05f, 0.06f);
                return;
            }
            travel += to / d * remaining;
            pos += to / d * remaining;
            remaining = 0f;
        }
        transform.position = pos;
        visual.Rotate(0f, 0f, spinSpeed * dt * owner.Facing);
        HitAlong(pos, travel.sqrMagnitude > 0.0001f ? travel.normalized : Vector2.zero);
    }

    void HitAlong(Vector2 pos, Vector2 travelDir)
    {
        bool any = false;
        foreach (var c in Physics2D.OverlapCircleAll(pos, radius + 0.25f, hittableMask))
        {
            var target = c.GetComponentInParent<IHittable>();
            if (target == null || target is Breakable) continue;
            var comp = (Component)target;
            if (!hitSet.Add(comp)) continue;

            // 도끼가 움직이는 방향으로 낮게 밀어낸다
            float side = Mathf.Abs(travelDir.x) > 0.05f ? Mathf.Sign(travelDir.x) : owner.Facing;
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

    // ───────────────────────── 관절 사슬 ─────────────────────────

    /// <summary>한쪽 방향 발판(도끼 발판 등)과 트리거를 제외한 지형에 대한 원 캐스트.</summary>
    RaycastHit2D CircleCastSolid(Vector2 origin, float r, Vector2 direction, float distance)
    {
        int n = Physics2D.CircleCast(origin, r, direction, new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = groundMask }, castBuf, distance);
        RaycastHit2D best = default;
        float bestD = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            var h = castBuf[i];
            if (h.collider.usedByEffector) continue;
            if (h.distance < bestD) { bestD = h.distance; best = h; }
        }
        return best;
    }

    /// <summary>a→b 직선이 지형에 막히는 첫 지점. 막히지 않으면 collider가 null.</summary>
    RaycastHit2D LineBlocked(Vector2 a, Vector2 b, Collider2D ignore = null)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.05f) return default;
        int n = Physics2D.Raycast(a, d / len, new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = groundMask }, castBuf, len - 0.02f);
        RaycastHit2D best = default;
        float bestD = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            var h = castBuf[i];
            if (h.collider.usedByEffector || h.collider == ignore) continue;
            if (h.distance <= 0.001f) continue; // 시작점이 콜라이더 안/위 (박힌 자리 등)
            if (h.distance < bestD) { bestD = h.distance; best = h; }
        }
        return best;
    }

    /// <summary>부딪힌 지점에서 가장 가까운 콜라이더 모서리 (바깥쪽으로 살짝 띄운다).</summary>
    static Vector2 NearestCorner(Collider2D c, Vector2 point)
    {
        Bounds b = c.bounds;
        Vector2 best = b.min;
        float bestD = float.PositiveInfinity;
        foreach (var corner in new Vector2[] { new(b.min.x, b.min.y), new(b.min.x, b.max.y), new(b.max.x, b.min.y), new(b.max.x, b.max.y) })
        {
            float d = (corner - point).sqrMagnitude;
            if (d < bestD) { bestD = d; best = corner; }
        }
        Vector2 outward = new(Mathf.Sign(best.x - b.center.x), Mathf.Sign(best.y - b.center.y));
        return best + outward * 0.06f;
    }

    /// <summary>사슬이 지형 모서리에 걸리면 관절 추가, 다시 곧게 보이면 관절 제거 (플레이어 쪽 / 도끼 쪽 모두).</summary>
    void UpdateJoints()
    {
        Vector2 hand = owner.hand.position;
        Vector2 axePos = transform.position;
        // 도끼가 박힌 벽도 무시하지 않는다: 사슬이 그 벽의 모서리를 감고 넘어온 뒤 같은 벽에 박히면
        // 그 모서리 관절은 유지되어야 한다. (도끼 위치는 벽 표면에서 반지름만큼 떨어져 있어 박힌 자리에 걸리지 않는다)
        Collider2D stuckIn = null;
        // 손이 지형 속에 들어가 있으면(관절에 도착한 직후 등) 손에서 쏜 직선은 그 지형을 못 본다.
        // 그 상태로 판정하면 감긴 관절이 풀렸다가 엉뚱한 자리에 다시 생기므로, 손을 쓰는 판정은 이번 프레임 건너뛴다.
        bool handInside = PointInSolid(hand);

        // 도끼 쪽 풀기: 바로 앞 관절을 건너뛰어도 곧게 보이면 그 관절은 필요 없다
        for (int guard = 0; guard < 4 && joints.Count > 0; guard++)
        {
            if (handInside && joints.Count < 2) break;
            Vector2 prev = joints.Count >= 2 ? joints[^2] : hand;
            if (LineBlocked(prev, axePos, stuckIn).collider) break;
            joints.RemoveAt(joints.Count - 1);
            jointColliders.RemoveAt(jointColliders.Count - 1);
        }
        if (handInside) return;
        // 플레이어 쪽 풀기
        for (int guard = 0; guard < 4 && joints.Count > 0; guard++)
        {
            Vector2 next = joints.Count >= 2 ? joints[1] : axePos;
            if (LineBlocked(hand, next, stuckIn).collider) break;
            joints.RemoveAt(0);
            jointColliders.RemoveAt(0);
        }
        // 도끼 쪽 감기: 마지막 관절(또는 손) → 도끼가 막히면 모서리에 관절
        for (int guard = 0; guard < 4; guard++)
        {
            Vector2 from = joints.Count > 0 ? joints[^1] : hand;
            var hit = LineBlocked(from, axePos, stuckIn);
            if (!hit.collider) break;
            Vector2 corner = NearestCorner(hit.collider, hit.point);
            if (joints.Count > 0 && (joints[^1] - corner).sqrMagnitude < 0.01f) break;
            joints.Add(corner);
            jointColliders.Add(hit.collider);
        }
        // 플레이어 쪽 감기: 손 → 첫 관절(또는 도끼)이 막히면 모서리에 관절
        for (int guard = 0; guard < 4; guard++)
        {
            Vector2 to = joints.Count > 0 ? joints[0] : axePos;
            var hit = LineBlocked(hand, to, stuckIn);
            if (!hit.collider) break;
            Vector2 corner = NearestCorner(hit.collider, hit.point);
            if (joints.Count > 0 && (joints[0] - corner).sqrMagnitude < 0.01f) break;
            joints.Insert(0, corner);
            jointColliders.Insert(0, hit.collider);
        }
    }

    /// <summary>점이 지형(한쪽 방향 발판과 트리거 제외) 속에 있는가.</summary>
    bool PointInSolid(Vector2 p)
    {
        foreach (var c in Physics2D.OverlapPointAll(p, groundMask))
            if (!c.isTrigger && !c.usedByEffector) return true;
        return false;
    }

    void ClearJoints()
    {
        joints.Clear();
        jointColliders.Clear();
    }

    /// <summary>
    /// 플레이어가 관절(at)에 도착했다: 첫 관절이 그 관절이면 지운다.
    /// 돌진하는 동안 사슬이 곧게 펴져 그 관절이 이미 풀렸으면 아무것도 지우지 않는다
    /// (다음 관절을 잘못 지우면 사슬이 다시 감기며 엉뚱한 자리에 관절이 생긴다).
    /// </summary>
    public void ConsumeJointAt(Vector2 at)
    {
        if (joints.Count == 0 || (joints[0] - at).sqrMagnitude > 0.04f) return;
        joints.RemoveAt(0);
        jointColliders.RemoveAt(0);
    }

    // 손 → 관절들 → 도끼를 따라 사슬 고리를 늘어놓는다
    void DrawChain()
    {
        if (!chainRoot) return;
        int used = 0;
        int marks = 0;
        if (State != AxeState.Held)
        {
            Vector2 prev = owner.hand.position;
            for (int s = 0; s <= joints.Count; s++)
            {
                Vector2 next = s < joints.Count ? joints[s] : (Vector2)transform.position;
                used = DrawSegment(prev, next, used);
                if (s < joints.Count)
                {
                    var m = GetMark(marks++);
                    m.transform.position = next;
                    m.enabled = true;
                }
                prev = next;
            }
        }
        for (int i = used; i < links.Count; i++) links[i].enabled = false;
        for (int i = marks; i < jointMarks.Count; i++) jointMarks[i].enabled = false;
    }

    int DrawSegment(Vector2 a, Vector2 b, int start)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        int count = Mathf.FloorToInt(len / linkSpacing);
        if (count <= 0) return start;
        float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            var link = GetLink(start + i);
            link.transform.position = a + d * ((i + 0.5f) / count);
            link.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            // 고리를 번갈아 눕혀서 사슬처럼 보이게
            link.transform.localScale = (start + i) % 2 == 0
                ? new Vector3(linkSize.x, linkSize.y, 1f)
                : new Vector3(linkSize.x * 0.8f, linkSize.y * 0.45f, 1f);
            link.enabled = true;
        }
        return start + count;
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

    SpriteRenderer GetMark(int i)
    {
        while (jointMarks.Count <= i)
        {
            var sr = Effects.Quad(Vector2.zero, new Vector2(0.2f, 0.2f), jointColor, 8);
            sr.name = "Joint";
            sr.transform.SetParent(chainRoot, true);
            jointMarks.Add(sr);
        }
        return jointMarks[i];
    }
}
