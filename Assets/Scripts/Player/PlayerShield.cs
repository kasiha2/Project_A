using UnityEngine;

public enum ShieldPosition { Back, Hand }

/// <summary>
/// 대방패.
/// - R: 등 ↔ 손 전환. 전환 동작 동안은 무방비(공격, 가드 불가)지만 우클릭 패링에는 반응한다.
/// - 등: 도끼를 양손으로 잡아 데미지 1.5배, 뒤에서 오는 공격 자동 방어. 우클릭 무반응.
/// - 손: 우클릭을 누르는 순간 짧은 패링 판정, 계속 누르면 가드. 한 손 공격이라 도끼 공격 범위가 조금 줄어든다.
/// - 패링: 투사체는 되돌려 보내고, 근접 공격은 원형 충격파로 주변 적을 스턴 + 다음 근접 공격이 패링 베기.
/// - 가드: 정면 투사체 소멸, 근접 공격 방어. 이동 70%, 막는 순간 잠깐 50%. 점프와 관성 돌진 불가.
/// 행동 제한과 이동 속도는 IPlayerModifier로 건다.
/// </summary>
public class PlayerShield : PlayerAbility, IPlayerModifier
{
    public ShieldPosition shieldPosition = ShieldPosition.Back;
    [Tooltip("등 ↔ 손 전환 동작 시간 (이 동안 무방비, 패링만 반응)")]
    public float shieldSwitchTime = 0.4f;
    [Tooltip("우클릭을 누른 순간부터 이 시간 안에 맞으면 패링")]
    public float parryWindow = 0.3f; // 2026-12-01: 0.18 → 0.3 (번쩍임 0.2초 뒤에 판정이 와서, 번쩍임에 맞춰 누르면 창이 먼저 닫혔다)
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

    /// <summary>적의 공격을 판정할 때마다 (피격 / 가드 / 패링). 디버프 시스템과 테스트가 구독한다.</summary>
    public event System.Action<EnemyAttack, DefenseResult> Defended;

    public bool Switching => switchTimer > 0f;
    /// <summary>전환 진행도 (0~1).</summary>
    public float SwitchProgress => Switching ? 1f - switchTimer / shieldSwitchTime : 0f;
    /// <summary>손에 든 방패로 가드 중 (서 있거나 걷는 동안만).</summary>
    public bool Guarding => HasShield && In.ShieldHeld && shieldPosition == ShieldPosition.Hand && !Switching && P.InControl;
    /// <summary>방패를 빼앗기지 않았다 (약탈).</summary>
    public bool HasShield => P.Equipment.HasShield;
    public bool ParryActive => parryTimer > 0f;
    public bool ParrySlashReady => parrySlashTimer > 0f;
    public bool JustParried => parryFlashTimer > 0f;
    public bool Hurt => hurtTimer > 0f;
    public int HitsTaken { get; private set; }

    float switchTimer, parryTimer, parryCooldown, guardHitTimer, parrySlashTimer, hurtTimer, parryFlashTimer;
    bool parrySucceeded;

    protected override void Awake()
    {
        base.Awake();
        P.Modifiers.Add(this);
    }

    // ── IPlayerModifier ──
    public bool Blocks(PlayerAction action)
    {
        // 전환 동작 동안은 무방비: 다른 행동을 시작하지 않는다 (이동, 점프는 된다. 패링은 Tick이 따로 받는다)
        if (Switching) return action != PlayerAction.Jump;
        if (!HasShield && action == PlayerAction.ShieldSwitch) return true;
        // 가드 중에는 점프와 관성 돌진 불가 (좌클릭 공격은 된다)
        if (Guarding) return action == PlayerAction.Jump || action == PlayerAction.Charge;
        return false;
    }

    public float MoveSpeedScale => !Guarding ? 1f : guardHitTimer > 0f ? guardHitMoveRatio : guardMoveRatio;

