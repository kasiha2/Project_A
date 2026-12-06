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
    ChainRenderer chain;
    readonly List<SpriteRenderer> marks = new();
    int marksUsed;

    void Awake()
    {
        axe = GetComponent<Axe>();
        chain = new ChainRenderer("Chain", linkColor, linkSize, linkSpacing, 7);
        // 사슬 그림이 있으면 고리 하나를 잘라 쓴다 (사슬 띠 그림의 가운데 고리)
        var set = HeroSprites.Load();
        if (set && set.chain)
        {
            var rc = set.chain.rect;
            float w = Mathf.Round(rc.width / 6f);
            var link = Sprite.Create(set.chain.texture, new Rect(rc.x + Mathf.Round((rc.width - w) * 0.5f), rc.y, w, rc.height),
                                     new Vector2(0.5f, 0.5f), set.chain.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            link.name = "ChainLink";
            chain.SetLinkSprite(link);
        }
    }

    void OnDestroy() => chain?.Destroy();

    /// <summary>LateUpdate에서 Axe가 부른다.</summary>
    public void Draw()
    {
        int prevMarks = marksUsed;
        marksUsed = 0;
        chain.Begin();
        if (axe.State != AxeState.Held)
        {
            var joints = axe.Joints;
            Vector2 prev = axe.owner.hand.position;
            for (int s = 0; s <= joints.Count; s++)
            {
                Vector2 next = s < joints.Count ? joints[s] : (Vector2)axe.transform.position;
                chain.Segment(prev, next);
                if (s < joints.Count)
                {
                    var m = Mark(marksUsed++);
                    m.transform.position = next;
                    m.enabled = true;
                }
                prev = next;
            }
        }
        chain.End();
        for (int i = marksUsed; i < prevMarks; i++) marks[i].enabled = false;
    }

    SpriteRenderer Mark(int i)
    {
        while (marks.Count <= i)
        {
            var sr = Effects.Quad(Vector2.zero, new Vector2(0.2f, 0.2f), jointColor, 8);
            sr.name = "Joint";
            sr.transform.SetParent(chain.Root, true);
            marks.Add(sr);
        }
        return marks[i];
    }
}
