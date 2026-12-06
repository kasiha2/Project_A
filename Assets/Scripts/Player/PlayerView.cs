using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 주인공 외형 (임시 도형): 몸 색(돌진, 피격, 패링 베기 준비), 웅크림/젖힘, 벽 박힘, 방패 위치, 조준선.
/// 상태는 각 기능에서 읽기만 한다. 외형(Visual)만 움직이고 판정(콜라이더)은 건드리지 않는다.
/// 桜井 원칙을 따른 자세:
/// - #049 준비 자세는 즉시, 극단적으로: 공격 키를 누른 첫 프레임에 도끼를 치켜들며 뒤로 젖힌다 (느린 공격이라도 입력이 먹었다는 것을 바로 보여 준다)
/// - #062 공격 자세: 공격이 나가는 순간 앞으로 크게 숙이며 찍어 내린다 (히트스톱 동안 이 자세가 눈에 남는다)
/// - #077 팔로스루: 찍어 내린 자세를 한동안 붙잡았다가 천천히 돌아온다 (무게의 여운)
/// - #120 찌그러짐과 늘어남: 점프할 때 늘어나고, 착지할 때 떨어진 속도만큼 찌그러진다
/// - #047 히트스톱 중 때린 쪽은 작게 떨린다
/// - #104 막힌 행동을 눌러도 반응한다 (몸이 움찔하고 어두워진다)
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

    [Header("Pose (桜井 #049 #062 #077 #120)")]
    [Tooltip("공격 준비: 뒤로 젖히는 각도")]
    public float windupTilt = 10f;
    [Tooltip("공격 준비: 손에 든 도끼를 치켜드는 각도")]
    public float windupAxeRaise = 85f;
    [Tooltip("공격이 나간 순간: 앞으로 숙이는 각도")]
    public float strikeTilt = 14f;
    [Tooltip("공격이 나간 순간: 도끼를 찍어 내리는 각도")]
    public float strikeAxeDrop = 70f;
    [Tooltip("팔로스루: 공격 뒤 남은 시간 중 이 비율 동안 찍어 내린 자세를 붙잡는다")]
    [Range(0f, 1f)] public float followThroughHold = 0.45f;
    [Tooltip("3타, 패링 베기 같은 강한 일격의 자세 배율")]
    public float heavyPoseScale = 1.4f;
    [Tooltip("착지: 이 낙하 속도에서 가장 크게 찌그러진다")]
    public float landSquashSpeed = 22f;
    public float landSquashMax = 0.28f;
    public float landSquashTime = 0.16f;
    public float takeoffStretch = 0.14f;
    public float takeoffStretchTime = 0.12f;
    [Tooltip("히트스톱 중 때린 쪽(주인공)이 떨리는 폭 (맞은 쪽보다 작게)")]
    public float stopJitter = 0.035f;

    float landTimer, landAmount, takeoffTimer, deniedTimer;
    /// <summary>무겁게 착지해 찌그러져 있는 동안 (스프라이트 착지 자세).</summary>
    public bool Landing => landTimer > 0f && landAmount > landSquashMax * 0.4f;

    [Header("Axe Form (한손 ↔ 양손, 차지로 커짐)")]
    [Tooltip("방패를 등에 메거나 빼앗겨 도끼를 양손으로 잡을 때의 도끼 크기 (한손 = 1)")]
    public float twoHandAxeScale = 1.3f;
    [Tooltip("차지를 가득 모았을 때 도끼가 더 커지는 비율")]
    public float chargeAxeGrow = 0.5f;
    [Tooltip("도끼 크기가 바뀌는 빠르기 (클수록 빨리)")]
    public float axeFormSpeed = 12f;

    /// <summary>손에 든 도끼의 추가 각도 (+면 치켜듦, -면 찍어 내림). Axe가 읽는다.</summary>
    public float AxeAngle { get; private set; }
    /// <summary>손에 든 도끼의 크기 (자루와 날이 함께). Axe가 읽는다. 외형만 바뀌고 판정은 그대로다.</summary>
    public float AxeScale { get; private set; } = 1f;
    /// <summary>지금 도끼를 양손으로 잡는가 (방패를 등에 멨거나 빼앗겼다).</summary>
    public bool TwoHanded
    {
        get
        {
            var s = P.Shield;
            return !s.HasShield || (s.shieldPosition == ShieldPosition.Back && !s.Switching);
        }
    }

    /// <summary>
    /// 도끼 크기: 한손 1 ↔ 양손 twoHandAxeScale, 차지를 모을수록 더 커진다 (내리찍는 동안 유지하다 돌아온다).
    /// 갑자기 바뀌지 않고 빠르게 따라간다.
    /// </summary>
    void UpdateAxeForm(float dt)
    {
        var m = P.Melee;
        float grow = m.Charging || m.IsChargedSlam ? m.ChargeLevel : 0f;
        float target = (TwoHanded ? twoHandAxeScale : 1f) * (1f + chargeAxeGrow * grow);
        AxeScale = Mathf.Lerp(AxeScale, target, 1f - Mathf.Exp(-axeFormSpeed * dt));
    }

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
        UpdateAxeForm(Time.deltaTime);
        var visual = P.visual;
        if (!visual) return;
        var state = State;
        AxeAngle = 0f;
        if (state == PlayerState.WallStick || state == PlayerState.WallExit)
        {
            // 벽에 박혀 있는 동안은 벽 쪽을 바라본 채 고정 (빠져나올 때 살짝 떨린다)
            float jitter = state == PlayerState.WallExit ? Random.Range(-0.04f, 0.04f) : 0f;
            visual.localScale = new Vector3(P.WallStick.ImpactDirX, 1f, 1f);
            visual.localPosition = new Vector3(jitter, 0f, 0f);
            visual.localRotation = Quaternion.identity;
            return;
        }
        if (P.AxeSkills.YankWindingUp)
        {
            // 사슬을 움켜쥐고 몸을 뒤로 젖힌다
            visual.localScale = new Vector3(Facing * 1.06f, 0.9f, 1f);
            visual.localPosition = new Vector3(-Facing * 0.12f, 0f, 0f);
            visual.localRotation = Quaternion.identity;
            return;
        }
        // 슈퍼 점프를 모으는 동안 웅크린다
        float sy = (state == PlayerState.SuperJumpCharge ? 1f - 0.25f * Motor.SuperJumpT : 1f) * posture;
        float sx = 1f, ox = 0f, tilt = 0f; // tilt: +면 뒤로 젖힘 (바라보는 쪽 기준)

        if (state == PlayerState.Attack) AttackPose(ref sx, ref sy, ref ox, ref tilt);

        // 점프할 때 늘어나고, 착지할 때 찌그러진다 (부피를 유지하도록 가로는 반대로)
        float dt = Time.deltaTime;
        if (landTimer > 0f)
        {
            landTimer -= dt;
            float k = Mathf.Clamp01(landTimer / landSquashTime);
            float q = landAmount * k * k;
            sy *= 1f - q;
            sx *= 1f + q * 0.8f;
        }
        if (takeoffTimer > 0f)
        {
            takeoffTimer -= dt;
            float k = Mathf.Clamp01(takeoffTimer / takeoffStretchTime);
            sy *= 1f + takeoffStretch * k;
            sx *= 1f - takeoffStretch * 0.5f * k;
        }
        // 막힌 행동: 움찔
        if (deniedTimer > 0f)
        {
            deniedTimer -= Time.unscaledDeltaTime;
            ox += Mathf.Sin(deniedTimer * 90f) * 0.05f;
        }
        // 히트스톱: 때린 쪽은 작게 떨린다 (땅 위면 가로로만)
        float j = CameraRig.StopJitter(stopJitter);

        visual.localScale = new Vector3(Facing * sx, sy, 1f);
        visual.localPosition = new Vector3(Facing * ox + j, Motor.Grounded ? 0f : j * 0.5f, 0f);
        visual.localRotation = Quaternion.Euler(0f, 0f, Facing * tilt);
    }

    /// <summary>
    /// 공격 자세: 준비(첫 프레임부터 바로 크게 젖힘, 모을수록 조금 더) → 공격(앞으로 크게 숙여 찍음) → 팔로스루(붙잡았다가 돌아옴).
    /// 발을 축으로 기울인다 (Visual의 원점이 발이다).
    /// </summary>
    void AttackPose(ref float sx, ref float sy, ref float ox, ref float tilt)
    {
        var m = P.Melee;
        float heavy = m.HeavyStrike ? heavyPoseScale : 1f;
        bool horizontal = m.Style == AttackStyle.Horizontal && !m.IsChargedSlam;
        if (m.Charging)
        {
            // 차지: 도끼를 머리 위로 치켜들고 몸을 뒤로 크게 젖힌 채 버틴다. 모을수록 더 젖히고, 가득 차면 떨린다
            float c = m.ChargeLevel;
            float w = heavyPoseScale * (1f + 0.35f * c);
            tilt = windupTilt * w;
            ox = -0.12f * w + (c >= 1f ? Mathf.Sin(Time.time * 70f) * 0.025f : 0f);
            sy *= 1f + 0.05f * w;
            sx *= 1f - 0.03f * w;
            AxeAngle = windupAxeRaise * (1.2f + 0.25f * c);
            return;
        }
        if (m.Winding)
        {
            float w = (0.8f + 0.2f * m.WindupT) * heavy; // 1프레임째에 이미 80%
            if (horizontal)
            {
                // 가로 베기: 도끼를 옆으로 끌어당겨 허리를 비튼다 (머리 위로 들지 않는다)
                tilt = windupTilt * 0.3f * w;
                ox = -0.08f * w;
                sx *= 1f - 0.05f * w;
                AxeAngle = 35f * w;
                return;
            }
            tilt = windupTilt * w;
            ox = -0.1f * w;
            sy *= 1f + 0.06f * w;
            sx *= 1f - 0.04f * w;
            AxeAngle = windupAxeRaise * Mathf.Min(w, 1.2f);
            return;
        }
        float span = Mathf.Max(0.01f, m.StrikeSpan);
        float hold = span * followThroughHold;
        float e = m.SinceStrike;
        float k = e <= hold ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (e - hold) / Mathf.Max(0.01f, span - hold));
        if (horizontal)
        {
            // 가로 베기: 앞으로 휘둘러 낸다. 몸은 낮추지 않고 살짝만 쏠린다
            tilt = -strikeTilt * 0.35f * k;
            ox = 0.1f * k;
            sx *= 1f + 0.05f * k;
            AxeAngle = -35f * k;
            return;
        }
        float kh = k * heavy * (m.IsChargedSlam ? 1f + 0.3f * m.ChargeLevel : 1f);
        tilt = -strikeTilt * kh;
        ox = 0.12f * kh;
        sy *= 1f - 0.08f * kh;
        sx *= 1f + 0.08f * kh;
        AxeAngle = -strikeAxeDrop * k * (m.IsChargedSlam ? 1.3f : 1f);
    }

    /// <summary>착지 (PlayerMotor): 떨어진 속도만큼 찌그러지고, 무거우면 흙먼지가 인다.</summary>
    public void Land(float fallSpeed)
    {
        float k = Mathf.Clamp01(fallSpeed / Mathf.Max(0.1f, landSquashSpeed));
        if (k < 0.15f) return;
        landAmount = landSquashMax * k;
        landTimer = landSquashTime;
        takeoffTimer = 0f;
        Effects.Dust(new Vector2(transform.position.x, col.bounds.min.y), k, new Color(0.45f, 0.43f, 0.38f, 0.7f));
    }

    /// <summary>땅을 박차고 뛰어오른 순간 (PlayerMotor).</summary>
    public void Takeoff()
    {
        takeoffTimer = takeoffStretchTime;
        landTimer = 0f;
    }

    /// <summary>눌렀지만 막힌 행동 (디버프, 가드 등): 아무 반응이 없지 않게 움찔한다 (桜井 #104).</summary>
    public void Denied()
    {
        deniedTimer = 0.14f;
    }

    Color BodyColor()
    {
        var shield = P.Shield;
        if (shield.Hurt) return new Color(0.9f, 0.25f, 0.2f);
        if (deniedTimer > 0f) return Color.Lerp(baseColor, Color.black, 0.35f);
        Color c = State == PlayerState.Charge ? Color.Lerp(baseColor, chargeColor, P.Charge.ChargeLevel) : baseColor;
        if (shield.ParrySlashReady) c = Color.Lerp(c, new Color(1f, 0.97f, 0.85f), 0.35f + 0.25f * Mathf.Sin(Time.time * 30f));
        if (Motor.Hanging) c = Color.Lerp(c, new Color(0.85f, 0.95f, 1f), 0.6f); // 슈퍼 점프 최고점: 지금 내려찍으면 최대
        if (P.Melee.Charging)
        {
            // 차지: 모을수록 달아오르고, 가득 차면 깜박인다 (지금 떼면 최대)
            float lv = P.Melee.ChargeLevel;
            float glow = lv >= 1f ? 0.55f + 0.25f * Mathf.Sin(Time.time * 28f) : 0.45f * lv;
            c = Color.Lerp(c, new Color(1f, 0.78f, 0.4f), glow);
        }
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

    /// <summary>
    /// 벽에 박혀 있는 동안 몸(과 손에 든 도끼)을 벽보다 뒤에 그려서, 파고든 부분이 벽 속에 있는 것처럼 보이게 한다.
    /// 박힐 때마다 지금 몸에 붙은 그림을 다시 모은다 (디버프의 돌판, 띠처럼 붙었다 사라지는 그림이 있다).
    /// 박혀 있는 동안 사라진 그림(중압 돌판이 벽 충돌로 깨짐 등)은 되돌릴 때 건너뛴다.
    /// </summary>
    public void SetBehindWall(bool behind)
    {
        if (behind == behindWall) return; // 두 번 낮추거나 두 번 되돌리지 않는다
        behindWall = behind;
        if (behind)
        {
            if (!P.visual) return;
            var list = new List<SpriteRenderer>();
            list.AddRange(P.visual.GetComponentsInChildren<SpriteRenderer>(true));
            if (P.axe) list.AddRange(P.axe.visual.GetComponentsInChildren<SpriteRenderer>(true));
            list.Remove(shieldRenderer); // 방패는 앞/뒤에 따라 sortingOrder가 바뀌므로 UpdateShield가 behindWall을 보고 정한다
            sortedRenderers = list.ToArray();
            baseSortingOrders = new int[sortedRenderers.Length];
            for (int i = 0; i < sortedRenderers.Length; i++)
            {
                baseSortingOrders[i] = sortedRenderers[i].sortingOrder;
                sortedRenderers[i].sortingOrder -= 20;
            }
            return;
        }
        if (sortedRenderers == null) return;
        for (int i = 0; i < sortedRenderers.Length; i++)
            if (sortedRenderers[i]) sortedRenderers[i].sortingOrder = baseSortingOrders[i];
        sortedRenderers = null;
    }
}
