using System.Collections.Generic;
using UnityEngine;

[System.Flags]
public enum BreakFlags
{
    None = 0,
    Charge = 1,
    Shockwave = 2,
    Melee = 4,
    Axe = 8,
    Slam = 16,
}

/// <summary>
/// 무게로 부술 수 있는 지형. 바리케이드(돌진), 약한 바닥(높은 곳에서 내려찍기) 등.
/// 桜井 #030 판정이 있는 것을 강조: 부서지는 지형에는 불규칙한 금(#222)을 그려 부서지지 않는 벽과 한눈에 구별되게 한다.
/// 높이가 모자란 내려찍기, 너무 느린 관성 돌진은 금만 하나 더 가고 버틴다.
/// 관성 돌진으로 부서지는 벽(가벽)은 차지 공격(모아서 내리찍기)으로도 부서진다.
/// </summary>
public class Breakable : MonoBehaviour, IHittable
{
    public BreakFlags breakBy = BreakFlags.Charge;
    [Tooltip("내려찍기로 부술 때 필요한 최소 낙하 높이(칸)")]
    public float minSlamHeight = 0f;
    public Color debrisColor = new(0.55f, 0.4f, 0.25f);
    public int debrisCount = 10;
    [Tooltip("표면에 그리는 금 수 (크기 1칸당). 0이면 그리지 않는다")]
    public float cracksPerUnit = 0.6f;

    readonly List<GameObject> cracks = new();
    /// <summary>부수기에 모자란 충격을 받았다 (그림이 있으면 금 간 그림으로 바꾼다).</summary>
    public event System.Action Bumped;

    /// <summary>이 공격으로 부서지는가 (차지 공격은 관성 돌진으로 부서지는 벽도 부순다).</summary>
    public bool Accepts(HitInfo hit) => Accepts(hit.type) || (hit.charged && hit.type == HitType.Melee && Accepts(HitType.Charge));

    public bool Accepts(HitType type) => type switch
    {
        HitType.Charge => (breakBy & BreakFlags.Charge) != 0,
        HitType.Shockwave => (breakBy & BreakFlags.Shockwave) != 0,
        HitType.Slam => (breakBy & BreakFlags.Slam) != 0,
        HitType.Melee => (breakBy & BreakFlags.Melee) != 0,
        HitType.Axe => (breakBy & BreakFlags.Axe) != 0,
        _ => false,
    };

    void Start()
    {
        var col = GetComponent<Collider2D>();
        if (!col || cracksPerUnit <= 0f) return;
        Bounds b = col.bounds;
        int n = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(b.size.x, b.size.y) * cracksPerUnit));
        for (int i = 0; i < n; i++)
        {
            Vector2 p = new(Random.Range(b.min.x + 0.1f, b.max.x - 0.1f), Random.Range(b.min.y + 0.1f, b.max.y - 0.1f));
            AddCrack(p, b);
        }
    }

    /// <summary>지그재그 금 하나 (꺾인 선분 3~4개). 지형의 자식으로 두지 않는다 (지형은 크기 배율로 늘린 것이라 회전한 자식이 찌그러진다).</summary>
    void AddCrack(Vector2 start, Bounds b)
    {
        var sr = GetComponent<SpriteRenderer>();
        int order = sr ? sr.sortingOrder + 1 : 1;
        Color c = new(debrisColor.r * 0.35f, debrisColor.g * 0.3f, debrisColor.b * 0.28f, 0.9f);
        bool tall = b.size.y > b.size.x; // 세운 벽은 세로로, 바닥은 가로로 갈라진다
        float baseAngle = (tall ? 90f : 0f) + Random.Range(-35f, 35f);
        Vector2 p = start;
        int segs = Random.Range(3, 5);
        for (int i = 0; i < segs; i++)
        {
            float a = baseAngle + Random.Range(-40f, 40f);
            float len = Random.Range(0.18f, 0.42f);
            Vector2 d = new(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
            Vector2 q = p + d * len;
            q = new Vector2(Mathf.Clamp(q.x, b.min.x + 0.05f, b.max.x - 0.05f), Mathf.Clamp(q.y, b.min.y + 0.05f, b.max.y - 0.05f));
            float w = Mathf.Lerp(0.07f, 0.03f, i / (float)segs); // 끝으로 갈수록 가늘게
            var piece = Effects.Quad((p + q) * 0.5f, new Vector2((q - p).magnitude + 0.02f, w), c, order);
            piece.name = "Crack";
            piece.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(q.y - p.y, q.x - p.x) * Mathf.Rad2Deg);
            cracks.Add(piece.gameObject);
            p = q;
        }
    }

    void OnDisable()
    {
        foreach (var c in cracks) if (c) c.SetActive(false);
    }

    void OnDestroy()
    {
        foreach (var c in cracks) if (c) Destroy(c);
    }

    /// <summary>부수기에 모자란 충격 (낮은 내려찍기, 느린 관성 돌진): 흔들리며 금만 하나 더 간다.</summary>
    public void Bump(Vector2 point)
    {
        var col = GetComponent<Collider2D>();
        Bounds b = col ? col.bounds : new Bounds(transform.position, Vector3.one);
        CameraRig.Shake(0.12f, 0.1f);
        Sfx.Play("land", 0.8f, 0.8f);
        Bumped?.Invoke();
        Effects.Dust(new Vector2(Mathf.Clamp(point.x, b.min.x, b.max.x), b.min.y), 0.5f, new Color(debrisColor.r, debrisColor.g, debrisColor.b, 0.6f));
        if (cracks.Count < 40)
            AddCrack(new Vector2(Mathf.Clamp(point.x, b.min.x + 0.1f, b.max.x - 0.1f), Mathf.Clamp(point.y, b.min.y + 0.1f, b.max.y - 0.1f)), b);
    }

    public void TakeHit(HitInfo hit)
    {
        if (!Accepts(hit)) return;
        var col = GetComponent<Collider2D>();
        Bounds b = col ? col.bounds : new Bounds(transform.position, Vector3.one);
        if (hit.type == HitType.Slam && hit.power < minSlamHeight)
        {
            Bump(new Vector2(hit.point.x, b.max.y)); // 금만 가고 버틴다
            return;
        }
        Effects.Debris(b, debrisColor, debrisCount);
        Sfx.Play("wood_break");
        Effects.Smoke(b.center, Mathf.Min(2f, Mathf.Max(b.size.x, b.size.y) * 0.6f), 3);
        CameraRig.Shake(0.35f, 0.25f);
        CameraRig.HitStop(0.06f);
        if (hit.type == HitType.Charge || hit.charged) CameraRig.ScreenFlash(0.4f);
        gameObject.SetActive(false);
    }
}
