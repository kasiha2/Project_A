using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 평타 콤보 (도끼 3타 / 도끼가 없으면 방패 2타, 근접 패링 직후에는 패링 베기) + 차지 공격.
/// - 도끼 1·2타는 짧은 가로 베기, 3타는 머리 위에서 내리찍기.
/// - 차지 공격: 서서 평타 키를 누르고 있거나(1타 준비가 끝나도 떼지 않으면), 3타 준비 중에 누르고 있으면 도끼를 치켜든 채 힘을 모은다.
///   떼면 도끼를 강하게 내리찍는다 (AttackSet.chargedSlam, 방패병의 방패를 반으로 가른다). 모은 시간만큼 데미지와 히트스톱이 커진다.
/// - 공격 방향은 마우스 쪽(시작할 때 고정, 차지 중에는 마우스를 따라감), 캐릭터도 그쪽을 본다.
/// - 공격이 나가는 순간 무게와 관성으로 몸이 앞으로 쏠린다. 걸으며 치면 멈추지 않고 줄였다가 대시하듯 나간다.
/// - 공격 중에는 슈퍼아머 (맞아도 끊기지 않는다), 입력 버퍼로 콤보를 잇는다.
/// </summary>
public class PlayerMelee : PlayerAbility
{
    [Tooltip("공격 수치 데이터. 비어 있으면 기본값으로 만든다")]
    public AttackSet attacks;
    [Tooltip("공격이 끝나 갈 때(후딜) 이동 입력으로 움직일 수 있는 속도")]
    public float attackMoveSpeed = 2.5f;
    [Tooltip("공격 준비 동작 동안 감속 (서서 치면 멈추고, 걸으며 치면 아래 비율까지만 줄인다)")]
    public float attackBrakeDecel = 40f;
    [Tooltip("걸으며 칠 때 준비 동작 동안 남기는 속도 비율")]
    [Range(0, 1)] public float attackWindupKeepRatio = 0.4f;
    [Tooltip("걸으며 칠 때 공격이 나가는 순간 원래 이동 속도의 이 비율만큼 더 앞으로 쏠린다")]
    [Range(0, 1)] public float attackMomentumCarry = 0.35f;
    [Tooltip("공격이 나갈 때 앞으로 쏠린 몸이 멈추는 감속 (작을수록 더 멀리 미끄러진다)")]
    public float attackLungeDecel = 16f;

    [Header("Charged Slam (차지 공격)")]
    [Tooltip("평타 키를 이 시간 넘게 누르고 있으면 차지로 넘어간다 (짧게 누르면 보통 평타)")]
    public float chargeHoldThreshold = 0.18f;
    [Tooltip("이 시간 동안 모으면 최대 (홀딩 최대 시간)")]
    public float chargeMaxTime = 0.8f;
    [Tooltip("가득 모았을 때 더해지는 데미지")]
    public int chargeBonusDamage = 2;
    [Tooltip("가득 모았을 때 더해지는 히트스톱")]
    public float chargeBonusHitStop = 0.06f;

    AttackData cur;
    int comboIndex;
    bool hitDone;
    bool isParrySlash;
    bool isCharged;       // 이번 공격이 차지 공격(내리찍기)
    bool heldSinceStart;  // 이 공격을 시작한 뒤로 평타 키를 계속 누르고 있다
    bool charging;        // 도끼를 치켜든 채 힘을 모으는 중
    float chargeTime, chargeLevel;
    float entrySpeed;
    Vector2 aim = Vector2.right; // 이번 공격이 나가는 방향
    readonly HashSet<Component> hitSet = new();

