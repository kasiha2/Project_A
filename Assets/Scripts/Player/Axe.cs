using System.Collections.Generic;
using UnityEngine;

public enum AxeState { Held, Flying, Stuck, Returning }

/// <summary>
/// 사슬 달린 도끼: 보유 → 비행 → 박힘 → 귀환.
/// - holdToFly = true : 던지기 키를 누르는 동안 계속 날아가고, 떼면 돌아온다. 벽에 박히면 떼도 박힌 채로 남는다.
/// - holdToFly = false: 장애물을 만날 때까지 날아가고, 다시 누르면 돌아온다.
/// - 조종: 조준 모드에서 던지기를 누르고 있는 동안 마우스 쪽으로 궤도를 고친다(앞쪽 steerMaxAngle 안일 때만).
/// - 사슬 경로(AxeChain, 관절 포함) 길이가 최대 사거리이며 관절 하나마다 jointBonusLength만큼 늘어난다. 끝까지 늘어나면 돌아온다.
/// - 회수할 때는 사슬 경로를 거꾸로(도끼 → 관절들 → 손) 따라 돌아오며 경로상의 적을 친다.
/// - 벽에 박히면 One-way 발판이 된다.
/// - 방패병의 정면 방패에 맞으면 방패에 박힌다(StuckInShield). 방패병은 사슬에 묶여 주인공을 등지지 못하고,
///   사슬 길이 밖으로 도망가지 못한다(EnemyMotor.Tether). 그래도 사슬이 끝까지 풀리면 도끼가 빠져 돌아온다.
///   방패에 박힌 도끼는 발판이 아니라서 E는 반응하지 않고, Q는 방패로 돌진한다.
/// </summary>
[RequireComponent(typeof(AxeChainView))]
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

    public AxeState State { get; private set; } = AxeState.Held;
    public Vector2 StuckNormal => stuckNormal;
    /// <summary>도끼가 박힌 벽/바닥의 콜라이더.</summary>
    public Collider2D StuckCollider { get; private set; }
    public bool IsStuckInWall => State == AxeState.Stuck && !StuckEnemy && Mathf.Abs(stuckNormal.x) > 0.5f;
    /// <summary>방패병의 방패에 박힌 경우 그 방패병 (아니면 null).</summary>
    public Enemy StuckEnemy { get; private set; }
    public bool StuckInShield => State == AxeState.Stuck && StuckEnemy;
    [Tooltip("방패에 박힌 채 사슬이 이만큼(최대 길이 배율) 넘게 늘어나면 도끼가 빠져 돌아온다")]
    public float shieldPullOutRatio = 1.05f;

    /// <summary>사슬 관절 (플레이어 쪽 → 도끼 쪽 순서).</summary>
    public IReadOnlyList<Vector2> Joints => chain.Joints;
    public int JointCount => chain.Count;
    /// <summary>관절의 지형 콜라이더 (가장자리 잡기 판정용).</summary>
    public Collider2D JointCollider(int i) => chain.ColliderAt(i);
    public void ConsumeJointAt(Vector2 at) => chain.ConsumeAt(at);

    /// <summary>끌어당기기 도착 지점(플레이어 발 위치 기준).</summary>
    public Vector2 PullTarget => IsStuckInWall
        ? (Vector2)platform.transform.position + Vector2.up * 0.15f
        : (Vector2)transform.position + stuckNormal * 0.6f;

    /// <summary>지금 사슬이 늘어날 수 있는 최대 길이: 기본 + 관절 수 × 보너스.</summary>
    public float MaxChainLength => chainLength + Mathf.Min(chain.Count, maxBonusJoints) * jointBonusLength;
    /// <summary>손 → 관절들 → 도끼 사슬 경로 길이.</summary>
    public float PathLength => chain.PathLength(owner.hand.position, transform.position);

    AxeChain chain;
    bool shown = true;

    void SetShown(bool on)
    {
        if (shown == on) return;
        shown = on;
        visual.gameObject.SetActive(on);
    }
    AxeChainView chainView;
    Vector2 dir, stuckNormal;
    float flightTime;
    float returnTime;   // 돌아오는 중인 시간 (안전장치: 오래 걸리면 손으로)
    float buriedTime;   // 지형 속에 묻혀 있는 시간 (안전장치)

    // ── 안전장치 (2026-12-01 피드백: 도끼가 지형 사이에 끼어 돌아오지도 박히지도 못했다, 재현은 못 함) ──
    const float MaxReturnTime = 2f;   // 이보다 오래 돌아오고 있으면 손으로 바로 돌아온다
    const float MaxBuriedTime = 0.25f; // 날거나 박힌 채 이만큼 지형 속에 묻혀 있으면 회수
    readonly HashSet<Component> hitSet = new();

    void Awake()
    {
        chain = new AxeChain(groundMask);
        chainView = GetComponent<AxeChainView>();
    }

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
                SetShown(owner.Equipment.HasAxe); // 약탈당하면 손에 도끼가 없다
                // 바라보는 방향에 맞춰 좌우 반전 후 앞쪽으로 기울인다
                float s = owner.View.AxeScale; // 한손 ↔ 양손, 차지로 커짐 (외형만)
                visual.localScale = new Vector3(owner.Facing * s, s, 1f);
                visual.localRotation = Quaternion.Euler(0f, 0f, (-35f + owner.View.AxeAngle) * owner.Facing); // 공격 자세: 치켜듦 / 찍어 내림
                break;
            case AxeState.Flying:
                Fly(dt);
                CheckBuried(dt);
                break;
            case AxeState.Stuck:
                if (StuckEnemy) FollowShield();
                // 박힌 곳이 사라졌다 (부서지는 벽, 약한 바닥 등): 허공에 떠 있지 않고 돌아온다
                else if (!StuckCollider || !StuckCollider.enabled || !StuckCollider.gameObject.activeInHierarchy) { Recall(); break; }
                CheckBuried(dt);
                break;
            case AxeState.Returning:
                returnTime += dt;
                if (returnTime > MaxReturnTime) { Catch(); break; }
                Return(dt);
                break;
        }
    }

    void LateUpdate()
    {
        if (State == AxeState.Flying || State == AxeState.Stuck) chain.Update(owner.hand.position, transform.position);
        chainView.Draw();
    }

    public void Throw(Vector2 origin, Vector2 direction)
    {
        State = AxeState.Flying;
        Sfx.Play("axe_throw", 0.8f);
        transform.position = origin;
        dir = direction.normalized;
        flightTime = 0f;
        visual.localScale = Vector3.one;
        hitSet.Clear();
        chain.Clear();
        platform.enabled = false;
    }

    /// <summary>도끼 한가운데가 단단한 지형 속에 잠시 이상 들어가 있으면 회수한다 (정상적으로 박히면 가운데는 표면에 있다).</summary>
    void CheckBuried(float dt)
    {
        if (State == AxeState.Stuck && StuckEnemy) { buriedTime = 0f; return; }
        bool buried = false;
        int n = Phys.OverlapCircle(transform.position, 0.05f, groundMask);
        for (int i = 0; i < n; i++)
        {
            var c = Phys.Overlaps[i];
            if (c.isTrigger || c.usedByEffector) continue;
            // 정상적으로 박히면 도끼 가운데는 표면에서 반지름만큼 바깥이라 아무것과도 겹치지 않는다
            buried = true;
            break;
        }
        buriedTime = buried ? buriedTime + dt : 0f;
        if (buriedTime > MaxBuriedTime) Recall();
    }

    public void Recall()
    {
        if (State != AxeState.Flying && State != AxeState.Stuck) return;
        ReleaseShield();
        State = AxeState.Returning;
        returnTime = 0f;
        buriedTime = 0f;
        hitSet.Clear();
        platform.enabled = false;
    }

    /// <summary>주인공이 도끼 위치에 도착해 바로 손에 쥔다.</summary>
    public void Catch()
    {
        ReleaseShield();
        if (State != AxeState.Held) Sfx.Play("axe_catch", 0.6f);
        State = AxeState.Held;
        platform.enabled = false;
        hitSet.Clear();
        chain.Clear();
    }

    void Fly(float dt)
    {
        flightTime += dt;
        var input = owner.Input;
        if (holdToFly && !input.ThrowHeld && flightTime >= minFlightTime)
        {
            Recall();
            return;
        }

        // 조종: 마우스가 진행 방향 앞쪽(steerMaxAngle 안)에 있을 때만 궤도를 고친다. 지나치면 그대로 직진한다.
        if (input.SteeringAxe)
        {
            Vector2 toAim = input.AimPoint - (Vector2)transform.position;
            float cur = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float want = Mathf.Atan2(toAim.y, toAim.x) * Mathf.Rad2Deg;
            if (toAim.magnitude > steerArriveRadius && Mathf.Abs(Mathf.DeltaAngle(cur, want)) <= steerMaxAngle)
            {
                float next = Mathf.MoveTowardsAngle(cur, want, steerTurnRate * dt) * Mathf.Deg2Rad;
                dir = new Vector2(Mathf.Cos(next), Mathf.Sin(next));
            }
        }

        Vector2 pos = transform.position;
        float step = throwSpeed * dt;
        RaycastHit2D wall = CircleCastSolid(pos, radius, dir, step);
        if (wall.collider)
        {
            transform.position = wall.centroid;
            HitAlong(wall.centroid, dir);
            if (State == AxeState.Flying)
            {
                if (Frozen) Bounce(wall.centroid); // 서리: 언 날은 박히지 않고 튕긴다
                else Stick(wall.normal, wall.collider); // 방패에 먼저 박혔으면 그대로
            }
            return;
        }

        pos += dir * step;
        transform.position = pos;
        visual.Rotate(0f, 0f, -spinSpeed * dt * Mathf.Sign(dir.x == 0 ? 1 : dir.x));
        HitAlong(pos, dir);
        if (State != AxeState.Flying) return; // 방패에 박혔다

        // 사슬이 끝까지 풀리면 돌아온다 (관절을 따라 잰 길이, 관절마다 사거리 보너스)
        if (PathLength >= MaxChainLength) Recall();
    }

    /// <summary>서리 디버프: 도끼 날이 얼어 벽이나 방패에 박히지 않는다.</summary>
    public bool Frozen { get; set; }

    void Bounce(Vector2 point)
    {
        Effects.Debris(new Bounds(point, new Vector3(0.5f, 0.5f, 0f)), new Color(0.75f, 0.9f, 1f), 6, Vector2.up * 2f, 0.4f);
        CameraRig.Shake(0.05f, 0.06f);
        Recall();
    }

    void Stick(Vector2 normal, Collider2D surface)
    {
        State = AxeState.Stuck;
        Sfx.Play("axe_stick");
        stuckNormal = normal;
        StuckCollider = surface;
        visual.up = -normal; // 날이 벽 쪽, 자루가 바깥으로 나오게
        if (IsStuckInWall)
        {
            platform.transform.position = (Vector2)transform.position + normal * 0.55f;
            platform.enabled = true;
        }
        CameraRig.Shake(0.08f, 0.08f);
    }

    void StickInShield(Enemy e)
    {
        State = AxeState.Stuck;
        Sfx.Play("clang");
        StuckEnemy = e;
        StuckCollider = e.Col;
        e.FacingLocked = true;
        e.FacingX = owner.transform.position.x > e.transform.position.x ? 1 : -1; // 주인공을 마주 본다
        stuckNormal = new Vector2(e.FacingX, 0f);
        platform.enabled = false;
        transform.position = e.Shield.FacePoint;
        visual.up = -stuckNormal;
        e.Shield.Clang(e.Shield.FacePoint, 1.2f);
        CameraRig.Shake(0.12f, 0.1f);
    }

    /// <summary>방패에 박힌 채: 방패를 따라 움직이고, 방패병을 사슬로 묶는다.</summary>
    void FollowShield()
    {
        var e = StuckEnemy;
        if (!e || !e.Alive || !e.Shield || !e.Shield.Intact || !e.gameObject.activeInHierarchy)
        {
            Recall(); // 방패가 갈라졌거나 방패병이 쓰러졌다
            return;
        }
        int toPlayer = owner.transform.position.x > e.transform.position.x ? 1 : -1;
        e.FacingX = toPlayer; // 주인공을 등지지 못한다
        stuckNormal = new Vector2(toPlayer, 0f);
        transform.position = e.Shield.FacePoint;
        visual.up = -stuckNormal;
        float ratio = PathLength / Mathf.Max(0.01f, MaxChainLength);
        e.Motor.Tether(ratio, -toPlayer);
        if (ratio > shieldPullOutRatio) Recall(); // 사슬이 끝까지 풀렸다: 도끼가 빠진다
    }

    void ReleaseShield()
    {
        if (StuckEnemy) StuckEnemy.FacingLocked = false;
        StuckEnemy = null;
    }

    /// <summary>사슬 경로를 거꾸로 따라 돌아온다 (도끼 → 관절들 → 손).</summary>
    void Return(float dt)
    {
        float remaining = returnSpeed * dt;
        Vector2 pos = transform.position;
        Vector2 travel = Vector2.zero;
        for (int guard = 0; remaining > 0f && guard < 8; guard++)
        {
            Vector2 target = chain.Count > 0 ? chain.Last : (Vector2)owner.hand.position;
            Vector2 to = target - pos;
            float d = to.magnitude;
            if (d <= remaining)
            {
                travel += to;
                pos = target;
                remaining -= d;
                if (chain.Count > 0) { chain.RemoveLast(); continue; }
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
        int n = Phys.OverlapCircle(pos, radius + 0.25f, hittableMask);
        for (int i = 0; i < n; i++)
        {
            var target = Phys.Overlaps[i].GetComponentInParent<IHittable>();
            if (target == null || target is Breakable) continue;
            var comp = (Component)target;
            if (!hitSet.Add(comp)) continue;
            // 날아가다 방패병의 정면 방패에 맞으면 방패에 박힌다 (데미지 없음)
            if (State == AxeState.Flying && target is Enemy shieldBearer && shieldBearer.Shield && shieldBearer.Shield.Faces(pos))
            {
                if (Frozen) Bounce(pos);
                else StickInShield(shieldBearer);
                return;
            }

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

    /// <summary>한쪽 방향 발판(도끼 발판 등)과 트리거를 제외한 지형에 대한 원 캐스트.</summary>
    RaycastHit2D CircleCastSolid(Vector2 origin, float r, Vector2 direction, float distance)
    {
        int n = Phys.CircleCast(origin, r, direction, distance, groundMask);
        RaycastHit2D best = default;
        float bestD = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            var h = Phys.Hits[i];
            if (h.collider.usedByEffector) continue;
            if (h.distance < bestD) { bestD = h.distance; best = h; }
        }
        return best;
    }
}
