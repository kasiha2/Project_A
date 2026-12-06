using UnityEngine;

/// <summary>
/// 실명 (시야): 몸 주변만 원형으로 보이고 나머지는 검게 덮인다. 연기는 시간이 지나면 서서히 옅어진다.
/// 해제: 내려찍기 충격파로 연기를 흩어 낸다 (높이 떨어질수록 넓게, fullClearHeight 이상이면 한 번에).
/// 연막을 던진 적은 어둠 속에서도 등불이 보이고, 그 적을 처치해도 풀린다.
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Debuff/Blind", fileName = "Blind")]
public class BlindDef : DebuffDef
{
    public float startRadius = 2.8f;
    [Tooltip("시야가 이만큼 넓어지면 풀린다")]
    public float clearRadius = 13f;
    [Tooltip("아무것도 안 해도 이 시간이면 풀린다")]
    public float fadeTime = 15f;
    public float slamBase = 2f;
    public float slamPerHeight = 1.2f;
    public float fullClearHeight = 3f;
    public Color lanternColor = new(1f, 0.8f, 0.35f);

    void Reset()
    {
        displayName = "실명";
        part = BodyPart.Sight;
    }

    public override Debuff Create() => new BlindDebuff(this);
}

public class BlindDebuff : Debuff
{
    readonly BlindDef def;
    float radius;
    SpriteRenderer lantern;
    EnemyHealth sourceHealth;

    public BlindDebuff(BlindDef def) => this.def = def;

    public float Radius => radius;

    public override void OnApply(DebuffContext ctx)
    {
        radius = def.startRadius;
        DarknessOverlay.Show();
        if (Source)
        {
            // 연막을 던진 적: 어둠 속에서도 보이는 등불
            lantern = Effects.Quad(Vector2.zero, new Vector2(0.35f, 0.35f), def.lanternColor, DarknessOverlay.Order + 1);
            lantern.name = "Lantern";
            if (PropArt.Apply(lantern, "fx_lantern"))
            {
                lantern.transform.localScale = Vector3.one * 1.3f; // 등불 그림 (21)
                PropArt.Outline(lantern, new Color(1f, 0.85f, 0.4f, 0.8f));
            }
            lantern.transform.SetParent(Source.transform, false);
            lantern.transform.localPosition = new Vector3(0.45f, 0.3f, 0f);
            sourceHealth = Source.Health;
            sourceHealth.Died += Release;
        }
        Smoke(P.Col.bounds.center, 18);
    }

    public override void OnReapply(DebuffContext ctx) => radius = def.startRadius;

    public override void OnRemove()
    {
        DarknessOverlay.Hide();
        if (sourceHealth) sourceHealth.Died -= Release;
        if (lantern) Object.Destroy(lantern.gameObject);
        Smoke(P.Col.bounds.center, 10);
    }

    public override void Tick(float dt)
    {
        radius += (def.clearRadius - def.startRadius) / def.fadeTime * dt;
        DarknessOverlay.Set(P.Col.bounds.center, radius);
        if (lantern) lantern.color = new Color(def.lanternColor.r, def.lanternColor.g, def.lanternColor.b, 0.7f + 0.3f * Mathf.Sin(Time.time * 9f));
        if (radius >= def.clearRadius) Release();
    }

    public override void OnSlam(float dropHeight)
    {
        if (dropHeight >= def.fullClearHeight) { Release(); return; }
        radius += def.slamBase + dropHeight * def.slamPerHeight;
        Smoke((Vector2)P.transform.position + Vector2.up * 0.3f, 8);
    }

    static void Smoke(Vector2 at, int count) =>
        Effects.SmokePuffs(at, Mathf.Max(4, count / 2));
}
