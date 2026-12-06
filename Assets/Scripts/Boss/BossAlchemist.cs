using System.Collections;
using UnityEngine;

/// <summary>
/// 약물을 다루는 파의 수장: 거리를 두고 약병을 던진다.
/// - 연막 약병: 맞으면 실명. / 속박 약병: 맞으면 무장 봉쇄. 둘을 번갈아 던진다.
/// - 가까이 오면 뒤로 뛰어 물러난다. 뒤가 막혔으면 먼 발판으로 뛰어오른다.
/// - 벽에 매달리기: 주인공에게서 먼 아레나 벽으로 뛰어올라 등반 장비(갈고리와 밧줄)로 몸을 벽에 고정하고, 높은 곳에서 약병을 던진다.
///   매달린 동안은 움직이지 않는다(로직은 고정). perchHits번 맞거나, 압사(Q로 벽째 들이받기)당하거나, perchTime이 지나면 떨어진다.
///   던진 도끼, 슈퍼 점프, Q로 상대한다.
/// - 강해지면: 약병 세 개를 부채꼴로 던진다 (가운데만 디버프).
/// 약병은 가드로 지우고, 패링하면 던진 수장에게 되돌아간다. 수치는 초안.
/// </summary>
public class BossAlchemist : BossBase
{
    public DebuffDef smokePayload;
    public DebuffDef bindPayload;
    public float throwTelegraph = 0.7f;
    public float vialSpeed = 8.5f;
    [Tooltip("주인공이 이보다 가까우면 뒤로 뛴다")]
    public float retreatDistance = 3.8f;
    public float retreatCooldown = 1.6f;

    [Header("벽에 매달리기")]
    [Tooltip("매달릴 아레나 벽의 안쪽 면 x (왼쪽, 오른쪽)")]
    public float perchLeftX, perchRightX;
    [Tooltip("매달렸을 때 발 높이 (월드 y)")]
    public float perchFeetY = 3.2f;
    public float perchTime = 7f;
    [Tooltip("이만큼 맞으면 떨어진다")]
    public int perchHits = 2;
    public float perchCooldown = 9f;
    [Range(0, 1)] public float perchChance = 0.5f;

    static readonly Color SmokeColor = new(0.25f, 0.25f, 0.28f);
    static readonly Color BindColor = new(0.7f, 0.35f, 1f);
    static readonly Color PoisonColor = new(0.45f, 0.75f, 0.3f);
    static readonly Color RopeColor = new(0.55f, 0.45f, 0.3f);
    static readonly Color HookColor = new(0.6f, 0.62f, 0.66f);

    bool nextIsSmoke = true;
    float retreatTimer, nextPerchTime;

    bool perched;
    int perchSide, hitsWhilePerched;
    float perchEnd, savedGravity;
    RigidbodyConstraints2D savedConstraints;
    Vector2 hookPoint;
    SpriteRenderer rope, hook;

    /// <summary>벽에 매달려 있다.</summary>
    public bool Perched => perched;

    bool HasPerchWalls => perchRightX > perchLeftX;

    protected override bool CanDodge => !perched && Grounded;

    protected override void Start()
    {
        base.Start();
        self.Hit += OnHit;
        nextPerchTime = Time.time + 4f;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (self) self.Hit -= OnHit;
    }

    protected override void IdleMove()
    {
        PoseHint = perched ? "hang" : null;
        if (perched) return; // 매달린 동안은 움직이지 않는다
        retreatTimer -= Time.fixedDeltaTime;
        if (DistToPlayer < retreatDistance && retreatTimer <= 0f && Grounded)
        {
            retreatTimer = retreatCooldown;
            if (FreeBehind()) Leap(new Vector2(-DirToPlayer * 7f, 9f));
            else if (FarPlatform(out var p)) JumpTo(new Vector2(p.x, p.top)); // 뒤가 막혔다: 발판으로
            else return;
            Effects.Smoke(Center, 0.8f, 2);
            return;
        }
        if (!OnPlatform(out _)) KeepDistance(6f, 9f, moveSpeed);
    }

    /// <summary>뒤쪽 벽까지 뛸 자리가 있는가.</summary>
    bool FreeBehind() => self.Motor.WallDistance(-DirToPlayer, Layers.GroundMask, 2.5f) > 2f;

    protected override IEnumerator Pattern()
    {
        if (!perched && HasPerchWalls && Time.time >= nextPerchTime && Grounded && Random.value < perchChance)
        {
            yield return GoPerch();
            if (!perched) yield break;
        }
        bool ok = false;
        yield return Telegraph(Tele(throwTelegraph), r => ok = r);
        if (!ok) yield break;
        var payload = nextIsSmoke ? smokePayload : bindPayload;
        var color = nextIsSmoke ? SmokeColor : BindColor;
        nextIsSmoke = !nextIsSmoke;
        if (enraged)
        {
            Shoot(-14f, vialSpeed, null, PoisonColor, 3, "poison_vial");
            Shoot(0f, vialSpeed, payload, color, 3, "poison_vial");
            Shoot(14f, vialSpeed, null, PoisonColor, 3, "poison_vial");
        }
        else
        {
            Shoot(0f, vialSpeed, payload, color, 3, "poison_vial");
        }
        if (!perched) PoseHint = enraged ? "fan" : "throw";
        yield return new WaitForSeconds(0.4f);
    }

