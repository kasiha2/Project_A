using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 사슬 그리기 (도끼 사슬, 족쇄, 봉인 사슬 공용). 고리를 번갈아 눕혀 늘어놓고, 매 프레임 쓰지 않은 고리만 끈다.
/// 사용: Begin() → Segment(a, b) 여러 번 → End().
/// </summary>
public class ChainRenderer
{
    readonly Transform root;
    readonly List<SpriteRenderer> links = new();
    readonly Vector2 linkSize;
    readonly float spacing;
    readonly int order;
    Color color;
    int used, prevUsed;

    public ChainRenderer(string name, Color color, Vector2 linkSize, float spacing, int order)
    {
        root = new GameObject(name).transform;
        this.color = color;
        this.linkSize = linkSize;
        this.spacing = spacing;
        this.order = order;
    }

    public Transform Root => root;

    public void SetColor(Color c)
    {
        color = c;
        foreach (var l in links) if (l) l.color = c;
    }

    public void Begin()
    {
        prevUsed = used;
        used = 0;
    }

    public void Segment(Vector2 a, Vector2 b)
    {
        if (!root) return;
        Vector2 d = b - a;
        int count = Mathf.FloorToInt(d.magnitude / spacing);
        if (count <= 0) return;
        var rot = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        Vector3 wide = new(linkSize.x, linkSize.y, 1f), narrow = new(linkSize.x * 0.8f, linkSize.y * 0.45f, 1f);
        for (int i = 0; i < count; i++)
        {
            int idx = used++;
            while (links.Count <= idx)
            {
                var sr = Effects.Quad(Vector2.zero, linkSize, color, order);
                sr.name = "Link";
                sr.transform.SetParent(root, true);
                links.Add(sr);
            }
            var link = links[idx];
            link.transform.SetPositionAndRotation(a + d * ((i + 0.5f) / count), rot);
            link.transform.localScale = idx % 2 == 0 ? wide : narrow; // 고리를 번갈아 눕혀서 사슬처럼 보이게
            link.enabled = true;
        }
    }

    public void End()
    {
        for (int i = used; i < prevUsed && i < links.Count; i++) links[i].enabled = false;
    }

    public void Destroy()
    {
        if (root) Object.Destroy(root.gameObject);
    }
}
