using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 주인공 외형 (임시 도형): 몸 색(돌진, 피격, 패링 베기 준비), 웅크림/젖힘, 벽 박힘, 방패 위치, 조준선.
/// 상태는 각 기능에서 읽기만 한다.
/// </summary>
public class PlayerView : PlayerAbility
{
    public Color chargeColor = new(1f, 0.55f, 0.2f);
    [Tooltip("조준선 길이")]
    public float aimLineLength = 3f;
    public Color shieldColor = new(0.38f, 0.32f, 0.26f);
    public Color shieldParryColor = new(0.62f, 0.55f, 0.42f);

    const int AimDotCount = 7;
    static readonly Vector3 ShieldBackPos = new(-0.52f, 0.95f, 0f), ShieldBackScale = new(0.2f, 1.5f, 1f);
    static readonly Vector3 ShieldHandPos = new(0.62f, 0.95f, 0f), ShieldHandScale = new(0.24f, 1.7f, 1f);
    static readonly Vector3 ShieldGuardPos = new(0.68f, 1.0f, 0f), ShieldTopPos = new(0.05f, 1.9f, 0f);

    Color baseColor;
    /// <summary>몸이 숙여지는 정도 (외형 세로 배율, 중압 등이 곱한다).</summary>
    [System.NonSerialized] public float posture = 1f;
    readonly List<SpriteRenderer> aimDots = new();
    Transform shieldPart;
    SpriteRenderer shieldRenderer;
    int shieldBackOrder;
    bool behindWall;
    SpriteRenderer[] sortedRenderers;
    int[] baseSortingOrders;

    protected override void Awake()
    {
        base.Awake();
        baseColor = P.body ? P.body.color : Color.gray;
        if (P.visual)
        {
            shieldPart = P.visual.Find("Shield (back)");
            if (shieldPart)
            {
                shieldRenderer = shieldPart.GetComponent<SpriteRenderer>();
                shieldBackOrder = shieldRenderer.sortingOrder;
            }
        }
    }

    /// <summary>매 프레임 (Update).</summary>
    public void Tick()
    {
        if (P.body) P.body.color = BodyColor();
        UpdateShield();
        var visual = P.visual;
        if (!visual) return;
        var state = State;
        if (state == PlayerState.WallStick || state == PlayerState.WallExit)
        {
            // 벽에 박혀 있는 동안은 벽 쪽을 바라본 채 고정 (빠져나올 때 살짝 떨린다)
            float jitter = state == PlayerState.WallExit ? Random.Range(-0.04f, 0.04f) : 0f;
            visual.localScale = new Vector3(P.WallStick.ImpactDirX, 1f, 1f);
            visual.localPosition = new Vector3(jitter, 0f, 0f);
            return;
        }
        if (P.AxeSkills.YankWindingUp)
        {
            // 사슬을 움켜쥐고 몸을 뒤로 젖힌다
            visual.localScale = new Vector3(Facing * 1.06f, 0.9f, 1f);
            visual.localPosition = new Vector3(-Facing * 0.12f, 0f, 0f);
            return;
        }
        // 슈퍼 점프를 모으는 동안 웅크린다
        float squash = (state == PlayerState.SuperJumpCharge ? 1f - 0.25f * Motor.SuperJumpT : 1f) * posture;
        visual.localScale = new Vector3(Facing, squash, 1f);
        visual.localPosition = Vector3.zero;
    }

    Color BodyColor()
    {
        var shield = P.Shield;
        if (shield.Hurt) return new Color(0.9f, 0.25f, 0.2f);
        Color c = State == PlayerState.Charge ? Color.Lerp(baseColor, chargeColor, P.Charge.ChargeLevel) : baseColor;
        if (shield.ParrySlashReady) c = Color.Lerp(c, new Color(1f, 0.97f, 0.85f), 0.35f + 0.25f * Mathf.Sin(Time.time * 30f));
        if (Motor.Hanging) c = Color.Lerp(c, new Color(0.85f, 0.95f, 1f), 0.6f); // 슈퍼 점프 최고점: 지금 내려찍으면 최대
        return c;
    }

