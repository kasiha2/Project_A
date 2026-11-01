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
    public float WallDistance(int dirX, LayerMask wallMask, float maxDistance)
    {
        if (!col.enabled) return float.PositiveInfinity;
        Bounds b = col.bounds;
        Vector2 size = new(b.size.x * 0.5f, b.size.y * 0.8f);
        var hit = Physics2D.BoxCast(b.center, size, 0f, new Vector2(dirX, 0f), b.extents.x * 0.5f + maxDistance, wallMask);
        return hit.collider ? Mathf.Max(0f, hit.distance - b.extents.x * 0.5f) : float.PositiveInfinity;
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
    }

    /// <summary>주인공 몸 앞에 붙여서 함께 밀고 간다. x만 옮기고 속도를 맞춘다.</summary>
    public void PushAhead(float targetX, Vector2 velocity)
    {
        if (!Alive) return;
        rb.position = new Vector2(targetX, rb.position.y);
        Carry(velocity);
    }

    /// <summary>피격 표시만 (데미지만 주고 날려 보내지 않는다).</summary>
    public void Damage(int amount)
    {
        if (!Alive) return;
        hp -= amount;
        flashTimer = 0.08f;
        if (hp <= 0 && !dying) StartCoroutine(Die(false, 0));
    }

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
        float hpRatio = Mathf.Clamp01((float)hp / maxHp);
        body.color = flashTimer > 0f ? Color.white : Color.Lerp(baseColor * 0.45f, baseColor, hpRatio);
    }

    void FixedUpdate()
    {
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
        hp = maxHp;
        body.enabled = true;
        col.enabled = true;
        rb.simulated = true;
        alive = true;
        dying = false;
    }
}
