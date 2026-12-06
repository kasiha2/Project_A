using UnityEngine;

/// <summary>
/// 붙어 있는 디버프 하나 (실행 객체). IPlayerModifier로 행동 제한과 이동/점프 배율을 건다.
/// 해제 조건이 되는 전투 행동은 DebuffManager가 On… 메서드로 알려 준다. 해제할 때는 Release().
/// </summary>
public abstract class Debuff : IPlayerModifier
{
    public DebuffDef Def { get; private set; }
    public Enemy Source { get; private set; }
    public bool Removed { get; private set; }
    protected DebuffManager Manager { get; private set; }
    protected PlayerController P { get; private set; }

    internal void Init(DebuffDef def, DebuffManager manager, PlayerController player, DebuffContext ctx)
    {
        Def = def;
        Manager = manager;
        P = player;
        Source = ctx.source;
    }

    internal void MarkRemoved() => Removed = true;

    /// <summary>스스로 풀린다.</summary>
    protected void Release() => Manager.Remove(this);

    public virtual void OnApply(DebuffContext ctx) { }
    /// <summary>최대 개수까지 붙어 있는데 또 맞았다 (가장 오래된 것을 다시 건다).</summary>
    public virtual void OnReapply(DebuffContext ctx) { }
    public virtual void OnRemove() { }
    /// <summary>매 프레임 (외형).</summary>
    public virtual void Tick(float dt) { }
    /// <summary>매 물리 스텝, 주인공 이동이 끝난 뒤 (사슬 당김 등).</summary>
    public virtual void FixedTick(float dt) { }

    // ── 해제 조건이 되는 전투 행동 ──
    public virtual void OnSlam(float dropHeight) { }
    public virtual void OnParryShockwave() { }
    public virtual void OnAxeDashImpact() { }
    public virtual void OnAttackPressed() { }
    public virtual void OnMeleeSwing(Vector2 center, Vector2 size, float angle) { }
    /// <summary>차지 공격(내리찍기)이 나갔다. level = 모은 정도 (0~1).</summary>
    public virtual void OnChargedSlam(float level) { }

    // ── IPlayerModifier ──
    public virtual bool Blocks(PlayerAction action) => false;
    public virtual float MoveSpeedScale => 1f;
    public virtual float JumpScale => 1f;
    public virtual float AttackSpeedScale => 1f;
}