    // ── 벽에 매달리기 ──

    /// <summary>지금 바로 벽에 매달리러 간다 (시험용).</summary>
    public Coroutine PerchNow() => StartCoroutine(GoPerch());

    IEnumerator GoPerch()
    {
        nextPerchTime = Time.time + perchCooldown;
        float px = Player ? Player.transform.position.x : transform.position.x;
        // 주인공에게서 먼 벽
        perchSide = Mathf.Abs(px - perchLeftX) > Mathf.Abs(px - perchRightX) ? -1 : 1;
        float wallX = perchSide < 0 ? perchLeftX : perchRightX;
        float targetX = wallX - perchSide * (self.HalfWidth + 0.02f);
        Say("높은 데서 내려다보는 게 내 취미라서.", 1.6f);
        JumpTo(new Vector2(targetX, perchFeetY), 0.6f);
        for (float t = 0f; t < 2f && Ok; t += Time.deltaTime)
        {
            float feet = self.Col.bounds.min.y;
            bool atWall = Mathf.Abs(transform.position.x - targetX) < 0.4f
                          || self.Motor.WallDistance(perchSide, Layers.GroundMask, 0.3f) < 0.15f;
            if (atWall && feet >= perchFeetY - 0.8f) { Attach(wallX); yield break; }
            if (t > 0.3f && Grounded) yield break; // 못 닿았다
            yield return null;
        }
    }

    void Attach(float wallX)
    {
        perched = true;
        PoseHint = "hang";
        hitsWhilePerched = 0;
        perchEnd = Time.time + perchTime;
        savedGravity = rb.gravityScale;
        savedConstraints = rb.constraints;
        rb.linearVelocity = Vector2.zero;
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeAll; // 로직은 고정: 맞아도 밀리지 않는다
        rb.position = new Vector2(wallX - perchSide * (self.HalfWidth + 0.02f), rb.position.y);
        // 등반 장비: 벽에 박힌 갈고리와 허리까지 이어진 밧줄
        hookPoint = new Vector2(wallX - perchSide * 0.08f, self.Col.bounds.max.y + 1.4f);
        if (!rope)
        {
            rope = Effects.Quad(Vector2.zero, Vector2.one, RopeColor, 5);
            rope.name = "ClimbRope";
            hook = Effects.Quad(Vector2.zero, new Vector2(0.28f, 0.14f), HookColor, 6);
            hook.name = "ClimbHook";
        }
        rope.enabled = hook.enabled = true;
        hook.transform.position = hookPoint;
        UpdateRope();
        Effects.Dust(hookPoint, 0.3f, new Color(0.5f, 0.47f, 0.4f, 0.7f));
        CameraRig.Shake(0.08f, 0.08f);
    }

    void Detach(bool pushOff)
    {
        if (!perched) return;
        perched = false;
        PoseHint = null;
        rb.constraints = savedConstraints;
        rb.gravityScale = savedGravity;
        if (rope) rope.enabled = hook.enabled = false;
        nextPerchTime = Time.time + perchCooldown;
        if (pushOff) rb.linearVelocity = new Vector2(-perchSide * 2.5f, 1f); // 밧줄이 풀려 벽에서 떨어진다
    }

    void UpdateRope()
    {
        if (!rope) return;
        Vector2 waist = Center + new Vector2(perchSide * self.HalfWidth * 0.6f, 0.1f);
        Vector2 d = hookPoint - waist;
        rope.transform.position = (hookPoint + waist) * 0.5f;
        rope.transform.localScale = new Vector3(0.06f, d.magnitude, 1f);
        rope.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
    }

    protected override void Update()
    {
        base.Update();
        if (!perched) return;
        if (!Alive) { Detach(false); return; }
        UpdateRope();
        if (Time.time >= perchEnd) { Say("흥, 지겹군.", 1f); Detach(true); }
    }

    void OnHit(HitInfo hit)
    {
        if (!perched) return;
        hitsWhilePerched++;
        if (hitsWhilePerched >= perchHits)
        {
            Say("밧줄이…!", 1f);
            Detach(true);
        }
    }

    protected override void OnCrushed()
    {
        Detach(false); // 벽째 들이받혔다: 장비째 떨어진다
        base.OnCrushed();
    }

    protected override void OnDied()
    {
        Detach(false);
        base.OnDied();
    }
}
