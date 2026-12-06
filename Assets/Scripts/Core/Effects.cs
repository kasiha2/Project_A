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

    /// <summary>공격 판정 상자를 보여 줄지 (개발용). 끄면 Hitbox는 아무것도 그리지 않는다.</summary>
    public static bool ShowHitboxes = false;

    /// <summary>공격 판정 범위 (개발용 표시, ShowHitboxes일 때만).</summary>
    public static void Hitbox(Vector2 pos, Vector2 size, Color color, float life, float angle = 0f)
    {
        if (ShowHitboxes) Flash(pos, size, color, life, angle);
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

    /// <summary>
    /// 파편. 桜井 #222: 같은 모양이 반복되면 가짜 같으므로 크기와 비율을 제각각으로 하고, 어두운 조각을 섞는다.
    /// </summary>
    public static void Debris(Bounds bounds, Color color, int count, Vector2 bias = default, float spread = 1f)
    {
        Color dark = new(color.r * 0.45f, color.g * 0.45f, color.b * 0.45f, color.a);
        for (int i = 0; i < count; i++)
        {
            Vector2 p = new(Random.Range(bounds.min.x, bounds.max.x), Random.Range(bounds.min.y, bounds.max.y));
            float s = Random.Range(0.12f, 0.42f);
            Vector2 size = new(s, s * Random.Range(0.35f, 1.3f));
            FxPiece.Spawn(p, size, i % 4 == 3 ? dark : color, 8, Random.Range(0f, 90f)).Fade(Random.Range(0.9f, 1.4f))
                .Throw(bias + new Vector2(Random.Range(-5f, 5f), Random.Range(3f, 9f)) * spread, Random.Range(-720f, 720f));
        }
    }

    static readonly Color MarkDark = new(0.12f, 0.06f, 0.04f, 0.95f);

    /// <summary>
    /// 히트 마크 (桜井 #130): 겹친 자리에서, 밝은 별 + 어두운 테두리(밝은 배경에서도 보이게) + 공격 방향으로 튀는 불티.
    /// 히트스톱 중에도 움직이도록 실제 시간으로 돌고, 빨리 사라진다. power는 데미지 정도(1~3).
    /// </summary>
    public static void HitMark(Vector2 point, Vector2 dir, float power = 1f, Color? tint = null)
    {
        Color core = tint ?? new Color(1f, 0.93f, 0.7f, 1f);
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        dir.Normalize();
        float len = 0.7f + 0.25f * Mathf.Min(power, 4f);
        float life = 0.09f + 0.015f * Mathf.Min(power, 4f);
        Vector2 c = point + dir * 0.12f; // 맞은 방향으로 조금 밀어 낸 자리
        float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + Random.Range(-12f, 12f);
        for (int i = 0; i < 4; i++)
        {
            float a = baseAngle + i * 45f;
            float l = i % 2 == 0 ? len : len * 0.6f; // 길고 짧은 가시를 번갈아 (메리하리)
            FxPiece.Spawn(c, new Vector2(l * 0.5f, 0.2f), MarkDark, 13, a).Unscaled().Fade(life, new Vector3(l * 1.15f, 0.06f, 1f));
            FxPiece.Spawn(c, new Vector2(l * 0.45f, 0.12f), core, 14, a).Unscaled().Fade(life, new Vector3(l, 0.03f, 1f));
        }
        // 불티: 공격이 나간 쪽으로 부채꼴
        int sparks = 3 + Mathf.RoundToInt(Mathf.Min(power, 4f));
        for (int i = 0; i < sparks; i++)
        {
            float a = Mathf.Atan2(dir.y, dir.x) + Random.Range(-0.75f, 0.75f);
            Vector2 d = new(Mathf.Cos(a), Mathf.Sin(a));
            float dist = Random.Range(0.6f, 1.2f) * (0.8f + 0.2f * power);
            FxPiece.Spawn(c, new Vector2(0.22f, 0.06f), core, 14, a * Mathf.Rad2Deg).Unscaled()
                .Fade(life * 1.6f).MoveTo(c + d * dist);
        }
    }

    /// <summary>
    /// 도끼 풍절음 자국 (桜井 #177): 어깨를 축으로 공격 방향 앞을 감싸는 초승달. 가운데가 두껍고 끝이 가늘다.
    /// 어두운 바깥선을 깔아 밝은 배경에서도 보이게 하고, 히트스톱 중에도 눈에 남도록 실제 시간으로 사라진다.
    /// </summary>
    public static void Slash(Vector2 pivot, Vector2 dir, float radius, float arcDeg, float thickness, Color color, float life = 0.12f)
    {
        const int Segments = 9;
        float mid = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        float step = arcDeg / (Segments - 1);
        float segLen = 2f * Mathf.PI * radius * (step / 360f) * 1.25f;
        Color edge = new(color.r * 0.3f, color.g * 0.25f, color.b * 0.2f, Mathf.Min(1f, color.a + 0.2f));
        for (int i = 0; i < Segments; i++)
        {
            float t = i / (Segments - 1f);
            float a = mid + arcDeg * 0.5f - step * i; // 위에서 아래로
            float w = thickness * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.1f, 0.9f, t));
            float rad = a * Mathf.Deg2Rad;
            Vector2 n = new(Mathf.Cos(rad), Mathf.Sin(rad));
            Vector2 p = pivot + n * radius;
            FxPiece.Spawn(p + n * (w * 0.35f), new Vector2(segLen, w * 0.5f), edge, 11, a + 90f).Unscaled().Fade(life * 0.8f);
            FxPiece.Spawn(p, new Vector2(segLen, w), color, 12, a + 90f).Unscaled().Fade(life, new Vector3(segLen, w * 0.3f, 1f));
        }
    }

    /// <summary>검은 연기: 폭발의 마지막 단계 (桜井 #056 섬광 → 폭염 → 흑연 → 수렴). 천천히 떠오르며 커지다 옅어진다.</summary>
    public static void Smoke(Vector2 center, float size, int count = 4)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 p = center + Random.insideUnitCircle * size * 0.4f;
            float s = size * Random.Range(0.35f, 0.6f);
            float g = Random.Range(0.12f, 0.2f);
            FxPiece.Spawn(p, new Vector2(s, s), new Color(g, g, g * 1.05f, 0.75f), 7, Random.Range(0f, 90f))
                .Fade(Random.Range(0.45f, 0.65f), new Vector3(s * 1.8f, s * 1.8f, 1f))
                .MoveTo(p + new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(0.6f, 1.2f)));
        }
    }

    /// <summary>
    /// 연기 덩어리 그림 (21): 연막, 실명. 그림이 없으면 어두운 파편. 천천히 떠오르며 커지다 옅어진다.
    /// </summary>
    public static void SmokePuffs(Vector2 at, int count, float spread = 1.2f)
    {
        var big = PropArt.Get("fx_smoke");
        var small = PropArt.Get("fx_smoke_small");
        if (!big)
        {
            Debris(new Bounds(at, new Vector3(1.5f, 1.2f, 0f)), new Color(0.15f, 0.15f, 0.17f, 0.8f), count, Vector2.up * 2f, 0.6f);
            return;
        }
        for (int i = 0; i < count; i++)
        {
            bool b = i % 3 == 0;
            Vector2 p = at + Random.insideUnitCircle * spread;
            float s = Random.Range(0.7f, 1.1f) * (b ? 1f : 1.4f);
            FxPiece.Spawn(p, new Vector2(s, s), new Color(0.85f, 0.85f, 0.9f, 0.9f), 13, Random.Range(-20f, 20f)).Art(b ? big : small)
                .Fade(Random.Range(0.9f, 1.5f), new Vector3(s * 1.6f, s * 1.6f, 1f))
                .MoveTo(p + new Vector2(Random.Range(-0.8f, 0.8f), Random.Range(0.6f, 1.6f)));
        }
    }

    /// <summary>무거운 착지의 흙먼지: 발밑에서 양옆으로 낮게 깔리며 퍼진다. strength 0~1.</summary>
    public static void Dust(Vector2 feet, float strength, Color color)
    {
        int n = 2 + Mathf.RoundToInt(4f * strength);
        for (int i = 0; i < n; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            float s = Random.Range(0.18f, 0.32f) * (0.7f + 0.6f * strength);
            Vector2 p = feet + new Vector2(side * Random.Range(0.1f, 0.4f), 0.08f);
            FxPiece.Spawn(p, new Vector2(s, s * 0.7f), color, 9, Random.Range(0f, 90f))
                .Fade(Random.Range(0.25f, 0.4f), new Vector3(s * 1.6f, s, 1f))
                .MoveTo(p + new Vector2(side * Random.Range(0.6f, 1.4f) * (0.6f + strength), Random.Range(0.05f, 0.3f)));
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
    bool scaling, moving, unscaled;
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
        p.sr.sprite = Effects.Square; // 그림을 쓴 조각이 풀로 돌아왔을 수 있다
        tr.SetPositionAndRotation(pos, Quaternion.Euler(0f, 0f, angle));
        tr.localScale = new Vector3(size.x, size.y, 1f);
        p.sr.color = color;
        p.sr.sortingOrder = order;
        p.startColor = color;
        p.startScale = tr.localScale;
        p.life = 0.2f;
        p.t = 0f;
        p.scaling = p.moving = p.unscaled = false;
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

    /// <summary>사각형 대신 그림 (크기는 Spawn의 size가 그림 배율이 된다).</summary>
    public FxPiece Art(Sprite s)
    {
        if (s) sr.sprite = s;
        return this;
    }

    /// <summary>히트스톱(timeScale 0) 중에도 움직인다. 히트 마크처럼 멈춘 순간에 보여야 하는 것에 쓴다.</summary>
    public FxPiece Unscaled()
    {
        unscaled = true;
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
        t += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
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
