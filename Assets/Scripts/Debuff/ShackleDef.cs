using UnityEngine;

/// <summary>
/// 족쇄 (발): 마법 구체에 맞으면 붉은 사슬 한쪽이 발목에, 다른 쪽이 주변 땅이나 벽에 박힌다.
/// 고정점에서 slackLength보다 멀어지면 멀어질수록 느려지고, maxLength에서 고무줄처럼 당겨져 더 못 간다.
/// 해제: 사슬을 조준해 도끼로 베거나(평타) 던진 도끼로 끊는다. 발목 바로 옆(cutIgnoreNear)은 베어도 끊기지 않는다.
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Debuff/Shackle", fileName = "Shackle")]
public class ShackleDef : DebuffDef
{
    public float slackLength = 2.5f;
    public float maxLength = 4.5f;
    [Range(0.05f, 1f)] public float minSpeedScale = 0.25f;
    [Tooltip("한계를 넘었을 때 고무줄처럼 되돌리는 세기")]
    public float pullStrength = 30f;
    [Tooltip("고정점: 맞은 방향으로 이만큼 떨어진 땅 (가까이 벽이 있으면 벽)")]
    public float anchorOffset = 0.8f;
    public float wallAnchorRange = 1.5f;
    [Tooltip("발목에서 이 거리 안의 사슬은 베어도 끊기지 않는다 (뒤돌아 사슬을 노려야 한다)")]
    public float cutIgnoreNear = 0.6f;
    [Tooltip("평타 범위가 이만큼 더 아래까지 닿는 것으로 본다 (땅에 붙은 사슬을 도끼 날이 쓸고 지나간다)")]
    public float cutReachDown = 0.6f;
    public Color chainColor = new(0.9f, 0.2f, 0.25f);

    void Reset()
    {
        displayName = "족쇄";
        part = BodyPart.Feet;
        restrictsMovement = true;
        maxStacks = 5; // 같은 종류만으로 봉인되려면 1.5배 (DebuffManager.sameTypeWeight)
    }

    public override Debuff Create() => new ShackleDebuff(this);
}

public class ShackleDebuff : Debuff
{
    readonly ShackleDef def;
    Vector2 anchor;
    ChainRenderer chain;
    SpriteRenderer stake;

    public ShackleDebuff(ShackleDef def) => this.def = def;

    public Vector2 Anchor => anchor;
    Vector2 Ankle => (Vector2)P.transform.position + new Vector2(0f, 0.25f);

    public override void OnApply(DebuffContext ctx) => Attach(ctx);
    public override void OnReapply(DebuffContext ctx) => Attach(ctx);

    void Attach(DebuffContext ctx)
    {
        int side = ctx.direction.x >= 0f ? 1 : -1;
        Vector2 center = P.Col.bounds.center;
        // 맞은 방향 가까이에 벽이 있으면 벽에, 아니면 그쪽 땅에 박힌다
        float wallDist = P.Motor.WallDistance(side, def.wallAnchorRange, out Collider2D wall);
        if (wall && !float.IsInfinity(wallDist))
            anchor = new Vector2(center.x + side * (P.Col.bounds.extents.x + wallDist), P.transform.position.y + 0.6f);
        else
        {
            Vector2 probe = new(P.transform.position.x + side * def.anchorOffset, P.transform.position.y + 1f);
            var hit = Physics2D.Raycast(probe, Vector2.down, 4f, P.groundMask);
            anchor = hit.collider ? hit.point : (Vector2)P.transform.position;
        }
        if (chain == null)
        {
            chain = new ChainRenderer("Shackle", def.chainColor, new Vector2(0.17f, 0.1f), 0.24f, 9);
            // 주인공 도끼 사슬과 같은 고리 그림을 붉은 마법 빛으로 물들인다
            var hero = HeroSprites.Load();
            if (hero && hero.ChainLink)
            {
                // 띠 그림 전체가 아니라 고리 하나 (띠를 통째로 쓰면 고리가 6배 길게 겹쳐 굵은 띠처럼 보였다)
                chain.SetLinkSprite(hero.ChainLink, Color.Lerp(Color.white, def.chainColor, 0.5f));
                chain.SetOutline(new Color(1f, 0.45f, 0.35f, 0.9f)); // 어두운 배경에서도 보이게 붉은 테두리
            }
        }
        if (!stake)
        {
            stake = Effects.Quad(anchor, new Vector2(0.22f, 0.4f), def.chainColor * 0.8f, 9);
            stake.name = "ShackleStake";
            if (PropArt.Apply(stake, "fx_stake")) PropArt.Outline(stake, new Color(1f, 0.45f, 0.35f, 0.9f)); // 땅에 박힌 말뚝 그림 (21, 아래 피벗)
            stake.transform.SetParent(chain.Root, true);
        }
        stake.transform.position = anchor;
        Effects.Flash(anchor, new Vector2(0.6f, 0.6f), def.chainColor, 0.15f, 45f);
    }

