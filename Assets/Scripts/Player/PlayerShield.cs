using UnityEngine;

public enum ShieldPosition { Back, Hand }
public enum DefenseResult { Hit, Guarded, Parried }

/// <summary>적의 공격 한 번 (근접 / 투사체).</summary>
public struct EnemyAttack
{
    public Vector2 origin;        // 공격이 날아온 지점 (근접: 적 몸 중심, 투사체: 투사체 위치)
    public bool projectile;
    public EnemyDummy source;     // 공격한 적 (없을 수 있다)
    public Projectile proj;       // 투사체 공격이면 그 투사체
}

/// <summary>
/// 대방패.
/// - R: 등 ↔ 손 전환. 전환 동작 동안은 무방비(공격, 가드 불가)지만 우클릭 패링에는 반응한다.
/// - 등: 도끼를 양손으로 잡아 데미지 1.5배, 뒤에서 오는 공격 자동 방어. 우클릭 무반응.
/// - 손: 우클릭을 누르는 순간 짧은 패링 판정, 계속 누르면 가드. 한 손 공격이라 도끼 공격 범위가 조금 줄어든다.
/// - 패링: 투사체는 되돌려 보내고, 근접 공격은 원형 충격파로 주변 적을 스턴 + 다음 근접 공격이 패링 베기.
/// - 가드: 정면 투사체 소멸, 근접 공격 방어. 이동 70%, 막는 순간 잠깐 50%.
/// </summary>
public partial class PlayerController
{
    [Header("Shield (대방패)")]
    public ShieldPosition shieldPosition = ShieldPosition.Back;
    [Tooltip("등 ↔ 손 전환 동작 시간 (이 동안 무방비, 패링만 반응)")]
    public float shieldSwitchTime = 0.4f;
    [Tooltip("우클릭을 누른 순간부터 이 시간 안에 맞으면 패링")]
    public float parryWindow = 0.18f;
    [Tooltip("패링 판정을 놓친 뒤 다시 패링할 수 있을 때까지 (연타 방지)")]
    public float parryFailCooldown = 0.25f;
    [Tooltip("가드 중 이동 속도 비율")]
    [Range(0, 1)] public float guardMoveRatio = 0.7f;
    [Tooltip("가드로 막는 순간 이동 속도 비율과 그 시간")]
    [Range(0, 1)] public float guardHitMoveRatio = 0.5f;
    public float guardHitSlowTime = 0.1f;
    [Tooltip("등에 메고 도끼를 양손으로 잡을 때 도끼 데미지 배율")]
    public float twoHandDamageScale = 1.5f;
    [Tooltip("방패를 손에 들고 한 손으로 도끼를 휘두를 때 공격 범위 배율")]
    [Range(0.5f, 1f)] public float oneHandRangeScale = 0.85f;

    [Header("Parry (근접 패링)")]
    public float parryShockwaveRadius = 3f;
    public float parryStunTime = 1.2f;
    [Tooltip("근접 패링 뒤 이 시간 안의 다음 근접 공격이 패링 베기가 된다")]
    public float parrySlashReadyTime = 2f;
    public AttackData parrySlash = new()
    {
        name = "Parry Slash", windup = 0.03f, active = 0.05f, recovery = 0.32f, damage = 99,
        knockback = new(16f, 4f), boxOffset = new(2.6f, 1.05f), boxSize = new(5.2f, 0.45f),
        lunge = 10f, hitStop = 0.18f, shake = 0.45f,
    };

    public bool ShieldHeld { get; private set; }
    public bool ShieldSwitching => shieldSwitchTimer > 0f;
    /// <summary>손에 든 방패로 가드 중 (서 있거나 걷는 동안만).</summary>
    public bool Guarding => ShieldHeld && shieldPosition == ShieldPosition.Hand && !ShieldSwitching
                            && (state == PlayerState.Idle || state == PlayerState.Move);
    public bool ParryActive => parryTimer > 0f;
    public bool ParrySlashReady => parrySlashTimer > 0f;
    public int HitsTaken { get; private set; }

    float shieldSwitchTimer, parryTimer, parryCooldown, guardHitTimer, parrySlashTimer, hurtTimer, parryFlashTimer;
    bool parrySucceeded;
    bool parryLatch, shieldSwitchLatch;
    bool isParrySlash; // 지금 공격이 패링 베기

    Transform shieldPart;
    int shieldBackOrder;
    static readonly Vector3 ShieldBackPos = new(-0.52f, 0.95f, 0f), ShieldBackScale = new(0.2f, 1.5f, 1f);
    static readonly Vector3 ShieldHandPos = new(0.62f, 0.95f, 0f), ShieldHandScale = new(0.24f, 1.7f, 1f);
    static readonly Vector3 ShieldGuardPos = new(0.68f, 1.0f, 0f);

