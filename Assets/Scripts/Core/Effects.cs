using UnityEngine;

/// <summary>
/// 프로토타입용 임시 이펙트. 스프라이트 없이 사각형만으로 타격 범위, 파편, 충격파를 보여 준다.
/// </summary>
public static class Effects
{
    static Sprite square;

    public static Sprite Square
    {
        get
        {
            if (!square)
            {
                var tex = Texture2D.whiteTexture;
                square = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
            }
            return square;
        }
    }

    public static SpriteRenderer Quad(Vector2 pos, Vector2 size, Color color, int order = 10)
    {
        var go = new GameObject("FX");
        go.transform.position = pos;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Square;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    /// <summary>공격 판정 범위를 잠깐 보여 준다.</summary>
    public static void Flash(Vector2 pos, Vector2 size, Color color, float life, float angle = 0f)
    {
        var sr = Quad(pos, size, color);
        sr.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        sr.gameObject.AddComponent<FadeOut>().Init(life);
    }

    /// <summary>바닥을 따라 퍼지는 충격파.</summary>
    public static void Ring(Vector2 pos, float radius, Color color)
    {
        var sr = Quad(pos + Vector2.up * 0.1f, new Vector2(0.3f, 0.25f), color);
        sr.gameObject.AddComponent<FadeOut>().Init(0.25f, new Vector3(radius * 2f, 0.12f, 1f));
    }

    public static void Debris(Bounds bounds, Color color, int count, Vector2 bias = default, float spread = 1f)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 p = new(Random.Range(bounds.min.x, bounds.max.x), Random.Range(bounds.min.y, bounds.max.y));
            float s = Random.Range(0.15f, 0.4f);
            var sr = Quad(p, new Vector2(s, s), color, 8);
            var rb = sr.gameObject.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3f;
            rb.linearVelocity = bias + new Vector2(Random.Range(-5f, 5f), Random.Range(3f, 9f)) * spread;
            rb.angularVelocity = Random.Range(-720f, 720f);
            sr.gameObject.AddComponent<FadeOut>().Init(1.2f);
        }
    }
}

public class FadeOut : MonoBehaviour
{
    float life, t;
    SpriteRenderer sr;
    Color startColor;
    Vector3 startScale, endScale;
    bool scale;

    public void Init(float lifeTime, Vector3? targetScale = null)
    {
        life = Mathf.Max(0.01f, lifeTime);
        sr = GetComponent<SpriteRenderer>();
        startColor = sr.color;
        startScale = transform.localScale;
        scale = targetScale.HasValue;
        if (scale) endScale = targetScale.Value;
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = t / life;
        if (sr) sr.color = new Color(startColor.r, startColor.g, startColor.b, startColor.a * (1f - k));
        if (scale) transform.localScale = Vector3.Lerp(startScale, endScale, Mathf.Sqrt(Mathf.Clamp01(k)));
        if (k >= 1f) Destroy(gameObject);
    }
}
