using UnityEngine;

/// <summary>디버프가 붙는 몸의 부위. 부위마다 디버프 하나: 보는 순간 무엇이 붙었는지 알 수 있게.</summary>
public enum BodyPart { Feet, Torso, Back, Head, Sight, Gear, Waist, Weapon }

/// <summary>
/// 디버프 정의 (수치 데이터, ScriptableObject). 종류마다 이 클래스를 상속해 수치를 두고, Create로 실행 객체를 만든다.
/// 새 디버프는 DebuffDef + Debuff 한 쌍을 추가하면 된다 (DebuffManager는 고치지 않는다).
/// </summary>
public abstract class DebuffDef : ScriptableObject
{
    public string displayName = "디버프";
    public BodyPart part;
    [Tooltip("이동 제약 디버프 (3개가 겹치면 봉인)")]
    public bool restrictsMovement;
    [Tooltip("동시에 붙을 수 있는 최대 개수. 다 찼으면 가장 오래된 것을 다시 건다")]
    [Min(1)] public int maxStacks = 1;

    public abstract Debuff Create();
}

/// <summary>디버프가 붙는 순간의 정보.</summary>
public struct DebuffContext
{
    public Vector2 hitPoint;    // 맞은 지점
    public Vector2 direction;   // 공격이 날아온 방향 (공격자 → 주인공)
    public Enemy source;        // 디버프를 건 적 (없을 수 있다)
}
