using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 주인공에게 붙은 봉인 디버프 관리: 붙이기(적 공격에 피격되면 그 공격의 디버프), 해제 조건 알리기, 봉인(게임오버) 판정.
/// 봉인 조건 (하나라도 해당되면):
/// - 전신 결박: 발(족쇄) + 팔·몸통(무장 봉쇄) + 등(중압)
/// - 이동 제약 디버프 3개 (족쇄 여러 개 포함)
/// - 종류와 상관없이 5개
/// 위험도는 발밑 봉인진(SealCircleView)으로 보여 준다.
/// </summary>
public class DebuffManager : PlayerAbility
{
    [Tooltip("이동 제약 디버프가 이만큼 겹치면 봉인")]
    public int movementSealCount = 3;
    [Tooltip("같은 종류의 두 번째부터는 이동 제약을 이만큼으로 센다 (족쇄만으로 이동 봉인되려면 1 + 0.5×4 = 5개). " +
             "'종류와 상관없이 5개'는 겹친 것도 하나씩 센다 (2026-11-24 사용자 결정, 수치 초안)")]
    [Range(0f, 1f)] public float sameTypeWeight = 0.5f;
    [Tooltip("종류와 상관없이 이만큼 붙으면 봉인")]
    public int totalSealCount = 5;
    [Tooltip("봉인 연출 뒤 이 시간이 지나면 지금 필드를 처음부터 다시 시작한다")]
    public float sealRestartDelay = 3f;
    [Tooltip("끄면 봉인된 채로 멈춰 있다 (자동 테스트용)")]
    public bool autoRestart = true;

    readonly List<Debuff> active = new();
    SealCircleView seal;

    public IReadOnlyList<Debuff> Active => active;
    public int Count => active.Count;
    public bool Sealed { get; private set; }
    public string SealReason { get; private set; } = "";

    /// <summary>봉인까지 남은 디버프 수 (가장 가까운 조건 기준). 0이면 봉인.</summary>
    public int StepsToSeal { get; private set; } = 99;

    protected override void Awake()
    {
        base.Awake();
        seal = new GameObject("SealCircle").AddComponent<SealCircleView>();
        seal.transform.SetParent(transform, false);
    }

    void Start()
    {
        P.Shield.Defended += OnDefended;
    }

    void OnDestroy()
    {
        if (P && P.Shield) P.Shield.Defended -= OnDefended;
        EnemyAttacker.RangedTempo = 1f;
    }

    /// <summary>적의 공격에 피격되면 그 공격에 실린 디버프가 붙는다 (막거나 패링하면 붙지 않는다).</summary>
    void OnDefended(EnemyAttack atk, DefenseResult result)
    {
        if (result != DefenseResult.Hit || !atk.payload) return;
        Vector2 center = col.bounds.center;
        Vector2 dir = center - atk.origin;
        Apply(atk.payload, new DebuffContext
        {
            hitPoint = atk.origin,
            direction = dir.sqrMagnitude > 0.0001f ? dir.normalized : new Vector2(-Facing, 0f),
            source = atk.source,
        });
    }

    public int Stacks(DebuffDef def)
    {
        int n = 0;
        foreach (var d in active) if (d.Def == def) n++;
        return n;
    }

    public bool Has<T>() where T : Debuff
    {
        foreach (var d in active) if (d is T) return true;
        return false;
    }

    public T Find<T>() where T : Debuff
    {
        foreach (var d in active) if (d is T t) return t;
        return null;
    }

    /// <summary>디버프를 붙인다. 최대 개수까지 붙어 있으면 가장 오래된 것을 다시 건다.</summary>
    public Debuff Apply(DebuffDef def, DebuffContext ctx)
    {
        if (Sealed || !def) return null;
        if (Stacks(def) >= def.maxStacks)
        {
            foreach (var d in active)
                if (d.Def == def) { d.OnReapply(ctx); return d; }
        }
        var debuff = def.Create();
        debuff.Init(def, this, P, ctx);
        active.Add(debuff);
        P.Modifiers.Add(debuff);
        debuff.OnApply(ctx);
        if (!debuff.Removed) { CameraRig.Shake(0.15f, 0.12f); Sfx.Play("debuff", 0.8f); }
        Evaluate();
        return debuff;
    }

    public void Remove(Debuff d)
    {
        if (!active.Remove(d)) return;
        if (!Sealed) Sfx.Play("release", 0.7f);
        P.Modifiers.Remove(d);
        d.MarkRemoved();
        d.OnRemove();
        Evaluate();
    }

