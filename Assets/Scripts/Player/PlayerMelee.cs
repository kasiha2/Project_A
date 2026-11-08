using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 평타 콤보 (도끼 3타 / 도끼가 없으면 방패 2타, 근접 패링 직후에는 패링 베기).
/// - 공격 방향은 마우스 쪽(시작할 때 고정), 캐릭터도 그쪽을 본다.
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

    AttackData cur;
    int comboIndex;
    bool hitDone;
    bool isParrySlash;
    float entrySpeed;
    Vector2 aim = Vector2.right; // 이번 공격이 나가는 방향
    readonly HashSet<Component> hitSet = new();

    public string CurrentAttackName => State == PlayerState.Attack && cur != null ? cur.name : "-";
    bool AxeInHand => P.axe.State == AxeState.Held && P.Equipment.HasAxe;
    /// <summary>도끼를 들면 도끼 콤보, 던져서 손에 없으면 방패 강타, 빼앗겼거나 방패도 없으면(약탈) 주먹.</summary>
    AttackData[] CurrentCombo => AxeInHand ? attacks.axeCombo
        : P.Equipment.HasAxe && P.Equipment.HasShield ? attacks.shieldCombo : attacks.fistCombo;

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
        // 근접 패링 직후의 다음 공격은 패링 베기 (도끼를 들고 있을 때만, 콤보로 잇지 않는다)
        isParrySlash = AxeInHand && P.Shield.TryConsumeParrySlash();
        if (isParrySlash)
        {
            cur = attacks.parrySlash;
            comboIndex = set.Length;
        }
        P.SetState(PlayerState.Attack);
        hitDone = false;
        In.ConsumeAttack();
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
        // 앞으로 걷고 있었으면 그 속도를 기억한다: 멈추지 않고 살짝 줄였다가 공격이 나갈 때 관성으로 다시 붙는다
        bool movingForward = In.Move * Facing > 0f;
        entrySpeed = movingForward ? Mathf.Clamp(rb.linearVelocity.x * Facing, 0f, Motor.walkSpeed) : 0f;
    }

    public void Tick(float dt)
    {
        var a = cur;
        StateTime += dt;

        if (Motor.Grounded)
        {
            float vx = rb.linearVelocity.x;
            if (!hitDone)
                // 준비: 서서 치면 멈춰 서고, 걸으며 치면 속도를 살짝만 줄인다
                vx = Mathf.MoveTowards(vx, Facing * entrySpeed * attackWindupKeepRatio, attackBrakeDecel * dt);
            else
                vx = Mathf.MoveTowards(vx, In.Move * attackMoveSpeed, attackLungeDecel * dt); // 쏠린 몸이 멈춘다
            rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
        }

        if (!hitDone && StateTime >= a.windup)
        {
            hitDone = true;
            // 공격이 나가는 순간 무게와 관성으로 몸이 앞으로 쏠린다 (걸으며 쳤다면 원래 이동 속도의 일부가 더해진다)
            float forward = Mathf.Max(rb.linearVelocity.x * Facing, a.lunge + entrySpeed * attackMomentumCarry);
            rb.linearVelocity = new Vector2(Facing * forward, rb.linearVelocity.y);
            DoHit(a);
        }

        if (StateTime >= a.windup + a.active && In.AttackBuffered && comboIndex + 1 < CurrentCombo.Length)
        {
            StartAttack(comboIndex + 1);
            return;
        }

        if (StateTime >= a.Duration)
        {
            P.SetState(PlayerState.Idle);
            comboIndex = 0;
        }
    }

    void DoHit(AttackData a)
    {
        // 공격 범위: 몸(boxOffset.y 높이)에서 공격 방향으로 boxOffset.x만큼, 그 방향 각도로 기울인 상자
        Vector2 dir = aim;
        bool isAxe = AxeInHand;
        int damage = a.damage;
        Vector2 boxOffset = a.boxOffset, boxSize = a.boxSize;
        if (isAxe && !isParrySlash) P.Shield.ModifyAxeAttack(ref damage, ref boxOffset, ref boxSize); // 등: 양손 1.5배 / 손: 범위 축소
        Vector2 center = (Vector2)transform.position + new Vector2(0f, boxOffset.y) + dir * boxOffset.x;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        if (dir.x < 0f) angle -= 180f; // 상자는 좌우 대칭이므로 뒤집힌 각도로 맞춘다
        if (isParrySlash)
        {
            // 패링 베기: 가늘고 긴 섬광 + 잔상
            Effects.Flash(center, new Vector2(boxSize.x, 0.12f), Color.white, 0.14f, angle);
            Effects.Flash(center, boxSize, new Color(1f, 0.95f, 0.8f, 0.5f), 0.1f, angle);
        }
        else
            Effects.Flash(center, boxSize, isAxe ? new Color(1f, 0.9f, 0.6f, 0.45f) : new Color(0.6f, 0.8f, 1f, 0.45f), 0.08f, angle);

        P.Debuffs.NotifyMeleeSwing(center, boxSize, angle); // 족쇄 사슬 끊기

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
            });
            if (!(target is Breakable)) any = true;
        }
        if (any)
        {
            CameraRig.HitStop(a.hitStop);
            CameraRig.Shake(a.shake, 0.12f);
        }
    }
}
