using UnityEngine;

/// <summary>
/// 월드 공간 글자 (적 대사 말풍선, 봉인 연출). 한글을 쓰려고 OS 글꼴(맑은 고딕)을 동적으로 불러온다.
/// Say: 잠깐 떠올랐다 사라지는 대사. 따라갈 대상(follow)이 있으면 그 머리 위에 붙어 다닌다.
/// </summary>
public class WorldText : MonoBehaviour
{
    static Font font;
    static Font Font
    {
        get
        {
            if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 64);
            return font;
        }
    }

    TextMesh mesh;
    MeshRenderer meshRenderer;
    Transform follow;
    Vector3 offset;
    float life, t;
    Color color;

    /// <summary>대사 한 줄. follow가 사라지면 함께 사라진다.</summary>
    public static WorldText Say(string text, Vector2 position, Color color, float life = 1.6f, float size = 0.28f, Transform follow = null, Vector2 offset = default)
    {
        var go = new GameObject("WorldText");
        var w = go.AddComponent<WorldText>();
        w.mesh = go.AddComponent<TextMesh>();
        w.mesh.font = Font;
        w.mesh.fontSize = 64;
        w.mesh.characterSize = size * 0.15f;
        w.mesh.anchor = TextAnchor.LowerCenter;
        w.mesh.alignment = TextAlignment.Center;
        w.mesh.text = text;
        w.mesh.color = color;
        w.meshRenderer = go.GetComponent<MeshRenderer>();
        w.meshRenderer.sharedMaterial = Font.material;
        w.meshRenderer.sortingOrder = 120;
        w.follow = follow;
        w.hadFollow = follow;
        w.offset = offset;
        w.life = life;
        w.color = color;
        go.transform.position = follow ? follow.position + (Vector3)offset : (Vector3)position;
        return w;
    }

    void LateUpdate()
    {
        t += Time.deltaTime;
        if (follow) transform.position = follow.position + offset + Vector3.up * (0.15f * Mathf.Min(1f, t * 4f));
        else if (t > 0f) transform.position += Vector3.up * (0.3f * Time.deltaTime);
        float fade = Mathf.Clamp01((life - t) / 0.3f);
        mesh.color = new Color(color.r, color.g, color.b, color.a * fade);
        if (t >= life || (hadFollow && !follow)) Destroy(gameObject);
    }

    bool hadFollow;
}