    public override void OnRemove()
    {
        Vector2 a = Ankle, b = anchor;
        Effects.Debris(new Bounds((a + b) * 0.5f, new Vector3(Mathf.Abs(a.x - b.x) + 0.3f, Mathf.Abs(a.y - b.y) + 0.3f, 0f)), def.chainColor, 12, Vector2.up * 2f, 0.7f);
        CameraRig.Shake(0.15f, 0.12f);
        chain?.Destroy();
    }

    SpriteRenderer cuff;

    public override void Tick(float dt)
    {
        // 발목 고리 그림 (21)
        if (!cuff && PropArt.Get("fx_cuff"))
        {
            cuff = PropArt.Spawn("fx_cuff", Ankle, Vector2.zero, Color.white, 11);
            cuff.transform.SetParent(chain.Root, true);
            PropArt.Outline(cuff, new Color(1f, 0.45f, 0.35f, 0.9f));
        }
        if (cuff) cuff.transform.position = Ankle;
        chain.Begin();
        chain.Segment(Ankle, anchor);
        chain.End();
    }

    /// <summary>고무줄: 고정점에서 멀어지는 쪽 속도만 줄이고, 한계를 넘으면 되돌린다.</summary>
    public override void FixedTick(float dt)
    {
        var rb = P.Rb;
        if (rb.bodyType != RigidbodyType2D.Dynamic) return; // 벽에 박힘, 가장자리 잡기 중에는 그대로
        Vector2 d = Ankle - anchor;
        float dist = d.magnitude;
        if (dist > def.slackLength)
        {
            Vector2 dir = d / dist;
            Vector2 v = rb.linearVelocity;
            float outward = Vector2.Dot(v, dir);
            if (outward > 0f)
            {
                float k = Mathf.InverseLerp(def.slackLength, def.maxLength, dist);
                v -= dir * outward * (1f - Mathf.Lerp(1f, def.minSpeedScale, k));
            }
            if (dist > def.maxLength)
            {
                float over = dist - def.maxLength;
                outward = Vector2.Dot(v, dir);
                if (outward > 0f) v -= dir * outward;
                v -= dir * (over * def.pullStrength * dt * 10f);
                rb.position -= dir * over * 0.5f;
            }
            rb.linearVelocity = v;
        }

        // 던진 도끼가 사슬을 지나가면 끊어진다
        var axe = P.axe;
        if ((axe.State == AxeState.Flying || axe.State == AxeState.Returning) && DistanceToCuttable(axe.transform.position) < axe.radius + 0.15f)
            Release();
    }

    /// <summary>평타 범위가 사슬(발목 바로 옆 제외)에 닿으면 끊어진다.</summary>
    public override void OnMeleeSwing(Vector2 center, Vector2 size, float angle)
    {
        Vector2 a = Ankle, b = anchor;
        float len = Vector2.Distance(a, b);
        if (len <= def.cutIgnoreNear) return;
        float rad = -angle * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
        for (float s = def.cutIgnoreNear; s <= len; s += 0.15f)
        {
            Vector2 p = Vector2.Lerp(a, b, s / len) - center;
            Vector2 local = new(p.x * cos - p.y * sin, p.x * sin + p.y * cos); // 상자 좌표계로
            if (Mathf.Abs(local.x) <= size.x * 0.5f && Mathf.Abs(local.y) <= size.y * 0.5f) { Release(); return; }
            // 몸 아래쪽: 도끼 날이 바닥까지 쓸고 지나간다 (공격 상자 아래로 cutReachDown까지)
            Vector2 w = Vector2.Lerp(a, b, s / len);
            if (Mathf.Abs(w.x - center.x) <= size.x * 0.5f && w.y < center.y && center.y - w.y <= size.y * 0.5f + def.cutReachDown) { Release(); return; }
        }
    }

    float DistanceToCuttable(Vector2 p)
    {
        Vector2 a = Ankle, b = anchor;
        Vector2 ab = b - a;
        float len = ab.magnitude;
        if (len <= def.cutIgnoreNear) return float.PositiveInfinity;
        float t = Mathf.Clamp(Vector2.Dot(p - a, ab) / (len * len), def.cutIgnoreNear / len, 1f);
        return Vector2.Distance(p, a + ab * t);
    }
}
