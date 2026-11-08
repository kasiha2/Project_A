using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 임시 도형 이펙트(섬광, 충격파, 파편). 짧게 살다 사라지는 조각은 풀(FxPiece)에 모아 다시 쓴다.
/// Quad는 오래 쓰는 도형(조준선, 사슬 고리, 투사체)용이라 풀을 쓰지 않는다.
/// </summary>
public static class Effects
{
    static Sprite square;
    public static Sprite Square
    {
        get
        {
            if (square) return square;
            var tex = Texture2D.whiteTexture;
            square = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
            return square;
        }
    }

    /// <summary>오래 쓰는 사각형 (풀 미사용).</summary>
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

    /// <summary>공격 판정 범위 등을 잠깐 보여 준다.</summary>
    public static void Flash(Vector2 pos, Vector2 size, Color color, float life, float angle = 0f)
    {
        FxPiece.Spawn(pos, size, color, 10, angle).Fade(life);
    }

    /// <summary>바닥을 따라 퍼지는 충격파.</summary>
    public static void Ring(Vector2 pos, float radius, Color color)
    {
        FxPiece.Spawn(pos + Vector2.up * 0.1f, new Vector2(0.3f, 0.25f), color, 10).Fade(0.25f, new Vector3(radius * 2f, 0.12f, 1f));
    }

    /// <summary>한 점에서 원형으로 퍼지는 충격파 (패링). 작은 조각들이 바깥으로 퍼지며 원을 그린다.</summary>
    public static void CircleWave(Vector2 center, float radius, Color color, float life = 0.25f, int segments = 28)
    {
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            Vector2 dir = new(Mathf.Cos(a), Mathf.Sin(a));
            FxPiece.Spawn(center + dir * 0.3f, new Vector2(0.5f, 0.12f), color, 12, a * Mathf.Rad2Deg + 90f)
                .Fade(life).MoveTo(center + dir * radius);
        }
    }

    public static void Debris(Bounds bounds, Color color, int count, Vector2 bias = default, float spread = 1f)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 p = new(Random.Range(bounds.min.x, bounds.max.x), Random.Range(bounds.min.y, bounds.max.y));
            float s = Random.Range(0.15f, 0.4f);
            FxPiece.Spawn(p, new Vector2(s, s), color, 8).Fade(1.2f)
                .Throw(bias + new Vector2(Random.Range(-5f, 5f), Random.Range(3f, 9f)) * spread, Random.Range(-720f, 720f));
        }
    }
}

/// <summary>
/// 풀로 재사용하는 이펙트 조각: 사라지기(Fade), 크기 바꾸기, 퍼져 나가기(MoveTo), 날아가기(Throw, 물리).
/// 수명이 끝나면 꺼져서 풀로 돌아간다. 씬이 바뀌어 파괴된 조각은 풀에서 버린다.
/// </summary>
public class FxPiece : MonoBehaviour
{
    static readonly Stack<FxPiece> pool = new();

    SpriteRenderer sr;
    Rigidbody2D rb;
    float life, t;
    Color startColor;
    Vector3 startScale, endScale;
    bool scaling, moving;
    Vector2 from, to;

    public static FxPiece Spawn(Vector2 pos, Vector2 size, Color color, int order, float angle = 0f)
    {
        FxPiece p = null;
        while (pool.Count > 0 && !p) p = pool.Pop();
        if (!p)
        {
            var go = new GameObject("FX");
            p = go.AddComponent<FxPiece>();
            p.sr = go.AddComponent<SpriteRenderer>();
            p.sr.sprite = Effects.Square;
        }
        var tr = p.transform;
        tr.SetPositionAndRotation(pos, Quaternion.Euler(0f, 0f, angle));
        tr.localScale = new Vector3(size.x, size.y, 1f);
        p.sr.color = color;
        p.sr.sortingOrder = order;
        p.startColor = color;
        p.startScale = tr.localScale;
        p.life = 0.2f;
        p.t = 0f;
        p.scaling = p.moving = false;
        if (p.rb) p.rb.simulated = false;
        p.gameObject.SetActive(true);
        return p;
    }

    public FxPiece Fade(float lifeTime, Vector3? targetScale = null)
    {
        life = Mathf.Max(0.01f, lifeTime);
        scaling = targetScale.HasValue;
        if (scaling) endScale = targetScale.Value;
        return this;
    }

    public FxPiece MoveTo(Vector2 target)
    {
        from = transform.position;
        to = target;
        moving = true;
        return this;
    }

    public FxPiece Throw(Vector2 velocity, float angularVelocity)
    {
        if (!rb)
        {
            rb = gameObject.AddComponent<Rigidbody2D>();
            rb.gravityScale = 3f;
        }
        rb.simulated = true;
        rb.linearVelocity = velocity;
        rb.angularVelocity = angularVelocity;
        return this;
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / life);
        sr.color = new Color(startColor.r, startColor.g, startColor.b, startColor.a * (1f - k));
        if (scaling) transform.localScale = Vector3.Lerp(startScale, endScale, Mathf.Sqrt(k));
        if (moving) transform.position = Vector2.Lerp(from, to, 1f - (1f - k) * (1f - k));
        if (k >= 1f)
        {
            if (rb) rb.simulated = false;
            gameObject.SetActive(false);
            pool.Push(this);
        }
    }
}
