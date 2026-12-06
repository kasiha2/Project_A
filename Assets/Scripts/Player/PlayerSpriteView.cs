using UnityEngine;

/// <summary>
/// 주인공 스프라이트: 상태에 맞는 몸통 자세를 고르고, 도끼·방패를 스프라이트로 그린다.
/// HeroSprites 에셋이 있을 때만 켜지고, 예전 도형(Body, Visor, 도끼 Handle/Head, 방패 막대)은 숨긴다.
/// 기울기, 찌그러짐, 쏠림, 떨림은 PlayerView가 Visual에 그대로 건다 (이 컴포넌트는 그림만 바꾼다).
/// 색(피격, 돌진, 차지, 막힘)은 PlayerView가 Body에 칠한 색을 기본색 대비 비율로 옮겨 칠한다.
/// </summary>
[DefaultExecutionOrder(100)] // PlayerController(Update에서 PlayerView.Tick) 다음, Axe 다음
public class PlayerSpriteView : PlayerAbility
{
    HeroSprites set;
    SpriteRenderer bodySprite, shieldSprite, axeSprite;
    SpriteRenderer oldShield;
    Color baseBodyColor, baseShieldColor;
    float walkDistance, chargeDistance;
    bool stepDown; // 지금 장이 발을 내딛는 장인가 (몸이 내려앉는다)
    HeroPose pose;
    Vector2? poseHand;

    /// <summary>지금 그리는 자세 (시험용).</summary>
    public HeroPose CurrentPose => pose;
    public bool Active => set;

    protected override void Awake()
    {
        base.Awake();
        set = HeroSprites.Load();
        if (!set || !P.visual) { set = null; return; }

        // 몸통
        if (P.body)
        {
            baseBodyColor = P.body.color;
            P.body.enabled = false;
        }
        var visor = P.visual.Find("Visor");
        if (visor) visor.GetComponent<SpriteRenderer>().enabled = false;
        bodySprite = NewRenderer("Sprite", P.visual, 6);

        // 방패: 예전 막대는 위치·순서·색만 계산하게 두고 숨긴다
        var shield = P.visual.Find("Shield (back)");
        if (shield)
        {
            oldShield = shield.GetComponent<SpriteRenderer>();
            baseShieldColor = P.View.shieldColor;
            shieldSprite = NewRenderer("ShieldSprite", P.visual, oldShield.sortingOrder);
            shieldSprite.sprite = set.shield;
        }
    }

    void Start()
    {
        if (!set || !P.axe) return;
        // 도끼: 손잡이와 날 도형을 숨기고 스프라이트 하나로
        var v = P.axe.visual;
        foreach (var name in new[] { "Handle", "Head" })
        {
            var t = v.Find(name);
            if (t) t.GetComponent<SpriteRenderer>().enabled = false;
        }
        axeSprite = NewRenderer("AxeSprite", v, 9);
        axeSprite.sprite = set.axe;
    }

    static SpriteRenderer NewRenderer(string name, Transform parent, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = order;
        return sr;
    }

    void Update()
    {
        if (!set) return;
        float moved = Mathf.Abs(rb.linearVelocity.x) * Time.deltaTime;
        if (State == PlayerState.Move && Motor.Grounded) walkDistance += moved;
        if (State == PlayerState.Charge && Motor.Grounded) chargeDistance += moved;
        stepDown = false;

        pose = ChoosePose();
        var p = set.Get(pose);
        if (p.sprite) bodySprite.sprite = p.sprite;
        poseHand = p.sprite ? p.hand : (Vector2?)null; // 손(P.hand)은 던지기 시작점이라 그대로 두고, 손에 든 도끼 그림만 옮긴다
        bodySprite.color = Ratio(P.body ? P.body.color : baseBodyColor, baseBodyColor);
        bodySprite.transform.localPosition = new Vector3(0f, stepDown ? -set.stepDip : 0f, 0f);
    }

    void LateUpdate()
    {
        if (!set) return;
        UpdateShield();
        UpdateAxe();
    }

