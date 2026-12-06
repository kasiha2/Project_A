using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 소품 그림 (Resources/Props, Tools/sprite_pipeline.py props): 금화, 보따리, 투사체(화살, 약병, 연막탄, 작살), 돌판, 대검.
/// 그림은 1칸 = 32px 그대로 그린다. 그림이 없으면 예전처럼 색 사각형(Effects.Quad).
/// </summary>
public static class PropArt
{
    static readonly Dictionary<string, Sprite> cache = new();

    public static Sprite Get(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (!cache.TryGetValue(name, out var s))
        {
            s = Resources.Load<Sprite>("Props/" + name);
            cache[name] = s;
        }
        return s;
    }

    /// <summary>그림 크기(칸). 그림이 없으면 fallback.</summary>
    public static Vector2 Size(string name, Vector2 fallback)
    {
        var s = Get(name);
        return s ? (Vector2)s.bounds.size : fallback;
    }

    /// <summary>소품 하나를 놓는다. 그림이 있으면 그 그림(크기 1:1), 없으면 fallbackSize의 색 사각형.</summary>
    public static SpriteRenderer Spawn(string name, Vector2 pos, Vector2 fallbackSize, Color fallbackColor, int order)
    {
        var s = Get(name);
        if (!s) return Effects.Quad(pos, fallbackSize, fallbackColor, order);
        var go = new GameObject(name);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = order;
        return sr;
    }

    static Material unlit;
    /// <summary>조명을 받지 않는 스프라이트 재질 (어두운 동굴, 밤 배경에서도 원래 밝기). 없으면 null.</summary>
    public static Material Unlit => unlit ? unlit : unlit = Resources.Load<Material>("Materials/SpriteUnlit");

    static readonly Vector2[] OutlineDirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };

    /// <summary>
    /// 어두운 배경에서도 보이게 (2026-12-01 피드백: 화살, 사슬이 묻힌다): 조명을 받지 않게 하고,
    /// 같은 그림을 1픽셀씩 네 방향으로 밀어 밝은 색으로 뒤에 깔아 테두리를 두른다.
    /// </summary>
    public static void Outline(SpriteRenderer sr, Color outline)
    {
        if (!sr || !sr.sprite) return;
        if (Unlit) sr.sharedMaterial = Unlit;
        // 흰 실루엣 (Tools/sprite_pipeline.py silhouettes): 어두운 그림도 밝은 색 테두리가 된다
        var sil = Get(sr.sprite.name + "_sil");
        if (!sil) return;
        float px = 1f / sr.sprite.pixelsPerUnit;
        foreach (var d in OutlineDirs)
        {
            var go = new GameObject("Outline");
            go.transform.SetParent(sr.transform, false);
            go.transform.localPosition = d * px;
            var o = go.AddComponent<SpriteRenderer>();
            o.sprite = sil;
            o.color = outline;
            o.sortingOrder = sr.sortingOrder - 1;
            o.drawMode = sr.drawMode;
            if (sr.drawMode != SpriteDrawMode.Simple) o.size = sr.size;
            if (Unlit) o.sharedMaterial = Unlit;
        }
    }

    /// <summary>
    /// 이미 있는 사각형(크기를 localScale로 쓰는 Effects.Quad)을 그림으로 바꾼다.
    /// 그림이 있으면 true이고, 그 뒤로는 localScale을 그림 배율(1 = 원래 크기)로 써야 한다.
    /// </summary>
    public static bool Apply(SpriteRenderer sr, string name)
    {
        var s = Get(name);
        if (!s || !sr) return false;
        sr.sprite = s;
        sr.color = Color.white;
        sr.transform.localScale = Vector3.one;
        return true;
    }
}
