using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 적의 몸: 넉백, 주인공 돌진에 밀리기(Carry / PushAhead), 날려지기(LaunchFlying), 다른 적과의 충돌 켜고 끄기,
/// 벽과 앞 적까지의 거리. 날아가다 벽에 부딪히면 죽고, 평지에 착지하면 산다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyMotor : MonoBehaviour
{
    public float groundFriction = 25f;
    [Tooltip("날아가다 이 속도 이상으로 벽에 부딪히면 죽는다")]
    public float wallSlamSpeed = 3f;

    Enemy self;
    Rigidbody2D rb;
    Collider2D col;
    float staggerTimer;  // 맞거나 밀리는 중: 행동 불가, 마찰 없음

    public Vector2 Velocity => rb.linearVelocity;
    public bool Staggered => staggerTimer > 0f;

    void Awake()
    {
        self = GetComponent<Enemy>();
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
    }

    // 사슬에 묶임 (방패에 박힌 도끼): 매 프레임 Tether로 갱신, 끊기면 풀린다
    float tetherRatio, tetherTime = -10f;
    int tetherAway;
    bool Tethered => Time.time - tetherTime < 0.1f;

    /// <summary>
    /// 사슬에 묶였다 (주인공의 족쇄와 같다): ratio = 사슬 경로 길이 / 최대 길이, awayDir = 주인공에게서 멀어지는 쪽.
    /// 멀어지는 쪽으로는 한계에 가까울수록 느려지고, 한계(1)에서는 더 못 간다. 다가가는 쪽은 그대로.
    /// </summary>
    public void Tether(float ratio, int awayDir)
    {
        tetherRatio = ratio;
        tetherAway = awayDir;
        tetherTime = Time.time;
    }

    /// <summary>멀어지는 쪽 속도 배율 (고무줄처럼 당겨진다).</summary>
    float TetherScale(float vx)
    {
        if (!Tethered || vx * tetherAway <= 0f) return 1f;
        const float slack = 0.6f;
        if (tetherRatio <= slack) return 1f;
        return Mathf.Clamp01((1f - tetherRatio) / (1f - slack));
    }

    void ApplyTether()
    {
        if (!Tethered || flying) return;
        var v = rb.linearVelocity;
        float k = TetherScale(v.x);
        if (k < 1f) rb.linearVelocity = new Vector2(v.x * k, v.y);
    }

    void FixedUpdate()
    {
        FixedStep();
        ApplyTether();
    }

    void FixedStep()
    {
        float dt = Time.fixedDeltaTime;
        if (flying)
        {
            flyTime += dt;
            if (flyTime > 3f) { EndFlight(); staggerTimer = 0f; } // 안전장치
        }
        staggerTimer -= dt;
        if (walking)
        {
            // 스스로 걷는 중 (EnemyBrain, EnemyThief): 맞거나 밀리는 중이 아닐 때만
            walking = false;
            if (staggerTimer <= 0f && !flying)
            {
                rb.linearVelocity = new Vector2(Mathf.MoveTowards(rb.linearVelocity.x, walkVelocity, walkAccel * dt), rb.linearVelocity.y);
                return;
            }
        }
        if (staggerTimer <= 0f && Mathf.Abs(rb.linearVelocity.y) < 0.05f)
        {
            float vx = Mathf.MoveTowards(rb.linearVelocity.x, 0f, groundFriction * dt);
            rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        }
    }

    bool walking;
    float walkVelocity, walkAccel;

    /// <summary>이번 물리 스텝에 이 속도로 걷는다 (매 프레임 불러야 계속 걷는다).</summary>
    public void Walk(float velocityX, float accel = 30f)
    {
        walking = true;
        walkVelocity = velocityX;
        walkAccel = accel;
    }

    /// <summary>위로 뛴다 (낮은 턱 넘기).</summary>
    public void Hop(float velocityY)
    {
        if (staggerTimer > 0f || flying) return;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, velocityY);
    }

    public bool Grounded => Mathf.Abs(rb.linearVelocity.y) < 0.05f;

    /// <summary>맞아서 날아간다.</summary>
    public void Knock(Vector2 velocity, float stagger)
    {
        rb.linearVelocity = velocity;
        staggerTimer = stagger;
        EndFlight();
    }

    // ── 거리 ──

    /// <summary>밀려가는 방향(dirX)으로 벽까지의 거리와 그 벽(없으면 무한대). 한쪽 방향 발판과 트리거는 벽이 아니다.</summary>
    public float WallDistance(int dirX, LayerMask wallMask, float maxDistance, out Collider2D wall)
    {
        wall = null;
        if (!col.enabled) return float.PositiveInfinity;
        Bounds b = col.bounds;
        Vector2 size = new(b.size.x * 0.5f, b.size.y * 0.8f);
        float castHalf = b.extents.x * 0.5f;
        float best = float.PositiveInfinity;
        int n = Phys.BoxCast(b.center, size, 0f, new Vector2(dirX, 0f), castHalf + maxDistance, wallMask);
        for (int i = 0; i < n; i++)
        {
            var hit = Phys.Hits[i];
            if (hit.collider.usedByEffector || hit.collider.isTrigger) continue;
            float d = Mathf.Max(0f, hit.distance - castHalf);
            if (d < best) { best = d; wall = hit.collider; }
        }
        return best;
    }

    public float WallDistance(int dirX, LayerMask wallMask, float maxDistance) => WallDistance(dirX, wallMask, maxDistance, out _);

    /// <summary>밀려가는 방향 바로 앞에 맞닿은(간격 gap 이하) 다른 적. 없으면 null.</summary>
    public Enemy NextEnemyAhead(int dirX, LayerMask enemyMask, float gap, out float distance)
    {
        distance = float.PositiveInfinity;
        if (!col.enabled) return null;
        Bounds b = col.bounds;
        Vector2 size = new(b.size.x * 0.5f, b.size.y * 0.8f);
        float castHalf = b.extents.x * 0.5f;
        Enemy best = null;
        int n = Phys.BoxCast(b.center, size, 0f, new Vector2(dirX, 0f), castHalf + gap, enemyMask);
        for (int i = 0; i < n; i++)
        {
            var h = Phys.Hits[i];
            if (h.collider == col) continue;
            if (!h.collider.TryGetComponent(out Enemy e) || !e.Alive) continue;
            if ((e.transform.position.x - transform.position.x) * dirX <= 0f) continue; // 뒤에 있는 적은 제외
            float d = Mathf.Max(0f, h.distance - castHalf);
            if (d < distance) { distance = d; best = e; }
        }
        return best;
    }

    /// <summary>밀려가는 방향으로 벽 또는 다른 적까지 비어 있는 거리.</summary>
    public float FreeDistance(int dirX, LayerMask wallMask, LayerMask enemyMask, float max)
    {
        float wall = WallDistance(dirX, wallMask, max);
        NextEnemyAhead(dirX, enemyMask, max, out float enemy);
        return Mathf.Min(wall, enemy);
    }

    // ── 밀리기 ──

    /// <summary>다른 적과의 충돌을 켜고 끈다 (벽 앞에 겹겹이 쌓일 때 끈다).</summary>
    public void SetEnemyCollision(bool on)
    {
        rb.excludeLayers = on ? 0 : Layers.EnemyMask; // 베테랑 이상, 잡몹 모두
    }

    /// <summary>주인공이 몸으로 밀고 가는 중: 날아가지 않고 같은 속도로 떠밀린다.</summary>
    public void Carry(Vector2 velocity)
    {
        if (!self.Alive) return;
        rb.linearVelocity = velocity;
        staggerTimer = 0.2f;
        EndFlight();
    }

    /// <summary>주인공 몸 앞에 붙여서 함께 밀고 간다. x만 옮기고 속도를 맞춘다.</summary>
    public void PushAhead(float targetX, Vector2 velocity)
    {
        if (!self.Alive) return;
        rb.position = new Vector2(targetX, rb.position.y);
        Carry(velocity);
    }

    // ── 돌진이 끝나며 날려진 상태: 벽에 부딪히면 죽고, 땅에 착지하면 산다 ──
    bool flying;
    float flyTime;
    LayerMask flyWallMask;
    readonly List<Collider2D> flightIgnores = new();
    public bool Flying => flying;

    /// <summary>돌진이 끝나며 날려진다. group: 함께 날려진 적들 (날아가는 동안 서로 부딪히지 않는다).</summary>
    public void LaunchFlying(Vector2 velocity, LayerMask wallMask, IEnumerable<Enemy> group = null)
    {
        if (!self.Alive) return;
        rb.linearVelocity = velocity;
        flying = true;
        flyTime = 0f;
        flyWallMask = wallMask;
        staggerTimer = 10f; // 날아가는 동안은 마찰로 멈추지 않는다
        if (group == null) return;
        foreach (var o in group)
        {
            if (!o || o == self || !o.Col) continue;
            Physics2D.IgnoreCollision(col, o.Col, true);
            flightIgnores.Add(o.Col);
        }
    }

    public void EndFlight()
    {
        flying = false;
        foreach (var c in flightIgnores)
            if (c) Physics2D.IgnoreCollision(col, c, false);
        flightIgnores.Clear();
    }

    void OnCollisionEnter2D(Collision2D c) => CheckFlightContact(c);
    void OnCollisionStay2D(Collision2D c) => CheckFlightContact(c);

    void CheckFlightContact(Collision2D c)
    {
        if (!flying || !self.Alive) return;
        if ((flyWallMask.value & (1 << c.gameObject.layer)) == 0) return;
        for (int i = 0; i < c.contactCount; i++)
        {
            Vector2 n = c.GetContact(i).normal;
            if (Mathf.Abs(n.x) > 0.6f && c.relativeVelocity.magnitude >= wallSlamSpeed)
            {
                // 벽에 부딪힘: 그 순간부터 다른 적과 부딪히지 않고(뒤따라 날아오는 적을 막지 않게), 충격으로 죽는다
                SetEnemyCollision(false);
                EndFlight();
                self.Crush(n.x < 0f ? 1 : -1); // 네임드는 죽지 않고 큰 데미지 (Enemy.Crush)
                return;
            }
            // 날려진 순간 아직 닿아 있는 바닥은 무시: 잠깐 지나고, 내려오는 중일 때만 착지로 본다
            if (n.y > 0.6f && flyTime > 0.08f && rb.linearVelocity.y <= 0.1f)
            {
                // 평지에 착지: 남은 체력으로 산다
                EndFlight();
                staggerTimer = self.hitStunTime;
                return;
            }
        }
    }

    // ── 죽음 / 다시 나타남 (EnemyHealth가 부른다) ──

    public void Deactivate()
    {
        col.enabled = false;
        rb.simulated = false;
    }

    public void ResetAt(Vector3 position)
    {
        transform.position = position;
        rb.position = position;
        rb.linearVelocity = Vector2.zero;
        rb.excludeLayers = 0;
        EndFlight();
        staggerTimer = 0f;
        col.enabled = true;
        rb.simulated = true;
    }
}