    /// <summary>방패: 등 / 손 / 가드 / 전환 중(머리 위로 넘어가는 호).</summary>
    void UpdateShield()
    {
        if (!shieldPart) return;
        var shield = P.Shield;
        Vector3 pos, scale;
        bool front;
        if (shield.Switching)
        {
            bool toHand = shield.shieldPosition == ShieldPosition.Back;
            float t = toHand ? shield.SwitchProgress : 1f - shield.SwitchProgress;
            // 등 → 머리 위 → 앞 (반대로 전환하면 거꾸로)
            pos = t < 0.5f ? Vector3.Lerp(ShieldBackPos, ShieldTopPos, t * 2f) : Vector3.Lerp(ShieldTopPos, ShieldHandPos, (t - 0.5f) * 2f);
            scale = Vector3.Lerp(ShieldBackScale, ShieldHandScale, t);
            front = t >= 0.5f;
        }
        else if (shield.shieldPosition == ShieldPosition.Hand)
        {
            pos = shield.Guarding || shield.ParryActive ? ShieldGuardPos : ShieldHandPos;
            scale = ShieldHandScale;
            front = true;
        }
        else
        {
            pos = ShieldBackPos;
            scale = ShieldBackScale;
            front = false;
        }
        shieldPart.localPosition = pos;
        shieldPart.localScale = scale;
        shieldRenderer.sortingOrder = (front ? shieldBackOrder + 3 : shieldBackOrder) - (behindWall ? 20 : 0);
        shieldRenderer.enabled = shield.HasShield; // 약탈당하면 방패가 없다
        shieldRenderer.color = shield.JustParried ? Color.white : shield.ParryActive ? shieldParryColor : shieldColor;
    }

    /// <summary>조준선: 조준 모드에서 도끼를 들고 있을 때 손에서 마우스 쪽으로 점선 (LateUpdate).</summary>
    public void LateTick()
    {
        var axe = P.axe;
        bool show = In.AimMode && axe && axe.State == AxeState.Held && State != PlayerState.WallStick && State != PlayerState.WallExit;
        if (!show && aimDots.Count == 0) return;
        while (aimDots.Count < AimDotCount)
        {
            var sr = Effects.Quad(Vector2.zero, new Vector2(0.12f, 0.12f), new Color(1f, 0.9f, 0.6f, 0.7f), 12);
            sr.name = "AimDot";
            sr.transform.SetParent(transform, true);
            aimDots.Add(sr);
        }
        Vector2 from = P.hand ? (Vector2)P.hand.position : (Vector2)transform.position;
        Vector2 dir = In.ActionDir;
        for (int i = 0; i < aimDots.Count; i++)
        {
            aimDots[i].enabled = show;
            if (!show) continue;
            float t = (i + 1f) / AimDotCount;
            aimDots[i].transform.position = from + dir * (aimLineLength * t);
            aimDots[i].transform.localScale = new Vector3(0.12f, 0.12f, 1f) * (1.2f - 0.5f * t);
        }
    }

    /// <summary>벽에 박혀 있는 동안 몸(과 손에 든 도끼)을 벽보다 뒤에 그려서, 파고든 부분이 벽 속에 있는 것처럼 보이게 한다.</summary>
    public void SetBehindWall(bool behind)
    {
        behindWall = behind;
        if (sortedRenderers == null)
        {
            if (!behind || !P.visual) return;
            var list = new List<SpriteRenderer>();
            list.AddRange(P.visual.GetComponentsInChildren<SpriteRenderer>(true));
            if (P.axe) list.AddRange(P.axe.visual.GetComponentsInChildren<SpriteRenderer>(true));
            sortedRenderers = list.ToArray();
            baseSortingOrders = new int[sortedRenderers.Length];
            for (int i = 0; i < sortedRenderers.Length; i++) baseSortingOrders[i] = sortedRenderers[i].sortingOrder;
        }
        for (int i = 0; i < sortedRenderers.Length; i++)
        {
            // 방패는 앞/뒤에 따라 sortingOrder가 바뀌므로 UpdateShield가 behindWall을 보고 정한다
            if (sortedRenderers[i] == shieldRenderer) continue;
            sortedRenderers[i].sortingOrder = baseSortingOrders[i] - (behind ? 20 : 0);
        }
    }
}
