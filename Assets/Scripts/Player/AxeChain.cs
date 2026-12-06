using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 손과 도끼를 잇는 사슬 경로: 지형 모서리에 걸리면 그 모서리가 관절로 고정되고, 관절과 도끼 사이는 다시 직선이다.
/// 플레이어 쪽 / 도끼 쪽 모두 감기고, 다시 곧게 보이면 풀린다. 적과 NPC에는 걸리지 않는다.
/// 관절은 플레이어 쪽 → 도끼 쪽 순서.
/// </summary>
public class AxeChain
{
    readonly List<Vector2> joints = new();
    readonly List<Collider2D> jointColliders = new();
    readonly LayerMask groundMask;

    public AxeChain(LayerMask groundMask) => this.groundMask = groundMask;

    /// <summary>
    /// 관절 상한 (2026-12-01): 두 지형이 맞붙은 이음매(망루가 성벽 위에 얹힌 곳 등)에서 두 모서리를 번갈아 끝없이 추가해
    /// 관절이 수천 개로 불어났고, 회수할 때 그 관절을 하나씩 되밟느라 도끼가 한참 멈춰 있었다.
    /// </summary>
    const int MaxJoints = 6;

    /// <summary>새 관절로 쓸 수 있는 모서리인가: 이미 있는 관절이 아니고, 다른 지형 속에 들어가 있지 않고, 상한 안.</summary>
    bool CanAdd(Vector2 corner)
    {
        if (joints.Count >= MaxJoints) return false;
        foreach (var j in joints) if ((j - corner).sqrMagnitude < 0.01f) return false;
        return !Phys.PointInSolid(corner, groundMask);
    }

    public IReadOnlyList<Vector2> Joints => joints;
    public int Count => joints.Count;
    public Collider2D ColliderAt(int i) => jointColliders[i];
    public Vector2 Last => joints[^1];

    /// <summary>손 → 관절들 → 도끼 경로 길이.</summary>
    public float PathLength(Vector2 hand, Vector2 axe)
    {
        float len = 0f;
        Vector2 prev = hand;
        foreach (var j in joints) { len += Vector2.Distance(prev, j); prev = j; }
        return len + Vector2.Distance(prev, axe);
    }

    public void Clear()
    {
        joints.Clear();
        jointColliders.Clear();
    }

    public void RemoveLast()
    {
        joints.RemoveAt(joints.Count - 1);
        jointColliders.RemoveAt(jointColliders.Count - 1);
    }

    /// <summary>
    /// 플레이어가 관절(at)에 도착했다: 첫 관절이 그 관절이면 지운다.
    /// 돌진하는 동안 사슬이 곧게 펴져 그 관절이 이미 풀렸으면 아무것도 지우지 않는다
    /// (다음 관절을 잘못 지우면 사슬이 다시 감기며 엉뚱한 자리에 관절이 생긴다).
    /// </summary>
    public void ConsumeAt(Vector2 at)
    {
        if (joints.Count == 0 || (joints[0] - at).sqrMagnitude > 0.04f) return;
        joints.RemoveAt(0);
        jointColliders.RemoveAt(0);
    }

