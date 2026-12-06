using UnityEngine;

/// <summary>
/// Shockwave: 높은 곳에서 떨어진 착지 충격파. Slam: 내려찍기 충격파.
/// Pull: 박힌 도끼 쪽으로 몸을 날리며 들이받기.
/// </summary>
public enum HitType { Melee, Charge, Shockwave, Slam, Axe, Pull }

public struct HitInfo
{
    public int damage;
    public Vector2 knockback;
    public HitType type;
    public Vector2 point;
    /// <summary>타격 세기. 내려찍기는 낙하 높이(칸)를 넣는다.</summary>
    public float power;
    /// <summary>방패병의 방패를 반으로 가른다 (차지 공격, Q 도끼 돌진).</summary>
    public bool splitsShield;
    /// <summary>차지 공격(모아서 내리찍기). 관성 돌진으로 부서지는 벽(가벽)도 부순다.</summary>
    public bool charged;
}

public interface IHittable
{
    void TakeHit(HitInfo hit);
}