    // ── 외형(PlayerView)이 읽는 공격 단계: 준비 → (차지) → 공격 → 팔로스루 (桜井 #049, #077) ──
    /// <summary>공격 준비 동작 중 (차지 포함).</summary>
    public bool Winding => State == PlayerState.Attack && cur != null && !hitDone;
    /// <summary>준비 동작 진행도 (0~1).</summary>
    public float WindupT => cur != null && cur.windup > 0f ? Mathf.Clamp01(StateTime / cur.windup) : 1f;
    /// <summary>공격이 나간 뒤 지난 시간 (팔로스루).</summary>
    public float SinceStrike => cur != null ? Mathf.Max(0f, StateTime - cur.windup) : 0f;
    /// <summary>공격이 나간 뒤 끝날 때까지 시간 (active + recovery).</summary>
    public float StrikeSpan => cur != null ? cur.active + cur.recovery : 0f;
    /// <summary>강한 일격 (3타, 패링 베기, 차지 공격): 자세를 더 크게 잡는다.</summary>
    /// <summary>지금 콤보 몇 번째 타격인가 (0부터).</summary>
    public int ComboIndex => comboIndex;
    public bool HeavyStrike => isParrySlash || isCharged || (cur != null && comboIndex >= 2);
    /// <summary>휘두르는 모양 (가로 / 내리찍기).</summary>
    public AttackStyle Style => cur != null ? cur.style : AttackStyle.Horizontal;
    /// <summary>도끼를 치켜든 채 힘을 모으는 중.</summary>
    public bool Charging => State == PlayerState.Attack && charging;
    /// <summary>모은 정도 (0~1). 차지 중이거나 차지 공격이 나간 뒤에 의미가 있다.</summary>
    public float ChargeLevel => chargeLevel;
    /// <summary>이번 공격이 차지 공격.</summary>
    public bool IsChargedSlam => State == PlayerState.Attack && isCharged;
    /// <summary>이번 공격의 방향.</summary>
    public Vector2 Aim => aim;

    public string CurrentAttackName => State == PlayerState.Attack && cur != null ? (charging ? "Charging" : cur.name) : "-";
    bool AxeInHand => P.axe.State == AxeState.Held && P.Equipment.HasAxe;
    /// <summary>도끼를 들면 도끼 콤보, 던져서 손에 없으면 방패 강타, 빼앗겼거나 방패도 없으면(약탈) 주먹.</summary>
    AttackData[] CurrentCombo => AxeInHand ? attacks.axeCombo
        : P.Equipment.HasAxe && P.Equipment.HasShield ? attacks.shieldCombo : attacks.fistCombo;

    /// <summary>이 공격에서 차지로 넘어갈 수 있는가: 도끼를 들고, 서서 시작한 1타 또는 3타.</summary>
    bool Chargeable => AxeInHand && !isParrySlash && !isCharged && (comboIndex == 0 || comboIndex == 2);

    protected override void Awake()
    {
        base.Awake();
        if (!attacks) attacks = ScriptableObject.CreateInstance<AttackSet>();
    }

    public void StartAttack(int index)
    {
        var set = CurrentCombo;
        comboIndex = Mathf.Clamp(index, 0, set.Length - 1);
        cur = set[comboIndex];
        isCharged = charging = false;
        chargeTime = chargeLevel = 0f;
        // 근접 패링 직후의 다음 공격은 패링 베기 (도끼를 들고 있을 때만, 콤보로 잇지 않는다)
        isParrySlash = AxeInHand && P.Shield.TryConsumeParrySlash();
        if (isParrySlash)
        {
            cur = attacks.parrySlash;
            comboIndex = set.Length;
        }
        P.SetState(PlayerState.Attack);
        hitDone = false;
        heldSinceStart = In.AttackHeld;
        In.ConsumeAttack();
        AimAtStart();
        // 앞으로 걷고 있었으면 그 속도를 기억한다: 멈추지 않고 살짝 줄였다가 공격이 나갈 때 관성으로 다시 붙는다
        bool movingForward = In.Move * Facing > 0f;
        entrySpeed = movingForward ? Mathf.Clamp(rb.linearVelocity.x * Facing, 0f, Motor.walkSpeed) : 0f;
    }

    void AimAtStart()
    {
        if (In.Aiming)
        {
            // 마우스 쪽을 바라보고, 공격 방향(각도)은 시작할 때 고정한다
            aim = In.AimDir;
            if (Mathf.Abs(aim.x) > 0.05f) P.SetFacing(aim.x > 0f ? 1 : -1);
        }
        else
        {
            if (In.Move != 0f) P.SetFacing((int)Mathf.Sign(In.Move));
            aim = new Vector2(Facing, 0f);
        }
    }

