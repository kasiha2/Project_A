using System.Collections;
using UnityEngine;

/// <summary>
/// 프로토타입용 허수아비 적. 맞으면 날아가고, 쓰러지면 잠시 뒤 제자리에서 다시 나타난다.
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
        if (hp <= 0 && !dying) StartCoroutine(Die());
    }

    void Update()
    {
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

    IEnumerator Die()
    {
        dying = true;
        yield return new WaitForSeconds(0.3f); // 날아가는 모습을 잠깐 보여 준다
        alive = false;
        Effects.Debris(col.bounds, baseColor, 8);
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
