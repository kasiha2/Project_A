using System.Collections.Generic;
using UnityEngine;

/// <summary>사슬 그리기: 손 → 관절들 → 도끼를 따라 고리를 늘어놓고, 관절에 표시를 둔다. 고리와 표시는 재사용한다.</summary>
public class AxeChainView : MonoBehaviour
{
    public float linkSpacing = 0.28f;
    public Vector2 linkSize = new(0.18f, 0.1f);
    public Color linkColor = new(0.62f, 0.62f, 0.66f);
    public Color jointColor = new(0.85f, 0.75f, 0.45f);

    Axe axe;
    Transform root;
    readonly List<SpriteRenderer> links = new();
    readonly List<SpriteRenderer> marks = new();
    int linksUsed, marksUsed;

    void Awake()
    {
        axe = GetComponent<Axe>();
        root = new GameObject("Chain").transform;
    }

    void OnDestroy()
    {
        if (root) Destroy(root.gameObject);
    }

    /// <summary>LateUpdate에서 Axe가 부른다.</summary>
    public void Draw()
    {
        if (!root) return;
        int prevLinks = linksUsed, prevMarks = marksUsed;
        linksUsed = marksUsed = 0;
        if (axe.State != AxeState.Held)
        {
            var joints = axe.Joints;
            Vector2 prev = axe.owner.hand.position;
            for (int s = 0; s <= joints.Count; s++)
            {
                Vector2 next = s < joints.Count ? joints[s] : (Vector2)axe.transform.position;
                DrawSegment(prev, next);
                if (s < joints.Count)
                {
                    var m = Get(marks, marksUsed++, new Vector2(0.2f, 0.2f), jointColor, 8, "Joint");
                    m.transform.position = next;
                    m.enabled = true;
                }
                prev = next;
            }
        }
        // 이번에 쓰지 않은 고리만 끈다 (지난번에 켜져 있던 것까지)
        for (int i = linksUsed; i < prevLinks; i++) links[i].enabled = false;
        for (int i = marksUsed; i < prevMarks; i++) marks[i].enabled = false;
    }

    void DrawSegment(Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        int count = Mathf.FloorToInt(d.magnitude / linkSpacing);
        if (count <= 0) return;
        var rot = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        Vector3 wide = new(linkSize.x, linkSize.y, 1f), narrow = new(linkSize.x * 0.8f, linkSize.y * 0.45f, 1f);
        for (int i = 0; i < count; i++)
        {
            int idx = linksUsed++;
            var link = Get(links, idx, linkSize, linkColor, 7, "Link");
            var tr = link.transform;
            tr.SetPositionAndRotation(a + d * ((i + 0.5f) / count), rot);
            tr.localScale = idx % 2 == 0 ? wide : narrow; // 고리를 번갈아 눕혀서 사슬처럼 보이게
            link.enabled = true;
        }
    }

    SpriteRenderer Get(List<SpriteRenderer> list, int i, Vector2 size, Color color, int order, string name)
    {
        while (list.Count <= i)
        {
            var sr = Effects.Quad(Vector2.zero, size, color, order);
            sr.name = name;
            sr.transform.SetParent(root, true);
            list.Add(sr);
        }
        return list[i];
    }
}
