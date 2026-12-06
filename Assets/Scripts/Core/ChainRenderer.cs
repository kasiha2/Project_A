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
    Sprite linkSprite; // 있으면 도형 대신 사슬 고리 그림 (주인공 도끼 사슬)

    /// <summary>고리를 그림으로 (원래 크기로 그리고, 번갈아 눕힌 고리는 납작하게).</summary>
    public void SetLinkSprite(Sprite s, Color? tint = null)
    {
        linkSprite = s;
        linkTint = tint ?? Color.white;
        foreach (var l in links) if (l) { l.sprite = s; l.color = linkTint; }
    }

    Color linkTint = Color.white;
    Color? outline;

    /// <summary>어두운 배경에서 보이게 고리마다 밝은 테두리 (그림 고리일 때만, PropArt.Outline).</summary>
    public void SetOutline(Color c)
    {
        outline = c;
        foreach (var l in links) if (l) PropArt.Outline(l, c);
    }

    public ChainRenderer(string name, Color color, Vector2 linkSize, float spacing, int order)
    {
        root = new GameObject(name).transform;
        this.color = color;
        this.linkSize = linkSize;
        this.spacing = spacing;
        this.order = order;
    }

    public Transform Root => root;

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
        if (linkSprite) { wide = Vector3.one; narrow = new Vector3(0.85f, 0.55f, 1f); }
        for (int i = 0; i < count; i++)
        {
            int idx = used++;
            while (links.Count <= idx)
            {
                var sr = Effects.Quad(Vector2.zero, linkSize, color, order);
                sr.name = "Link";
                if (linkSprite) { sr.sprite = linkSprite; sr.color = linkTint; if (outline.HasValue) PropArt.Outline(sr, outline.Value); }
                sr.transform.SetParent(root, true);
                links.Add(sr);
            }
            var link = links[idx];
            link.transform.SetPositionAndRotation(a + d * ((i + 0.5f) / count), rot);
            link.transform.localScale = idx % 2 == 0 ? wide : narrow; // 고리를 번갈아 눕혀서 사슬처럼 보이게
            if (!link.gameObject.activeSelf) link.gameObject.SetActive(true);
        }
    }

    /// <summary>이번에 쓰지 않은 고리를 끈다. 오브젝트째 꺼야 고리에 붙은 테두리(PropArt.Outline)도 함께 사라진다.</summary>
    public void End()
    {
        for (int i = used; i < prevUsed && i < links.Count; i++) links[i].gameObject.SetActive(false);
    }

    public void Destroy()
    {
        if (root) Object.Destroy(root.gameObject);
    }
}