    HeroPose ChoosePose()
    {
        switch (State)
        {
            case PlayerState.Sealed: return HeroPose.Sealed;
            case PlayerState.WallStick:
            case PlayerState.WallExit: return HeroPose.Charge;
            case PlayerState.LedgeClimb: return HeroPose.Ledge;
            case PlayerState.Pull:
            case PlayerState.AxeDash: return P.AxeSkills.YankWindingUp ? HeroPose.Pull : HeroPose.Charge;
            case PlayerState.Throw: return HeroPose.Throw;
            case PlayerState.Slam: return HeroPose.Dive;
            case PlayerState.SuperJumpCharge: return HeroPose.JumpCrouch;
            case PlayerState.Charge:
                if (!Motor.Grounded) return HeroPose.Charge;
                // 달리기 4장: 내딛기 → 모으기 → 반대 발 내딛기 → 모으기. 내딛는 장에서 내려앉아 쿵쿵 달린다
                int c = Mathf.FloorToInt(chargeDistance / Mathf.Max(0.05f, set.chargeStride)) % 4;
                stepDown = c == 0 || c == 2;
                return c == 0 ? HeroPose.Charge : c == 1 ? HeroPose.ChargeB : c == 2 ? HeroPose.ChargeC : HeroPose.ChargeD;
            case PlayerState.Attack: return AttackPose();
        }
        if (!Motor.Grounded) return HeroPose.JumpUp;
        if (P.View.Landing) return HeroPose.Land;
        if (State == PlayerState.Move && Mathf.Abs(rb.linearVelocity.x) > 0.3f)
        {
            // 걷기 4장: 내딛기 A → 사이 → 내딛기 B → 사이. 내딛는 장에서 몸이 내려앉아 쿵쿵 걷는다
            int f = Mathf.FloorToInt(walkDistance / Mathf.Max(0.05f, set.walkStride)) % 4;
            stepDown = f == 0 || f == 2;
            return f == 0 ? HeroPose.WalkA : f == 1 ? HeroPose.WalkPassA : f == 2 ? HeroPose.WalkB : HeroPose.WalkPassB;
        }
        return HeroPose.Idle;
    }

    /// <summary>
    /// 평타: 1타는 팔을 끌어당겼다가(2타 자세) 앞으로 휘두르고(1타 자세), 2타는 그 반대.
    /// 내리찍기(3타, 차지)는 머리 위로 들었다가(차지 자세) 찍는다(3타 자세).
    /// </summary>
    HeroPose AttackPose()
    {
        var m = P.Melee;
        if (m.Charging) return HeroPose.ChargeHold;
        bool horizontal = m.Style == AttackStyle.Horizontal && !m.IsChargedSlam;
        if (!horizontal) return m.Winding ? HeroPose.ChargeHold : HeroPose.Attack3;
        bool even = m.ComboIndex % 2 == 0;
        if (m.Winding) return even ? HeroPose.Attack2 : HeroPose.Attack1;
        return even ? HeroPose.Attack1 : HeroPose.Attack2;
    }

    void UpdateShield()
    {
        if (!shieldSprite || !oldShield) return;
        var t = oldShield.transform;
        shieldSprite.enabled = oldShield.enabled;
        shieldSprite.sortingOrder = oldShield.sortingOrder;
        shieldSprite.color = Ratio(oldShield.color, baseShieldColor);
        t.GetLocalPositionAndRotation(out var pos, out var rot);
        shieldSprite.transform.SetLocalPositionAndRotation(pos, rot);
        // 예전 막대: 등 0.2 x 1.5 ↔ 손 0.24 x 1.7. 등에 멨을 때는 옆에서 보여 좁게
        float front = Mathf.InverseLerp(0.2f, 0.24f, t.localScale.x);
        float h = t.localScale.y / 1.7f;
        shieldSprite.transform.localScale = new Vector3(Mathf.Lerp(0.45f, 1f, front) * h, h, 1f);
        oldShield.enabled = false; // PlayerView가 다음 Update에서 다시 켜고 값을 정하면, 여기서 옮겨 받고 다시 숨긴다
    }

    void UpdateAxe()
    {
        if (!axeSprite) return;
        var axe = P.axe;
        axeSprite.sprite = axe.Frozen && set.axeFrost ? set.axeFrost : set.axe;
        // 손에 든 도끼: 지금 자세의 주먹 자리에 그린다 (Axe.Update가 손 위치로 놓은 뒤, 그리기 전에 옮긴다)
        if (axe.State == AxeState.Held && poseHand.HasValue && P.visual)
            axe.transform.position = P.visual.TransformPoint(poseHand.Value);
        // 얼음 덩어리 도형은 여러 조각이다: 얼음 도끼 그림이 있으면 모두 숨긴다 (예전엔 첫 조각만 숨겨 사각형이 남았다)
        if (axe.Frozen && set.axeFrost)
            foreach (Transform c in axe.visual)
                if (c.name == "FrostIce" && c.TryGetComponent(out SpriteRenderer r)) r.enabled = false;
    }

    /// <summary>예전 도형에 칠하던 색을 기본색 대비 비율로 바꿔 스프라이트에 칠한다 (흰색 = 원래 그림).</summary>
    static Color Ratio(Color c, Color basis)
    {
        return new Color(
            Mathf.Clamp01(c.r / Mathf.Max(0.01f, basis.r)),
            Mathf.Clamp01(c.g / Mathf.Max(0.01f, basis.g)),
            Mathf.Clamp01(c.b / Mathf.Max(0.01f, basis.b)),
            c.a);
    }
}