    public void Tick(float dt)
    {
        StateTime += dt * P.Modifiers.AttackSpeedScale; // 서리: 언 도끼는 느리다
        heldSinceStart &= In.AttackHeld;

        if (Motor.Grounded)
        {
            float vx = rb.linearVelocity.x;
            if (!hitDone)
                // 준비(차지 포함): 서서 치면 멈춰 서고, 걸으며 치면 속도를 살짝만 줄인다
                vx = Mathf.MoveTowards(vx, charging ? 0f : Facing * entrySpeed * attackWindupKeepRatio, attackBrakeDecel * dt);
            else
                vx = Mathf.MoveTowards(vx, In.Move * attackMoveSpeed, attackLungeDecel * dt); // 쏠린 몸이 멈춘다
            rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        }

        if (charging)
        {
            ChargeTick(dt);
            return;
        }

        var a = cur;
        if (!hitDone && StateTime >= a.windup)
        {
            // 1타·3타 준비가 끝났는데 아직 누르고 있다: 차지로 넘어간다 (짧게 누른 것과 구별하려고 조금 더 기다린다)
            if (Chargeable && heldSinceStart)
            {
                if (StateTime < chargeHoldThreshold) return;
                BeginCharge();
                return;
            }
            Strike(a);
        }

        if (StateTime >= a.windup + a.active && In.AttackBuffered && comboIndex + 1 < CurrentCombo.Length && !isCharged)
        {
            StartAttack(comboIndex + 1);
            return;
        }

        if (StateTime >= a.Duration)
        {
            P.SetState(PlayerState.Idle);
            comboIndex = 0;
            isCharged = false;
        }
    }

    void BeginCharge()
    {
        charging = true;
        chargeTime = 0f;
        chargeLevel = 0f;
    }

    /// <summary>도끼를 치켜든 채 힘을 모은다. 마우스 쪽을 따라 본다. 떼면 내리찍는다.</summary>
    void ChargeTick(float dt)
    {
        chargeTime += dt;
        float before = chargeLevel;
        chargeLevel = Mathf.Clamp01(chargeTime / Mathf.Max(0.01f, chargeMaxTime));
        if (before < 1f && chargeLevel >= 1f)
        {
            // 가득 모았다: 지금 떼면 최대
            Vector2 c = (Vector2)transform.position + Vector2.up * 1.1f;
            Effects.CircleWave(c, 1.3f, new Color(1f, 0.85f, 0.45f, 0.9f), 0.25f, 18);
            CameraRig.Shake(0.08f, 0.1f);
        }
        if (!In.AttackHeld || !AxeInHand) ReleaseCharge();
    }

    void ReleaseCharge()
    {
        charging = false;
        isCharged = true;
        cur = attacks.chargedSlam;
        comboIndex = CurrentCombo.Length; // 차지 공격 뒤로는 콤보를 잇지 않는다
        AimAtStart();
        StateTime = 0f;
        hitDone = false;
        entrySpeed = 0f;
    }

    void Strike(AttackData a)
    {
        hitDone = true;
        // 공격이 나가는 순간 무게와 관성으로 몸이 앞으로 쏠린다 (걸으며 쳤다면 원래 이동 속도의 일부가 더해진다)
        float forward = Mathf.Max(rb.linearVelocity.x * Facing, a.lunge + entrySpeed * attackMomentumCarry);
        rb.linearVelocity = new Vector2(Facing * forward, rb.linearVelocity.y);
        Sfx.Play(HeavyStrike ? "swing_heavy" : "swing", 0.8f);
        DoHit(a);
    }