    /// <summary>지금 이동 속도 배율 (가드).</summary>
    float GuardMoveMultiplier => !Guarding ? 1f : guardHitTimer > 0f ? guardHitMoveRatio : guardMoveRatio;

    /// <summary>FixedUpdate 앞부분에서 매 스텝 호출.</summary>
    void ShieldUpdate(float dt)
    {
        if (shieldSwitchTimer > 0f)
        {
            shieldSwitchTimer -= dt;
            if (shieldSwitchTimer <= 0f)
            {
                shieldSwitchTimer = 0f;
                shieldPosition = shieldPosition == ShieldPosition.Back ? ShieldPosition.Hand : ShieldPosition.Back;
                CameraRig.Shake(0.06f, 0.08f); // 방패가 등에 걸리거나 손에 잡히는 묵직한 순간
            }
        }

        // 우클릭을 누르는 순간 패링 판정: 손에 들었거나 전환 중일 때만 (등에 있으면 무반응)
        if (parryLatch && parryCooldown <= 0f && (shieldPosition == ShieldPosition.Hand || ShieldSwitching))
        {
            parryTimer = parryWindow;
            parrySucceeded = false;
        }
        if (parryTimer > 0f)
        {
            parryTimer -= dt;
            if (parryTimer <= 0f && !parrySucceeded) parryCooldown = parryFailCooldown;
        }
        parryCooldown -= dt;
        guardHitTimer -= dt;
        parrySlashTimer -= dt;
        hurtTimer -= dt;
        parryFlashTimer -= dt;
    }

    /// <summary>R: 등 ↔ 손 전환 시작. 서 있거나 걷는 중에만.</summary>
    void StartShieldSwitch()
    {
        if (ShieldSwitching) return;
        shieldSwitchTimer = shieldSwitchTime;
    }

    /// <summary>
    /// 적의 공격이 주인공에게 닿았다. 패링 / 가드 / 등 방패 방어 / 피격을 판정한다.
    /// 피격이면 (나중에) 디버프가 붙는다. 막은 공격은 디버프를 붙이지 않는다.
    /// </summary>
    public DefenseResult ReceiveAttack(EnemyAttack atk)
    {
        var result = ResolveAttack(atk);
        Defended?.Invoke(atk, result);
        return result;
    }

    /// <summary>적의 공격을 판정할 때마다 (피격 / 가드 / 패링). 디버프 시스템과 테스트가 구독한다.</summary>
    public event System.Action<EnemyAttack, DefenseResult> Defended;

    DefenseResult ResolveAttack(EnemyAttack atk)
    {
        Vector2 center = col.bounds.center;
        float dx = atk.origin.x - center.x;
        bool fromFront = Mathf.Abs(dx) < 0.1f || (int)Mathf.Sign(dx) == Facing;

        // 패링: 손에 들었거나 전환 중, 정면
        if (ParryActive && fromFront)
        {
            parrySucceeded = true;
            parryCooldown = 0f; // 성공한 패링은 패널티가 없다
            parryFlashTimer = 0.12f;
            Vector2 shieldPoint = center + new Vector2(Facing * 0.7f, 0.1f);
            Effects.Flash(shieldPoint, new Vector2(0.5f, 2f), new Color(1f, 1f, 0.85f, 0.95f), 0.1f);
            if (atk.projectile)
            {
                if (atk.proj) atk.proj.Reflect(atk.source);
                CameraRig.HitStop(0.06f);
                CameraRig.Shake(0.15f, 0.12f);
            }
            else
            {
                ParryShockwave(center);
            }
            return DefenseResult.Parried;
        }

        // 가드(홀드): 정면 투사체 소멸, 근접 공격 방어. 막는 순간 잠깐 더 느려진다
        bool guardFront = Guarding && fromFront;
        // 등에 멘 방패: 뒤에서 오는 공격 자동 방어 (전환 중에는 무방비)
        bool guardBack = shieldPosition == ShieldPosition.Back && !ShieldSwitching && !fromFront;
        if (guardFront || guardBack)
        {
            if (guardFront) guardHitTimer = guardHitSlowTime;
            Vector2 p = center + new Vector2((guardFront ? Facing : -Facing) * 0.65f, 0.1f);
            Effects.Flash(p, new Vector2(0.35f, 1.6f), new Color(0.7f, 0.8f, 1f, 0.7f), 0.08f);
            if (atk.projectile && atk.proj) atk.proj.Break();
            CameraRig.Shake(0.08f, 0.08f);
            CameraRig.HitStop(0.02f);
            return DefenseResult.Guarded;
        }

        // 피격 (디버프 시스템이 생기면 여기서 디버프를 붙인다)
        if (atk.projectile && atk.proj) atk.proj.Break();
        HitsTaken++;        hurtTimer = 0.15f;
        CameraRig.Shake(0.2f, 0.15f);
        CameraRig.HitStop(0.04f);
        return DefenseResult.Hit;
    }

