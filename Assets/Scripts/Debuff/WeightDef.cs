using UnityEngine;

/// <summary>
/// 중압 (등): 봉인 문양이 새겨진 돌판이 등에 얹혀 몸이 낮게 숙여진다. 점프가 낮아지고, 슈퍼 점프와 관성 돌진을 못 한다.
/// 해제: Q 도끼 돌진으로 벽을 들이받으면 충격으로 돌판이 깨진다 (막힌 이동기 대신 다른 이동기로 푼다).
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Debuff/Weight", fileName = "Weight")]
public class WeightDef : DebuffDef
{
    [Range(0.1f, 1f)] public float jumpScale = 0.5f;
    [Tooltip("몸이 숙여지는 정도 (외형 세로 배율)")]
    [Range(0.6f, 1f)] public float posture = 0.88f;
    public Color slabColor = new(0.42f, 0.38f, 0.34f);
    public Color runeColor = new(0.75f, 0.55f, 1f);

    void Reset()
    {
        displayName = "중압";
        part = BodyPart.Back;
        restrictsMovement = true;
    }

    public override Debuff Create() => new WeightDebuff(this);
}

public class WeightDebuff : Debuff
{
    readonly WeightDef def;
    SpriteRenderer slab, rune;

    public WeightDebuff(WeightDef def) => this.def = def;

    public override void OnApply(DebuffContext ctx)
    {
        slab = Effects.Quad(Vector2.zero, Vector2.one, def.slabColor, 9);
        slab.name = "WeightSlab";
        slab.transform.SetParent(P.visual, false);
        slab.transform.localPosition = new Vector3(-0.08f, 1.98f, 0f);
        slab.transform.localScale = new Vector3(1.15f, 0.34f, 1f);
        if (PropArt.Apply(slab, "seal_slab"))
        {
            // 돌판 그림 (17): 등에 비스듬히 업힌 묘비처럼. 문양은 그림에 있어서 따로 그리지 않는다 (초안)
            slab.transform.localPosition = new Vector3(-0.38f, 1.55f, 0f);
            slab.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);
            slab.transform.localScale = Vector3.one * 1.2f;
        }
        else
        {
            rune = Effects.Quad(Vector2.zero, Vector2.one, def.runeColor, 10);
            rune.name = "WeightRune";
            rune.transform.SetParent(slab.transform, false);
            rune.transform.localScale = new Vector3(0.18f, 0.5f, 1f);
            rune.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }
        P.View.posture *= def.posture;
        Effects.Debris(new Bounds((Vector2)P.transform.position + new Vector2(0f, 2.1f), new Vector3(1f, 0.3f, 0f)), def.slabColor, 6, Vector2.down * 3f, 0.4f);
        CameraRig.Shake(0.25f, 0.15f);
    }

    public override void OnRemove()
    {
        P.View.posture /= def.posture;
        if (slab)
        {
            Effects.Debris(new Bounds(slab.transform.position, new Vector3(1.1f, 0.4f, 0f)), def.slabColor, 16, Vector2.up * 4f, 1.2f);
            Object.Destroy(slab.gameObject);
        }
        CameraRig.Shake(0.3f, 0.2f);
    }

    public override bool Blocks(PlayerAction action) => action == PlayerAction.Charge || action == PlayerAction.SuperJump;
    public override float JumpScale => def.jumpScale;

    public override void OnAxeDashImpact() => Release();

    public override void Tick(float dt)
    {
        if (rune) rune.color = new Color(def.runeColor.r, def.runeColor.g, def.runeColor.b, 0.6f + 0.4f * Mathf.Sin(Time.time * 5f));
        else if (slab) slab.color = Color.Lerp(Color.white, def.runeColor, 0.25f + 0.2f * Mathf.Sin(Time.time * 5f)); // 문양이 맥박치듯
    }
}
