/// <summary>
/// 주인공 장비 상태: 약탈로 빼앗겼는지 (도끼 / 방패).
/// 도끼를 빼앗기면 주먹으로 싸우고 던지기와 도끼 기술을 못 쓴다. 방패를 빼앗기면 가드, 패링, 등 방패 방어를 못 하지만 도끼는 양손으로 잡는다.
/// </summary>
public enum Gear { Axe, Shield }

public class PlayerEquipment
{
    public bool AxeStolen { get; private set; }
    public bool ShieldStolen { get; private set; }
    public bool HasAxe => !AxeStolen;
    public bool HasShield => !ShieldStolen;

    public bool IsStolen(Gear g) => g == Gear.Axe ? AxeStolen : ShieldStolen;

    public void SetStolen(Gear g, bool stolen)
    {
        if (g == Gear.Axe) AxeStolen = stolen;
        else ShieldStolen = stolen;
    }

    public void Reset() => AxeStolen = ShieldStolen = false;
}
