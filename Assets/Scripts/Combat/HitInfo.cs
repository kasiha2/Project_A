using UnityEngine;

public enum HitType { Melee, Charge, Shockwave, Axe }

public struct HitInfo
{
    public int damage;
    public Vector2 knockback;
    public HitType type;
    public Vector2 point;
}

public interface IHittable
{
    void TakeHit(HitInfo hit);
}
