using System.Collections;
using UnityEngine;

/// <summary>
/// 프로토타입용 허수아비 적. 맞으면 날아가고, 쓰러지면 잠시 뒤 제자리에서 다시 나타난다.
/// 벽과 주인공 사이에 끼면 압사(Crush)로 즉사한다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyDummy : MonoBehaviour, IHittable
{
    public int maxHp = 6;
    public float stunTime = 0.35f;
    public float groundFriction = 25f;
    public float respawnDelay = 2.5f;
    public SpriteRenderer body;

    Rigidbody2D rb;
    Collider2D col;
    Vector3 spawnPos;
    Color baseColor;
    int hp;
    float stunTimer, flashTimer;
    bool alive = true, dying;

    public bool Alive => alive && !dying;

    // ── 공격하는 적(EnemyAttacker)용 ──
    float parryStunTimer;
    /// <summary>스스로 행동할 수 있는가 (살아 있고, 날아가거나 밀리거나 맞아 휘청이거나 스턴 중이 아님).</summary>
    public bool CanAct => Alive && !flying && stunTimer <= 0f && parryStunTimer <= 0f;
    public bool Stunned => parryStunTimer > 0f;
    /// <summary>공격 예고 정도 (0~1). 몸이 노랗게 달아오른다.</summary>
    [System.NonSerialized] public float telegraph;

    /// <summary>패링 충격파 등으로 잠깐 스턴 (행동 불가).</summary>
    public void Stun(float time)
    {
        if (!Alive) return;
        parryStunTimer = Mathf.Max(parryStunTimer, time);
        telegraph = 0f;
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        if (!body) body = GetComponentInChildren<SpriteRenderer>();
        baseColor = body.color;
        spawnPos = transform.position;
        hp = maxHp;
    }

    public void TakeHit(HitInfo hit)
    {
        if (!alive) return;
        hp -= hit.damage;
        rb.linearVelocity = hit.knockback;
        stunTimer = stunTime;
        EndFlight();
        flashTimer = 0.08f;
        if (hp <= 0 && !dying) StartCoroutine(Die(false, 0));
    }

    /// <summary>밀리는 방향(dirX) 바로 뒤에 벽이 있는지.</summary>
    public bool IsPinned(int dirX, LayerMask wallMask, float gap = 0.35f)
    {
        if (!col.enabled) return false;
        Bounds b = col.bounds;
        Vector2 size = new(b.size.x * 0.5f, b.size.y * 0.8f);
        var hit = Physics2D.BoxCast(b.center, size, 0f, new Vector2(dirX, 0f), b.extents.x * 0.5f + gap, wallMask);
        return hit.collider;
    }

    /// <summary>밀려가는 방향으로 벽까지의 거리(없으면 무한대).</summary>
    public float WallDistance(int dirX, LayerMask wallMask, float maxDistance) => WallDistance(dirX, wallMask, maxDistance, out _);

    /// <summary>밀려가는 방향으로 벽까지의 거리와 그 벽의 콜라이더.</summary>
    public float WallDistance(int dirX, LayerMask wallMask, float maxDistance, out Collider2D wall)
    {
        wall = null;
        if (!col.enabled) return float.PositiveInfinity;
        Bounds b = col.bounds;
        Vector2 size = new(b.size.x * 0.5f, b.size.y * 0.8f);
        float castHalf = b.extents.x * 0.5f;
        float best = float.PositiveInfinity;
        foreach (var hit in Physics2D.BoxCastAll(b.center, size, 0f, new Vector2(dirX, 0f), castHalf + maxDistance, wallMask))
        {
            // 한쪽 방향 발판(박힌 도끼 발판 등)은 옆으로 밀리는 적을 막지 않으므로 벽이 아니다
            if (hit.collider.usedByEffector || hit.collider.isTrigger) continue;
            float d = Mathf.Max(0f, hit.distance - castHalf);
            if (d < best) { best = d; wall = hit.collider; }
        }
        return best;
    }

    /// <summary>다른 적과의 충돌을 켜고 끈다 (벽 앞에 겹겹이 쌓일 때 끈다).</summary>
    public void SetEnemyCollision(bool on)
    {
        rb.excludeLayers = on ? 0 : 1 << gameObject.layer;
    }

    public float HalfWidth => col.bounds.extents.x;
    public Vector2 Velocity => rb.linearVelocity;
    public Collider2D Col => col;

    /// <summary>밀려가는 방향 바로 앞에 맞닿은(간격 gap 이하) 다른 적. 없으면 null.</summary>
    public EnemyDummy NextEnemyAhead(int dirX, LayerMask enemyMask, float gap, out float distance)
    {
        distance = float.PositiveInfinity;
        if (!col.enabled) return null;
        Bounds b = col.bounds;
        Vector2 size = new(b.size.x * 0.5f, b.size.y * 0.8f);
        float castHalf = b.extents.x * 0.5f;
        EnemyDummy best = null;
        foreach (var h in Physics2D.BoxCastAll(b.center, size, 0f, new Vector2(dirX, 0f), castHalf + gap, enemyMask))
        {
            if (h.collider == col) continue;
            if (!h.collider.TryGetComponent(out EnemyDummy e) || !e.Alive) continue;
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

    /// <summary>주인공이 몸으로 밀고 가는 중: 날아가지 않고 같은 속도로 떠밀린다.</summary>
    public void Carry(Vector2 velocity)
    {
        if (!Alive) return;
        rb.linearVelocity = velocity;
        stunTimer = 0.2f;
        EndFlight();
    }

    // ── 돌진이 끝나며 날려진 상태: 벽에 부딪히면 죽고, 땅에 착지하면 산다 ──
    bool flying;
    float flyTime;
    LayerMask flyWallMask;
    public bool Flying => flying;

    [Tooltip("날아가다 이 속도 이상으로 벽에 부딪히면 죽는다")]
    public float wallSlamSpeed = 3f;

    readonly System.Collections.Generic.List<Collider2D> flightIgnores = new();

    /// <summary>돌진이 끝나며 날려진다. group: 함께 날려진 적들 (날아가는 동안 서로 부딪히지 않는다).</summary>
    public void LaunchFlying(Vector2 velocity, LayerMask wallMask, System.Collections.Generic.IEnumerable<EnemyDummy> group = null)
    {
        if (!Alive) return;
        rb.linearVelocity = velocity;
        flying = true;
        flyTime = 0f;
        flyWallMask = wallMask;
        stunTimer = 10f; // 날아가는 동안은 마찰로 멈추지 않는다
        if (group != null)
            foreach (var o in group)
            {
                if (!o || o == this || !o.col) continue;
                Physics2D.IgnoreCollision(col, o.col, true);
                flightIgnores.Add(o.col);
            }
    }

    void EndFlight()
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
        if (!flying || !Alive) return;
        if ((flyWallMask.value & (1 << c.gameObject.layer)) == 0) return;
        for (int i = 0; i < c.contactCount; i++)
        {
            Vector2 n = c.GetContact(i).normal;
            if (Mathf.Abs(n.x) > 0.6f && c.relativeVelocity.magnitude >= wallSlamSpeed)
            {
                // 벽에 부딪힘: 그 순간부터 다른 적과 부딪히지 않고(뒤따라 날아오는 적을 막지 않게), 충격으로 죽는다
                rb.excludeLayers = 1 << gameObject.layer;
                EndFlight();
                int dirX = n.x < 0f ? 1 : -1; // 벽이 있는 쪽
                hp = 0;
                StopAllCoroutines();
                StartCoroutine(Die(true, dirX, true));
                return;
            }
            // 날려진 순간 아직 닿아 있는 바닥은 무시: 잠깐 지나고, 내려오는 중일 때만 착지로 본다
            if (n.y > 0.6f && flyTime > 0.08f && rb.linearVelocity.y <= 0.1f)
            {
                // 평지에 착지: 남은 체력으로 산다
                EndFlight();
                stunTimer = stunTime;
                return;
            }
        }
    }

    /// <summary>주인공 몸 앞에 붙여서 함께 밀고 간다. x만 옮기고 속도를 맞춘다.</summary>
    public void PushAhead(float targetX, Vector2 velocity)
    {
        if (!Alive) return;
        rb.position = new Vector2(targetX, rb.position.y);
        Carry(velocity);
    }

    /// <summary>피격 표시와 데미지 (날려 보내지 않는다).
    /// nonLethal이면 체력이 1 아래로 내려가지 않는다 (돌진에 휘말린 데미지).</summary>
    public void Damage(int amount, bool nonLethal = false)
    {
        if (!Alive) return;
        hp -= amount;
        if (nonLethal) hp = Mathf.Max(1, hp);
        flashTimer = 0.08f;
        if (hp <= 0 && !dying) StartCoroutine(Die(false, 0));
    }

    public int Hp => hp;

    /// <summary>벽과 주인공 사이에 끼어 한 번에 터진다.
    /// solo=false면 히트스톱/화면 흔들림을 생략한다(여러 마리를 동시에 터뜨릴 때 호출한 쪽에서 한 번만 낸다).</summary>
    public void Crush(int dirX, bool solo = true)
    {
        if (!Alive) return;
        hp = 0;
        StopAllCoroutines();
        StartCoroutine(Die(true, dirX, solo));
    }

    void Update()
    {
        // 안전장치: 맵 밖으로 떨어지면 제자리에서 다시 나타난다
        if (Alive && transform.position.y < -30f) StartCoroutine(Die(false, 0));

        flashTimer -= Time.deltaTime;
        parryStunTimer -= Time.deltaTime;
        float hpRatio = Mathf.Clamp01((float)hp / maxHp);
        Color c = Color.Lerp(baseColor * 0.45f, baseColor, hpRatio);
        if (telegraph > 0f) c = Color.Lerp(c, new Color(1f, 0.85f, 0.2f), telegraph);       // 공격 예고: 노랗게
        if (parryStunTimer > 0f) c = Color.Lerp(c, new Color(0.55f, 0.6f, 0.75f), 0.6f);   // 스턴: 잿빛
        body.color = flashTimer > 0f ? Color.white : c;
    }

    void FixedUpdate()
    {
        if (flying)
        {
            flyTime += Time.fixedDeltaTime;
            if (flyTime > 3f) { EndFlight(); stunTimer = 0f; } // 안전장치
        }
        stunTimer -= Time.fixedDeltaTime;
        if (stunTimer <= 0f && Mathf.Abs(rb.linearVelocity.y) < 0.05f)
        {
            float vx = Mathf.MoveTowards(rb.linearVelocity.x, 0f, groundFriction * Time.fixedDeltaTime);
            rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        }
    }

    IEnumerator Die(bool crushed, int dirX, bool solo = true)
    {
        dying = true;
        if (crushed)
        {
            // 압사: 납작하게 눌린 섬광 + 벽 반대쪽으로 크게 튀는 파편
            Bounds b = col.bounds;
            Effects.Flash(new Vector2(b.center.x + dirX * b.extents.x * 0.6f, b.center.y), new Vector2(0.25f, b.size.y * 1.3f), Color.white, 0.12f);
            Effects.Debris(b, baseColor, 24, new Vector2(-dirX * 6f, 3f), 1.4f);
            Effects.Debris(b, baseColor * 0.5f, 10, new Vector2(-dirX * 3f, 6f), 1f);
            if (solo)
            {
                CameraRig.HitStop(0.14f);
                CameraRig.Shake(0.5f, 0.3f);
            }
        }
        else
        {
            yield return new WaitForSeconds(0.3f); // 날아가는 모습을 잠깐 보여 준다
            Effects.Debris(col.bounds, baseColor, 8);
        }

        alive = false;
        body.enabled = false;
        col.enabled = false;
        rb.simulated = false;

        yield return new WaitForSeconds(respawnDelay);
        transform.position = spawnPos;
        rb.linearVelocity = Vector2.zero;
        rb.excludeLayers = 0;
        EndFlight();
        parryStunTimer = 0f;
        telegraph = 0f;
        hp = maxHp;
        body.enabled = true;
        col.enabled = true;
        rb.simulated = true;
        alive = true;
        dying = false;
    }
}
