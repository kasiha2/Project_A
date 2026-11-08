using UnityEngine;

public enum DefenseResult { Hit, Guarded, Parried }

/// <summary>적의 공격 한 번 (근접 / 투사체). 주인공은 PlayerShield.ReceiveAttack으로 판정한다.</summary>
public struct EnemyAttack
{
    public Vector2 origin;        // 공격이 날아온 지점 (근접: 적 몸 중심, 투사체: 투사체 위치)
    public bool projectile;
    public Enemy source;          // 공격한 적 (없을 수 있다)
    public Projectile proj;       // 투사체 공격이면 그 투사체
    public DebuffDef payload;     // 맞으면(피격) 붙는 디버프 (없을 수 있다)
}
