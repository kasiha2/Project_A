using UnityEngine;

[System.Flags]
public enum BreakFlags
{
    None = 0,
    Charge = 1,
    Shockwave = 2,
    Melee = 4,
    Axe = 8,
}

/// <summary>
/// 무게로 부술 수 있는 지형. 바리케이드(돌진), 약한 바닥(충격파) 등.
/// </summary>
public class Breakable : MonoBehaviour, IHittable
{
    public BreakFlags breakBy = BreakFlags.Charge;
    public Color debrisColor = new(0.55f, 0.4f, 0.25f);
    public int debrisCount = 10;

    public bool Accepts(HitType type) => type switch
    {
        HitType.Charge => (breakBy & BreakFlags.Charge) != 0,
        HitType.Shockwave => (breakBy & BreakFlags.Shockwave) != 0,
        HitType.Melee => (breakBy & BreakFlags.Melee) != 0,
        HitType.Axe => (breakBy & BreakFlags.Axe) != 0,
        _ => false,
    };

    public void TakeHit(HitInfo hit)
    {
        if (!Accepts(hit.type)) return;
        var col = GetComponent<Collider2D>();
        Effects.Debris(col ? col.bounds : new Bounds(transform.position, Vector3.one), debrisColor, debrisCount);
        CameraRig.Shake(0.35f, 0.25f);
        CameraRig.HitStop(0.06f);
        gameObject.SetActive(false);
    }
}
