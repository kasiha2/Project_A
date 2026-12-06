using System.Collections.Generic;

/// <summary>주인공이 시작하는 행동 (제한 대상).</summary>
public enum PlayerAction { Jump, SuperJump, Charge, Attack, Throw, AxeSkill, Slam, ShieldSwitch }

/// <summary>
/// 주인공의 행동을 막거나 이동 속도를 바꾸는 것 (방패 가드/전환, 앞으로 디버프: 족쇄, 둔화, 중압, 무장 봉쇄 등).
/// 기능 코드를 고치지 않고 이 인터페이스를 구현해 PlayerModifiers에 등록하면 된다.
/// </summary>
public interface IPlayerModifier
{
    bool Blocks(PlayerAction action);
    /// <summary>걷기 속도 배율 (1 = 영향 없음). 여러 개면 곱한다.</summary>
    float MoveSpeedScale { get; }
    /// <summary>점프 높이 배율 (1 = 영향 없음).</summary>
    float JumpScale => 1f;
    /// <summary>평타 동작 속도 배율 (1 = 영향 없음, 작을수록 느리다).</summary>
    float AttackSpeedScale => 1f;
}

/// <summary>등록된 IPlayerModifier들을 모아 묻는다. 각 기능은 행동을 시작하기 전에 여기에 묻는다.</summary>
public class PlayerModifiers
{
    readonly List<IPlayerModifier> modifiers = new();

    public void Add(IPlayerModifier m) { if (!modifiers.Contains(m)) modifiers.Add(m); }
    public void Remove(IPlayerModifier m) => modifiers.Remove(m);

    public bool Blocks(PlayerAction action)
    {
        for (int i = 0; i < modifiers.Count; i++)
            if (modifiers[i].Blocks(action)) return true;
        return false;
    }

    public bool Allows(PlayerAction action) => !Blocks(action);

    public float JumpScale
    {
        get
        {
            float s = 1f;
            for (int i = 0; i < modifiers.Count; i++) s *= modifiers[i].JumpScale;
            return s;
        }
    }

    public float AttackSpeedScale
    {
        get
        {
            float s = 1f;
            for (int i = 0; i < modifiers.Count; i++) s *= modifiers[i].AttackSpeedScale;
            return s;
        }
    }

    public float MoveSpeedScale
    {
        get
        {
            float s = 1f;
            for (int i = 0; i < modifiers.Count; i++) s *= modifiers[i].MoveSpeedScale;
            return s;
        }
    }
}
