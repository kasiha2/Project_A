using UnityEngine;

/// <summary>
/// 물리 질의 공용 버퍼. Physics2D.*All 처럼 호출할 때마다 배열을 새로 만들지 않는다.
/// 결과(Overlaps / Hits)는 같은 종류의 다음 질의 전까지만 유효하다:
/// 결과를 도는 반복문 안에서 같은 종류의 질의를 다시 부르지 말고, 필요하면 먼저 복사한다.
/// 트리거와 한쪽 방향 발판(usedByEffector) 처리는 호출하는 쪽이 정한다.
/// </summary>
public static class Phys
{
    public const int Capacity = 64;
    public static readonly Collider2D[] Overlaps = new Collider2D[Capacity];
    public static readonly RaycastHit2D[] Hits = new RaycastHit2D[Capacity];

    public static ContactFilter2D Filter(LayerMask mask)
    {
        var f = new ContactFilter2D { useLayerMask = true, layerMask = mask, useTriggers = false };
        return f;
    }

    public static int OverlapBox(Vector2 center, Vector2 size, float angle, LayerMask mask) =>
        Physics2D.OverlapBox(center, size, angle, Filter(mask), Overlaps);

    public static int OverlapCircle(Vector2 center, float radius, LayerMask mask) =>
        Physics2D.OverlapCircle(center, radius, Filter(mask), Overlaps);

    public static int OverlapPoint(Vector2 point, LayerMask mask) =>
        Physics2D.OverlapPoint(point, Filter(mask), Overlaps);

    public static int BoxCast(Vector2 origin, Vector2 size, float angle, Vector2 dir, float distance, LayerMask mask) =>
        Physics2D.BoxCast(origin, size, angle, dir, Filter(mask), Hits, distance);

    public static int CircleCast(Vector2 origin, float radius, Vector2 dir, float distance, LayerMask mask) =>
        Physics2D.CircleCast(origin, radius, dir, Filter(mask), Hits, distance);

    public static int Raycast(Vector2 origin, Vector2 dir, float distance, LayerMask mask) =>
        Physics2D.Raycast(origin, dir, Filter(mask), Hits, distance);

    /// <summary>점이 단단한 지형(트리거, 한쪽 방향 발판 제외) 속에 있는가.</summary>
    public static bool PointInSolid(Vector2 point, LayerMask mask)
    {
        int n = OverlapPoint(point, mask);
        for (int i = 0; i < n; i++)
            if (!Overlaps[i].usedByEffector) return true;
        return false;
    }
}

/// <summary>프로젝트 레이어 (PrototypeSceneBuilder와 같은 번호).</summary>
public static class Layers
{
    public const int Ground = 6, Player = 7, Enemy = 8;
    public static readonly LayerMask GroundMask = 1 << Ground;
    public static readonly LayerMask PlayerMask = 1 << Player;
    public static readonly LayerMask EnemyMask = 1 << Enemy;
}