    /// <summary>근접 패링: 주인공을 중심으로 원형 충격파. 맞은 적은 잠깐 스턴, 다음 근접 공격은 패링 베기.</summary>
    void ParryShockwave(Vector2 center)
    {
        foreach (var c in Physics2D.OverlapCircleAll(center, parryShockwaveRadius, EnemyMask))
            if (c.TryGetComponent(out EnemyDummy e) && e.Alive) e.Stun(parryStunTime);
        Effects.CircleWave(center, parryShockwaveRadius, new Color(1f, 0.95f, 0.75f, 0.9f));
        parrySlashTimer = parrySlashReadyTime;
        CameraRig.HitStop(0.1f);
        CameraRig.Shake(0.3f, 0.2f);
    }

    /// <summary>StartAttack에서: 패링 베기가 준비되어 있고 도끼를 들고 있으면 이번 공격을 패링 베기로 바꾼다.</summary>
    bool TryUseParrySlash()
    {
        isParrySlash = false;
        if (!ParrySlashReady || axe.State != AxeState.Held) return false;
        parrySlashTimer = 0f;
        curAttack = parrySlash;
        comboIndex = CurrentCombo.Length; // 패링 베기는 콤보로 잇지 않는다
        isParrySlash = true;
        return true;
    }

    /// <summary>도끼 공격의 데미지/범위: 등에 메면 양손(데미지 1.5배), 손에 들면 한 손(범위 조금 줄어듦).</summary>
    void ShieldAttackModifiers(bool isAxe, ref int damage, ref Vector2 boxOffset, ref Vector2 boxSize)
    {
        if (!isAxe || isParrySlash) return;
        if (shieldPosition == ShieldPosition.Back && !ShieldSwitching)
            damage = Mathf.CeilToInt(damage * twoHandDamageScale);
        else if (shieldPosition == ShieldPosition.Hand)
        {
            boxSize *= oneHandRangeScale;
            boxOffset.x *= oneHandRangeScale;
        }
    }

    /// <summary>방패 모양: 등 / 손 / 가드 / 전환 중(머리 위로 넘어가는 호).</summary>
    void UpdateShieldVisual()
    {
        if (!shieldPart)
        {
            if (!visual) return;
            shieldPart = visual.Find("Shield (back)");
            if (!shieldPart) return;
            shieldBackOrder = shieldPart.GetComponent<SpriteRenderer>().sortingOrder;
        }
        Vector3 pos, scale;
        bool front;
        if (ShieldSwitching)
        {
            float k = 1f - shieldSwitchTimer / shieldSwitchTime;
            bool toHand = shieldPosition == ShieldPosition.Back;
            float t = toHand ? k : 1f - k;
            // 등 → 머리 위 → 앞 (반대로 전환하면 거꾸로)
            Vector3 top = new(0.05f, 1.9f, 0f);
            pos = t < 0.5f ? Vector3.Lerp(ShieldBackPos, top, t * 2f) : Vector3.Lerp(top, ShieldHandPos, (t - 0.5f) * 2f);
            scale = Vector3.Lerp(ShieldBackScale, ShieldHandScale, t);
            front = t >= 0.5f;
        }
        else if (shieldPosition == ShieldPosition.Hand)
        {
            pos = Guarding || ParryActive ? ShieldGuardPos : ShieldHandPos;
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
        var sr = shieldPart.GetComponent<SpriteRenderer>();
        sr.sortingOrder = front ? shieldBackOrder + 3 : shieldBackOrder;
        sr.color = parryFlashTimer > 0f ? Color.white
            : ParryActive ? new Color(0.62f, 0.55f, 0.42f)
            : new Color(0.38f, 0.32f, 0.26f);
    }

    /// <summary>몸 색: 피격(빨강) / 패링 베기 준비(번쩍임).</summary>
    Color ShieldBodyTint(Color c)
    {
        if (hurtTimer > 0f) return new Color(0.9f, 0.25f, 0.2f);
        if (ParrySlashReady) return Color.Lerp(c, new Color(1f, 0.97f, 0.85f), 0.35f + 0.25f * Mathf.Sin(Time.time * 30f));
        return c;
    }

    void ResetShield()
    {
        shieldSwitchTimer = parryTimer = parryCooldown = guardHitTimer = parrySlashTimer = hurtTimer = parryFlashTimer = 0f;
        isParrySlash = false;
    }
}
