using UnityEngine;

/// <summary>
/// 서리 (도끼 날): 도끼가 얼어붙는다. 평타가 느려지고(attackSpeed), 던진 도끼가 벽이나 방패에 박히지 않고 튕긴다(E, Q 불가).
/// 해제: 차지 공격을 가득 모아(breakLevel 이상) 내리찍어 얼음을 깬다. 덜 모으면 얼음 조각만 튄다.
/// 바이킹 서리 주술사용으로 만들었고, 지금은 왕국의 성기사가 쓴다 (2026-11-24, 수치 초안).
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Debuff/Frost", fileName = "Frost")]
public class FrostDef : DebuffDef
{
    [Range(0.2f, 1f)] public float attackSpeed = 0.6f;
    [Tooltip("차지 공격을 이만큼 모아 내리찍어야 얼음이 깨진다")]
    [Range(0f, 1f)] public float breakLevel = 0.95f;
    public Color iceColor = new(0.7f, 0.88f, 1f, 0.9f);

    void Reset()
    {
        displayName = "서리";
        part = BodyPart.Weapon;
    }

    public override Debuff Create() => new FrostDebuff(this);
}

public class FrostDebuff : Debuff
{
    const int Shards = 4;
    readonly FrostDef def;
    readonly SpriteRenderer[] ice = new SpriteRenderer[Shards];

    public FrostDebuff(FrostDef def) => this.def = def;

    public override void OnApply(DebuffContext ctx)
    {
        P.axe.Frozen = true;
        // 도끼 머리에 얼음 덩어리 (도끼 외형을 따라 움직인다)
        for (int i = 0; i < Shards; i++)
        {
            var sr = Effects.Quad(Vector2.zero, Vector2.one, def.iceColor, 12);
            sr.name = "FrostIce";
            sr.transform.SetParent(P.axe.visual, false);
            sr.transform.localPosition = new Vector3(0.12f * (i - 1.5f), 0.35f + 0.08f * (i % 2), 0f);
            sr.transform.localScale = new Vector3(0.2f, 0.32f, 1f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, i * 23f - 30f);
            ice[i] = sr;
        }
        Effects.Flash(P.axe.transform.position, new Vector2(0.9f, 0.9f), def.iceColor, 0.15f, 45f);
    }

    public override void OnRemove()
    {
        P.axe.Frozen = false;
        Vector2 at = P.axe.transform.position;
        Effects.Debris(new Bounds(at, new Vector3(0.8f, 0.8f, 0f)), def.iceColor, 16, Vector2.up * 3f, 1f);
        CameraRig.Shake(0.25f, 0.18f);
        foreach (var s in ice) if (s) Object.Destroy(s.gameObject);
    }

    public override float AttackSpeedScale => def.attackSpeed;
    public override bool Blocks(PlayerAction action) => action == PlayerAction.AxeSkill;

    public override void OnChargedSlam(float level)
    {
        if (level >= def.breakLevel) { Release(); return; }
        // 덜 모았다: 얼음 조각만 튄다
        Effects.Debris(new Bounds(P.axe.transform.position, new Vector3(0.5f, 0.5f, 0f)), def.iceColor, 4, Vector2.up * 2f, 0.4f);
    }

    public override void Tick(float dt)
    {
        float a = 0.75f + 0.2f * Mathf.Sin(Time.time * 4f);
        foreach (var s in ice) if (s) s.color = new Color(def.iceColor.r, def.iceColor.g, def.iceColor.b, a);
    }
}