    /// <summary>FixedUpdate 앞부분에서 매 스텝.</summary>
    public void Tick(float dt)
    {
        if (switchTimer > 0f)
        {
            switchTimer -= dt;
            if (switchTimer <= 0f)
            {
                switchTimer = 0f;
                shieldPosition = shieldPosition == ShieldPosition.Back ? ShieldPosition.Hand : ShieldPosition.Back;
                CameraRig.Shake(0.06f, 0.08f); // 방패가 등에 걸리거나 손에 잡히는 묵직한 순간
            }
        }

        // 우클릭을 누르는 순간 패링 판정: 손에 들었거나 전환 중일 때만 (등에 있으면 무반응)
        if (In.ParryPressed && HasShield && parryCooldown <= 0f && (shieldPosition == ShieldPosition.Hand || Switching))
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

    /// <summary>R: 등 ↔ 손 전환 시작.</summary>
    public void StartSwitch()
    {
        if (!Switching) switchTimer = shieldSwitchTime;
    }

    /// <summary>적의 공격이 주인공에게 닿았다. 패링 / 가드 / 등 방패 방어 / 피격을 판정한다.</summary>
    public DefenseResult ReceiveAttack(EnemyAttack atk)
    {
        var result = Resolve(atk);
        Sfx.Play(result switch { DefenseResult.Parried => "parry", DefenseResult.Guarded => "guard", _ => "hurt" });
        Defended?.Invoke(atk, result);
        return result;
    }

    DefenseResult Resolve(EnemyAttack atk)
    {
        Vector2 center = col.bounds.center;
        float dx = atk.origin.x - center.x;
        bool fromFront = Mathf.Abs(dx) < 0.1f || (int)Mathf.Sign(dx) == Facing;

        // 패링: 손에 들었거나 전환 중. 마우스 조준이라 몸이 마우스 쪽을 보고 있어 바로 붙은 적이 등 뒤로 잡히곤 했다:
        // 패링 판정 중에는 어느 쪽에서 오든 그쪽으로 몸을 돌려 받아친다 (2026-12-01, 가드는 그대로 정면만)
        if (ParryActive && !fromFront)
        {
            P.SetFacing(dx > 0f ? 1 : -1);
            fromFront = true;
        }
        if (ParryActive && fromFront)
        {
            parrySucceeded = true;
            parryCooldown = 0f; // 성공한 패링은 패널티가 없다
            parryFlashTimer = 0.12f;
            Effects.Flash(center + new Vector2(Facing * 0.7f, 0.1f), new Vector2(0.5f, 2f), new Color(1f, 1f, 0.85f, 0.95f), 0.1f);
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

        // 가드(홀드): 정면 투사체 소멸, 근접 공격 방어. 막는 순간 잠깐 더 느려진다.
        // 등에 멘 방패: 뒤에서 오는 공격 자동 방어 (전환 중에는 무방비)
        bool guardFront = Guarding && fromFront;
        bool guardBack = HasShield && shieldPosition == ShieldPosition.Back && !Switching && !fromFront;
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

        // 피격 (디버프 시스템이 Defended 이벤트로 디버프를 붙인다)
        if (atk.projectile && atk.proj) atk.proj.Break();
        HitsTaken++;
        hurtTimer = 0.15f;
        CameraRig.Shake(0.2f, 0.15f);
        CameraRig.HitStop(0.04f);
        return DefenseResult.Hit;
    }

    /// <summary>근접 패링: 주인공을 중심으로 원형 충격파. 맞은 적은 잠깐 스턴, 다음 근접 공격은 패링 베기.</summary>
    void ParryShockwave(Vector2 center)
    {
        int n = Phys.OverlapCircle(center, parryShockwaveRadius, P.EnemyMask);
        for (int i = 0; i < n; i++)
            if (Phys.Overlaps[i].TryGetComponent(out Enemy e) && e.Alive) e.Stun(parryStunTime);
        Effects.CircleWave(center, parryShockwaveRadius, new Color(1f, 0.95f, 0.75f, 0.9f));
        EnemyAttacker.ResetNear(center, parryShockwaveRadius + 1.5f); // 뭉친 적: 주변 근접 적의 공격 시도도 처음으로
        parrySlashTimer = parrySlashReadyTime;
        P.Debuffs.NotifyParryShockwave(); // 현상금 표식을 날려 버린다
        CameraRig.HitStop(0.1f);
        CameraRig.Shake(0.3f, 0.2f);
        CameraRig.ScreenFlash(0.6f);
    }

    /// <summary>패링 베기가 준비되어 있으면 써 버린다 (PlayerMelee가 다음 공격을 패링 베기로 바꾼다).</summary>
    public bool TryConsumeParrySlash()
    {
        if (!ParrySlashReady) return false;
        parrySlashTimer = 0f;
        return true;
    }

    /// <summary>도끼 공격의 데미지/범위: 등에 메면 양손(데미지 1.5배), 손에 들면 한 손(범위 조금 줄어듦).</summary>
    public void ModifyAxeAttack(ref int damage, ref Vector2 boxOffset, ref Vector2 boxSize)
    {
        // 등에 멨거나 방패를 빼앗겼으면 도끼를 양손으로 잡는다
        if (!HasShield || (shieldPosition == ShieldPosition.Back && !Switching))
            damage = Mathf.CeilToInt(damage * twoHandDamageScale);
        else if (shieldPosition == ShieldPosition.Hand)
        {
            boxSize *= oneHandRangeScale;
            boxOffset.x *= oneHandRangeScale;
        }
    }

    public void ResetState()
    {
        switchTimer = parryTimer = parryCooldown = guardHitTimer = parrySlashTimer = hurtTimer = parryFlashTimer = 0f;
    }
}
