using UnityEngine;

/// <summary>
/// 약탈 (장비): 도둑(EnemyThief)이 도끼(손에 들고 있으면) 또는 방패를 빼앗아 보따리에 넣고 달아난다.
/// 도끼를 빼앗기면 주먹으로 싸우고 던지기와 도끼 기술을 못 쓴다. 방패를 빼앗기면 가드, 패링, 등 방패 방어를 못 한다.
/// 해제: 도둑을 쫓아가 처치하고 떨어진 보따리(LootBundle)를 줍는다.
/// (나중에 넣을 디버프 일괄 해제 아이템도 이 디버프의 대상이 된다)
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Debuff/Loot", fileName = "Loot")]
public class LootDef : DebuffDef
{
    public Color flashColor = new(1f, 0.85f, 0.3f);

    void Reset()
    {
        displayName = "약탈";
        part = BodyPart.Gear;
        maxStacks = 2; // 도끼와 방패
    }

    public override Debuff Create() => new LootDebuff(this);
}

/// <summary>훔친 장비를 들고 달아나는 적 (약탈 도둑, 돈을 중시하는 수장).</summary>
public interface ILootCarrier
{
    void OnStole(LootDebuff loot);
}

public class LootDebuff : Debuff
{
    readonly LootDef def;
    public Gear Stolen { get; private set; }
    bool returned;

    public LootDebuff(LootDef def) => this.def = def;

    public override void OnApply(DebuffContext ctx)
    {
        var eq = P.Equipment;
        ILootCarrier thief = null;
        if (Source) Source.TryGetComponent(out thief);
        bool axeInHand = P.axe.State == AxeState.Held && eq.HasAxe;
        if (axeInHand) Stolen = Gear.Axe;
        else if (eq.HasShield) Stolen = Gear.Shield;
        else if (eq.HasAxe) Stolen = Gear.Axe;
        else { Release(); return; } // 빼앗을 것이 없다

        if (Stolen == Gear.Axe && P.axe.State != AxeState.Held) P.axe.Catch(); // 날아가던 도끼도 빼앗는다
        eq.SetStolen(Stolen, true);
        Effects.Flash(P.Col.bounds.center, new Vector2(1.2f, 1.6f), def.flashColor, 0.12f);
        CameraRig.Shake(0.2f, 0.15f);
        if (thief != null) thief.OnStole(this);
        else Return(); // 도둑이 없으면 바로 돌려준다 (안전장치)
    }

    /// <summary>보따리를 주웠다: 장비가 돌아온다.</summary>
    public void Return()
    {
        if (returned) return;
        returned = true;
        Release();
    }

    public override void OnRemove()
    {
        P.Equipment.SetStolen(Stolen, false);
        Effects.Flash(P.Col.bounds.center, new Vector2(1.2f, 1.6f), def.flashColor, 0.12f);
    }

    public override bool Blocks(PlayerAction action) =>
        Stolen == Gear.Axe && (action == PlayerAction.Throw || action == PlayerAction.AxeSkill);
}
