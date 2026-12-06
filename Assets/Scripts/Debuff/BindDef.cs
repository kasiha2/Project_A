using UnityEngine;

/// <summary>
/// 무장 봉쇄 (팔·몸통): 보랏빛 마법 띠가 몸을 감싼다. 평타, 던지기, 도끼 기술, 방패 전환을 못 한다.
/// 해제: 좌클릭 연타로 몸부림친다. 누를 때마다 몸 주변을 약하게 밀쳐 내고(공격은 항상 가능하게), 띠가 하나씩 끊어진다.
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Debuff/Bind", fileName = "Bind")]
public class BindDef : DebuffDef
{
    [Tooltip("이만큼 몸부림치면 끊어진다")]
    public int struggleCount = 8;
    public float shoveRadius = 1.4f;
    public float shoveKnockback = 6f;
    public Color bandColor = new(0.7f, 0.35f, 1f);

    void Reset()
    {
        displayName = "무장 봉쇄";
        part = BodyPart.Torso;
    }

    public override Debuff Create() => new BindDebuff(this);
}

public class BindDebuff : Debuff
{
    const int Bands = 3;
    readonly BindDef def;
    readonly SpriteRenderer[] bands = new SpriteRenderer[Bands];
    int struggles;
    float shake;

    public BindDebuff(BindDef def) => this.def = def;

    public int Struggles => struggles;

    public override void OnApply(DebuffContext ctx)
    {
        for (int i = 0; i < Bands; i++)
        {
            var sr = Effects.Quad(Vector2.zero, Vector2.one, def.bandColor, 8);
            sr.name = "BindBand";
            sr.transform.SetParent(P.visual, false);
            sr.transform.localPosition = new Vector3(0f, 0.55f + 0.38f * i, 0f);
            sr.transform.localScale = new Vector3(1.08f, 0.12f, 1f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? 8f : -8f);
            if (PropArt.Apply(sr, "fx_band"))
            {
                // 띠 그림 (21)을 몸 너비만큼 이어 붙인다. 가운데 띠에는 매듭
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(1.15f, sr.sprite.bounds.size.y);
                if (i == 1)
                {
                    var knot = PropArt.Spawn("fx_knot", Vector2.zero, Vector2.zero, Color.white, 9);
                    knot.transform.SetParent(sr.transform, false);
                    knot.transform.localPosition = new Vector3(0.3f, 0f, 0f);
                }
            }
            bands[i] = sr;
        }
    }

    public override void OnReapply(DebuffContext ctx) => struggles = 0;

    public override void OnRemove()
    {
        Effects.Debris(P.Col.bounds, def.bandColor, 14, Vector2.up * 2f, 0.9f);
        CameraRig.Shake(0.2f, 0.15f);
        foreach (var b in bands) if (b) Object.Destroy(b.gameObject);
    }

    public override bool Blocks(PlayerAction action) =>
        action == PlayerAction.Attack || action == PlayerAction.Throw || action == PlayerAction.AxeSkill || action == PlayerAction.ShieldSwitch;

    /// <summary>몸부림: 공격 대신 띠를 당기며 주변을 약하게 밀쳐 낸다.</summary>
    public override void OnAttackPressed()
    {
        P.Input.ConsumeAttack(); // 풀린 뒤 공격이 바로 나가지 않게
        struggles++;
        shake = 0.12f;
        Vector2 c = P.Col.bounds.center;
        int n = Phys.OverlapCircle(c, def.shoveRadius, P.EnemyMask);
        for (int i = 0; i < n; i++)
        {
            if (!Phys.Overlaps[i].TryGetComponent(out Enemy e) || !e.Alive) continue;
            float side = Mathf.Sign(e.transform.position.x - c.x);
            e.TakeHit(new HitInfo { damage = 0, knockback = new Vector2(side * def.shoveKnockback, 2f), type = HitType.Melee, point = c });
        }
        Effects.Flash(c, new Vector2(1.3f, 1.9f), new Color(def.bandColor.r, def.bandColor.g, def.bandColor.b, 0.35f), 0.06f);
        CameraRig.Shake(0.06f, 0.06f);
        if (struggles >= def.struggleCount) Release();
    }

    public override void Tick(float dt)
    {
        // 남은 띠: 몸부림칠수록 하나씩 끊어진다. 몸부림치는 순간 띠가 떨린다
        int remaining = Mathf.CeilToInt(Bands * (1f - struggles / (float)def.struggleCount));
        shake -= dt;
        for (int i = 0; i < Bands; i++)
        {
            if (!bands[i]) continue;
            bands[i].enabled = i < remaining;
            float jitter = shake > 0f ? Random.Range(-0.05f, 0.05f) : 0f;
            bands[i].transform.localPosition = new Vector3(jitter, 0.55f + 0.38f * i, 0f);
        }
    }
}