    void DoHit(AttackData a)
    {
        // 공격 범위: 몸(boxOffset.y 높이)에서 공격 방향으로 boxOffset.x만큼, 그 방향 각도로 기울인 상자
        Vector2 dir = aim;
        bool isAxe = AxeInHand;
        int damage = a.damage + (isCharged ? Mathf.RoundToInt(chargeBonusDamage * chargeLevel) : 0);
        float hitStop = a.hitStop + (isCharged ? chargeBonusHitStop * chargeLevel : 0f);
        Vector2 boxOffset = a.boxOffset, boxSize = a.boxSize;
        if (isAxe && !isParrySlash) P.Shield.ModifyAxeAttack(ref damage, ref boxOffset, ref boxSize); // 등: 양손 1.5배 / 손: 범위 축소
        Vector2 center = (Vector2)transform.position + new Vector2(0f, boxOffset.y) + dir * boxOffset.x;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        if (dir.x < 0f) angle -= 180f; // 상자는 좌우 대칭이므로 뒤집힌 각도로 맞춘다
        if (isParrySlash)
        {
            // 패링 베기: 가늘고 긴 섬광 + 잔상
            Effects.Flash(center, new Vector2(boxSize.x, 0.12f), Color.white, 0.14f, angle);
            Effects.Hitbox(center, boxSize, new Color(1f, 0.95f, 0.8f, 0.5f), 0.1f, angle);
        }
        else if (isAxe)
        {
            // 도끼 풍절 자국 (桜井 #177: 무기 성격에 맞게)
            // 가로 베기: 앞쪽으로 좁고 얇게 / 내리찍기: 머리 위부터 크게 / 차지: 더 크고 두껍게
            Vector2 pivot = (Vector2)transform.position + new Vector2(0f, boxOffset.y);
            float radius = boxOffset.x + boxSize.x * 0.3f;
            var slashColor = new Color(1f, 0.9f, 0.65f, 0.85f);
            if (isCharged)
                Effects.Slash(pivot, dir, radius * 1.1f, 165f, 0.75f, new Color(1f, 0.82f, 0.5f, 0.95f), 0.2f);
            else if (a.style == AttackStyle.Overhead)
                Effects.Slash(pivot, dir, radius, 150f, 0.55f, slashColor, 0.16f);
            else
                Effects.Slash(pivot, dir, radius, 70f, 0.3f, slashColor, 0.1f);
            Effects.Hitbox(center, boxSize, new Color(1f, 0.9f, 0.6f, 0.18f), 0.06f, angle);
        }
        else
        {
            // 방패 강타, 주먹: 짧고 두꺼운 둔탁한 자국 (판정 상자는 개발용으로만)
            Vector2 pivot = (Vector2)transform.position + new Vector2(0f, boxOffset.y);
            Effects.Slash(pivot, dir, boxOffset.x + boxSize.x * 0.2f, 50f, 0.4f, new Color(0.8f, 0.88f, 1f, 0.8f), 0.08f);
            Effects.Hitbox(center, boxSize, new Color(0.6f, 0.8f, 1f, 0.45f), 0.08f, angle);
        }

        P.Debuffs.NotifyMeleeSwing(center, boxSize, angle); // 족쇄 사슬 끊기
        if (isCharged) P.Debuffs.NotifyChargedSlam(chargeLevel); // 서리 깨기

        bool any = false;
        hitSet.Clear();
        int n = Phys.OverlapBox(center, boxSize, angle, P.hittableMask);
        for (int i = 0; i < n; i++)
        {
            var target = Phys.Overlaps[i].GetComponentInParent<IHittable>();
            if (target == null || !hitSet.Add((Component)target)) continue;
            target.TakeHit(new HitInfo
            {
                damage = damage,
                knockback = dir * a.knockback.x + Vector2.up * a.knockback.y, // 공격 방향으로 밀고, 조금 띄운다
                type = HitType.Melee,
                point = center,
                power = isCharged ? chargeLevel : 0f,
                splitsShield = a.splitsShield,
                charged = isCharged,
            });
            if (!(target is Breakable)) any = true;
        }
        if (isCharged)
        {
            // 차지 공격: 맞히지 못해도 땅이 울린다
            Effects.Dust(new Vector2(center.x, col.bounds.min.y), 0.6f + 0.4f * chargeLevel, new Color(0.5f, 0.47f, 0.4f, 0.75f));
            if (!any) CameraRig.Shake(a.shake * 0.5f, 0.15f);
        }
        if (any)
        {
            CameraRig.HitStop(hitStop);
            CameraRig.Shake(a.shake, 0.12f);
        }
    }
}
