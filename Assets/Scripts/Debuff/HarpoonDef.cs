using UnityEngine;

/// <summary>
/// 작살 (허리): 작살이 허리에 박히고 밧줄이 던진 적의 손에 이어진다. 그 적 쪽으로 계속 끌려간다 (족쇄와 반대).
/// 걸어서 멀어지려 하면 그 자리에서 버틸 뿐 벗어나지 못한다.
/// 해제: 던진 적의 반대쪽으로 관성 돌진해 밧줄을 뜯어낸다 (속도 tearSpeed 이상을 tearTime 동안). 던진 적을 처치해도 풀린다.
/// 바이킹 작살잡이용으로 만들었고, 지금은 숲의 사냥꾼 산적이 쓴다 (2026-11-24, 수치 초안).
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Debuff/Harpoon", fileName = "Harpoon")]
public class HarpoonDef : DebuffDef
{
    [Tooltip("던진 적 쪽으로 끌려가는 속도")]
    public float pullSpeed = 2.2f;
    public float pullAccel = 30f;
    [Tooltip("던진 적과 이만큼 가까우면 더 끌지 않는다")]
    public float nearDistance = 1.8f;
    [Tooltip("이 속도 이상으로 반대쪽으로 돌진하면 밧줄이 당겨진다")]
    public float tearSpeed = 5f;
    [Tooltip("그 속도를 이만큼 유지하면 밧줄이 뜯어진다")]
    public float tearTime = 0.1f;
    public Color ropeColor = new(0.55f, 0.4f, 0.25f);
    public Color headColor = new(0.7f, 0.72f, 0.75f);

    void Reset()
    {
        displayName = "작살";
        part = BodyPart.Waist;
        restrictsMovement = true;
    }

    public override Debuff Create() => new HarpoonDebuff(this);
}

public class HarpoonDebuff : Debuff
{
    readonly HarpoonDef def;
    ChainRenderer rope;
    bool headArt;
    SpriteRenderer head;
    Vector2 fixedAnchor; // 던진 적이 없을 때 (테스트 등): 맞은 지점
    float tension;

    public HarpoonDebuff(HarpoonDef def) => this.def = def;

    public float Tension => tension;
    Vector2 Waist => (Vector2)P.transform.position + new Vector2(0f, 1.0f);

    /// <summary>밧줄의 다른 끝: 던진 적의 손.</summary>
    public Vector2 Anchor
    {
        get
        {
            var s = Source;
            if (!s) return fixedAnchor;
            var b = s.Col.bounds;
            return new Vector2(b.center.x + s.FacingX * b.extents.x * 0.6f, b.center.y + b.extents.y * 0.2f);
        }
    }

    public override void OnApply(DebuffContext ctx) => Attach(ctx);
    public override void OnReapply(DebuffContext ctx) => Attach(ctx);

    void Attach(DebuffContext ctx)
    {
        fixedAnchor = ctx.hitPoint;
        tension = 0f;
        rope ??= new ChainRenderer("HarpoonRope", def.ropeColor, new Vector2(0.14f, 0.07f), 0.16f, 9);
        if (!head)
        {
            head = Effects.Quad(Vector2.zero, Vector2.one, def.headColor, 11);
            head.name = "HarpoonHead";
            head.transform.SetParent(P.visual, false);
            head.transform.localPosition = new Vector3(0.1f, 1.0f, 0f);
            head.transform.localScale = new Vector3(0.45f, 0.14f, 1f);
            headArt = PropArt.Apply(head, "harpoon"); // 작살 그림 (17, 날이 오른쪽)
        }
        Effects.Flash(Waist, new Vector2(0.7f, 0.5f), def.headColor, 0.12f);
        CameraRig.Shake(0.18f, 0.12f);
    }

    public override void OnRemove()
    {
        Vector2 a = Waist, b = Anchor;
        Effects.Debris(new Bounds((a + b) * 0.5f, new Vector3(Mathf.Abs(a.x - b.x) + 0.3f, Mathf.Abs(a.y - b.y) + 0.3f, 0f)), def.ropeColor, 14, Vector2.up * 2f, 0.8f);
        CameraRig.Shake(0.25f, 0.18f);
        rope?.Destroy();
        if (head) Object.Destroy(head.gameObject);
        head = null;
    }

    public override void Tick(float dt)
    {
        if (Source && !Source.Alive) { Release(); return; } // 던진 적을 처치하면 풀린다
        Vector2 w = Waist, a = Anchor;
        rope.Begin();
        rope.Segment(w, a);
        rope.End();
        if (head)
        {
            // 작살 머리는 밧줄 쪽을 향한다. 팽팽할수록 떨린다
            Vector2 d = a - w;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            // 그림은 날이 몸 쪽(밧줄 반대)을 향해 박힌다
            head.transform.rotation = Quaternion.Euler(0f, 0f, headArt ? ang + 180f : ang);
            float jitter = tension > 0f ? Random.Range(-0.04f, 0.04f) : 0f;
            head.transform.localPosition = new Vector3(0.1f + jitter, 1.0f, 0f);
        }
    }

    public override void FixedTick(float dt)
    {
        if (Removed) return;
        var rb = P.Rb;
        if (rb.bodyType != RigidbodyType2D.Dynamic) return;
        Vector2 w = Waist, a = Anchor;
        float dx = a.x - w.x;
        int toward = dx >= 0f ? 1 : -1;
        Vector2 v = rb.linearVelocity;
        float away = -v.x * toward;

        // 반대쪽으로 관성 돌진: 밧줄이 팽팽해지다 뜯어진다
        if (P.State == PlayerState.Charge && away >= def.tearSpeed)
        {
            tension += dt;
            if (tension >= def.tearTime) { Release(); return; }
            return;
        }
        tension = Mathf.Max(0f, tension - dt * 2f);
        if (P.State == PlayerState.Charge && away > 0f) return; // 가속 중에는 끌지 않는다 (뜯어낼 기회)
        if (Mathf.Abs(dx) <= def.nearDistance) return;

        // 걸어서 멀어지려 하면 버틸 뿐, 아니면 끌려간다
        bool resisting = P.Input.Move * toward < 0f;
        float target = resisting ? 0f : toward * def.pullSpeed;
        v.x = Mathf.MoveTowards(v.x, target, def.pullAccel * dt);
        rb.linearVelocity = v;
    }
}