    public void ClearAll()
    {
        for (int i = active.Count - 1; i >= 0; i--) Remove(active[i]);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        for (int i = active.Count - 1; i >= 0; i--)
            if (i < active.Count) active[i].Tick(dt);
        seal.Show(StepsToSeal, Sealed);
    }

    /// <summary>PlayerController.FixedUpdate에서 주인공 이동이 끝난 뒤.</summary>
    public void FixedTick(float dt)
    {
        if (In.AttackPressed) Dispatch(d => d.OnAttackPressed());
        for (int i = active.Count - 1; i >= 0; i--)
            if (i < active.Count) active[i].FixedTick(dt);
    }

    // ── 해제 조건이 되는 전투 행동 (각 기능이 부른다) ──
    // 값을 넘기는 알림은 람다가 값을 붙잡느라 부를 때마다 객체를 만들므로 직접 돈다 (휘두를 때마다 불린다)
    public void NotifySlam(float dropHeight)
    {
        for (int i = active.Count - 1; i >= 0; i--) if (i < active.Count) active[i].OnSlam(dropHeight);
    }
    public void NotifyParryShockwave() => Dispatch(d => d.OnParryShockwave());
    public void NotifyAxeDashImpact() => Dispatch(d => d.OnAxeDashImpact());
    public void NotifyMeleeSwing(Vector2 center, Vector2 size, float angle)
    {
        for (int i = active.Count - 1; i >= 0; i--) if (i < active.Count) active[i].OnMeleeSwing(center, size, angle);
    }
    public void NotifyChargedSlam(float level)
    {
        for (int i = active.Count - 1; i >= 0; i--) if (i < active.Count) active[i].OnChargedSlam(level);
    }

    void Dispatch(System.Action<Debuff> call)
    {
        if (active.Count == 0) return;
        for (int i = active.Count - 1; i >= 0; i--)
            if (i < active.Count) call(active[i]);
    }

    // ── 봉인 판정 ──
    readonly System.Collections.Generic.HashSet<DebuffDef> countedDefs = new();
    void Evaluate()
    {
        bool feet = false, torso = false, back = false;
        float movement = 0f;
        countedDefs.Clear();
        foreach (var d in active)
        {
            switch (d.Def.part)
            {
                case BodyPart.Feet: feet = true; break;
                case BodyPart.Torso: torso = true; break;
                case BodyPart.Back: back = true; break;
            }
            if (d.Def.restrictsMovement) movement += countedDefs.Add(d.Def) ? 1f : sameTypeWeight; // 같은 종류는 두 번째부터 덜 센다
        }
        int wholeBodyLeft = 3 - ((feet ? 1 : 0) + (torso ? 1 : 0) + (back ? 1 : 0));
        int movementLeft = Mathf.CeilToInt(movementSealCount - movement - 0.001f);
        int totalLeft = totalSealCount - active.Count;
        StepsToSeal = Mathf.Max(0, Mathf.Min(wholeBodyLeft, Mathf.Min(movementLeft, totalLeft)));
        if (Sealed || StepsToSeal > 0) return;
        SealReason = wholeBodyLeft <= 0 ? "전신 결박" : movementLeft <= 0 ? "이동 봉인" : "봉인";
        StartCoroutine(SealRoutine());
    }

    /// <summary>봉인: 바닥의 봉인진에서 사슬이 솟아 주인공을 묶는다 → 잠시 뒤 필드를 다시 시작한다.</summary>
    IEnumerator SealRoutine()
    {
        Sealed = true;
        if (rb.bodyType != RigidbodyType2D.Dynamic) rb.bodyType = RigidbodyType2D.Dynamic;
        P.View.SetBehindWall(false);
        rb.linearVelocity = Vector2.zero;
        P.SetState(PlayerState.Sealed);
        // 자기 미스에도 멈춤 + 번쩍임 (桜井 #003): 봉인되는 순간을 또렷하게
        CameraRig.HitStop(0.25f, true);
        CameraRig.ScreenFlash(1f);
        CameraRig.Shake(0.4f, 0.5f);
        seal.PlaySeal();
        Sfx.Play("sealed");
        WorldText.Say(SealReason, (Vector2)transform.position + new Vector2(0f, 2.8f), new Color(0.85f, 0.75f, 1f), sealRestartDelay, 0.6f);
        yield return new WaitForSeconds(sealRestartDelay);
        if (!autoRestart) yield break;
        // 스테이지: 게임오버 화면 (다시 도전 / 타이틀). 시험 필드: 그 필드를 처음부터
        if (StageFlow.Instance) StageFlow.Instance.ShowGameOver(SealReason);
        else FieldTeleporter.RestartCurrent();
    }
}