    /// <summary>사슬이 지형 모서리에 걸리면 관절 추가, 다시 곧게 보이면 관절 제거 (플레이어 쪽 / 도끼 쪽 모두).</summary>
    public void Update(Vector2 hand, Vector2 axePos)
    {
        // 도끼가 박힌 벽도 무시하지 않는다: 사슬이 그 벽의 모서리를 감고 넘어온 뒤 같은 벽에 박히면 그 모서리 관절은 유지되어야 한다.
        // (도끼 위치는 벽 표면에서 반지름만큼 떨어져 있어 박힌 자리에 걸리지 않는다)
        // 손이 지형 속에 들어가 있으면(관절에 도착한 직후 등) 손에서 쏜 직선은 그 지형을 못 본다.
        // 그 상태로 판정하면 감긴 관절이 풀렸다가 엉뚱한 자리에 다시 생기므로, 손을 쓰는 판정은 이번 프레임 건너뛴다.
        bool handInside = Phys.PointInSolid(hand, groundMask);

        // 도끼 쪽 풀기: 바로 앞 관절을 건너뛰어도 곧게 보이면 그 관절은 필요 없다
        for (int guard = 0; guard < 4 && joints.Count > 0; guard++)
        {
            if (handInside && joints.Count < 2) break;
            Vector2 prev = joints.Count >= 2 ? joints[^2] : hand;
            if (LineBlocked(prev, axePos).collider) break;
            RemoveLast();
        }
        if (handInside) return;
        // 플레이어 쪽 풀기
        for (int guard = 0; guard < 4 && joints.Count > 0; guard++)
        {
            Vector2 next = joints.Count >= 2 ? joints[1] : axePos;
            if (LineBlocked(hand, next).collider) break;
            joints.RemoveAt(0);
            jointColliders.RemoveAt(0);
        }
        // 도끼 쪽 감기: 마지막 관절(또는 손) → 도끼가 막히면 모서리에 관절
        for (int guard = 0; guard < 4; guard++)
        {
            Vector2 from = joints.Count > 0 ? joints[^1] : hand;
            var hit = LineBlocked(from, axePos);
            if (!hit.collider) break;
            if (!PickCorner(hit.collider, hit.point, from, out Vector2 corner)) break;
            joints.Add(corner);
            jointColliders.Add(hit.collider);
        }
        // 플레이어 쪽 감기: 손 → 첫 관절(또는 도끼)이 막히면 모서리에 관절
        for (int guard = 0; guard < 4; guard++)
        {
            Vector2 to = joints.Count > 0 ? joints[0] : axePos;
            var hit = LineBlocked(hand, to);
            if (!hit.collider) break;
            if (!PickCorner(hit.collider, hit.point, hand, out Vector2 corner)) break;
            joints.Insert(0, corner);
            jointColliders.Insert(0, hit.collider);
        }
    }

    /// <summary>a→b 직선이 지형에 막히는 첫 지점. 막히지 않으면 collider가 null.</summary>
    RaycastHit2D LineBlocked(Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        float len = d.magnitude;
        if (len < 0.05f) return default;
        int n = Phys.Raycast(a, d / len, len - 0.02f, groundMask);
        RaycastHit2D best = default;
        float bestD = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            var h = Phys.Hits[i];
            if (h.collider.usedByEffector) continue;
            if (h.distance <= 0.001f) continue; // 시작점이 콜라이더 안/위 (박힌 자리 등)
            if (h.distance < bestD) { bestD = h.distance; best = h; }
        }
        return best;
    }

    readonly Vector2[] corners = new Vector2[4];

    /// <summary>
    /// 관절로 쓸 모서리: 부딪힌 지점에서 가까운 모서리부터 (바깥쪽으로 살짝 띄운다).
    /// 가장 가까운 모서리가 다른 지형 속이면(땅 위에 선 벽의 아래 모서리 등) 그다음 모서리를 쓴다.
    /// 그때는 사슬 앞쪽 끝(anchor)에서 그 모서리가 보여야 한다. 쓸 모서리가 없으면 false (사슬이 그대로 지형을 지난다).
    /// </summary>
    bool PickCorner(Collider2D c, Vector2 point, Vector2 anchor, out Vector2 corner)
    {
        corner = default;
        if (joints.Count >= MaxJoints) return false;
        Bounds b = c.bounds;
        for (int i = 0; i < 4; i++)
        {
            Vector2 k = new(i < 2 ? b.min.x : b.max.x, (i & 1) == 0 ? b.min.y : b.max.y);
            Vector2 outward = new(Mathf.Sign(k.x - b.center.x), Mathf.Sign(k.y - b.center.y));
            corners[i] = k + outward * 0.06f;
        }
        // 가까운 순서로 정렬 (4개라 삽입 정렬)
        for (int i = 1; i < 4; i++)
            for (int j = i; j > 0 && (corners[j] - point).sqrMagnitude < (corners[j - 1] - point).sqrMagnitude; j--)
                (corners[j], corners[j - 1]) = (corners[j - 1], corners[j]);
        for (int i = 0; i < 4; i++)
        {
            if (!CanAdd(corners[i])) continue;
            if (i > 0 && LineBlocked(anchor, corners[i]).collider) continue;
            corner = corners[i];
            return true;
        }
        return false;
    }
}
