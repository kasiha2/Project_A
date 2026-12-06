using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 근접 공격 예고 표시: 적 앞(주인공 쪽)에 중괄호 '{' 모양이 생긴다.
/// - 예고(Wind): 회색에서 점점 빨갛게 물들며, 공격이 임박할수록 위아래로 크게 요동친다.
/// - 패링 타이밍(Cue): 잠깐 노랗게 번쩍이고 사라진다. 이 순간 우클릭을 누르기 시작하면 패링이 된다
///   (실제 판정은 사람이 보고 누르는 시간만큼 뒤에 들어간다: EnemyData.strikeDelay).
/// - 끊기면(Hide) 바로 사라진다.
/// 적이 뭉쳐 있으면 그 무리에서 가장 먼저 공격하는 적의 괄호만 보인다 (나머지는 패링 충격파에 함께 끊긴다).
/// 스프라이트가 들어와도 같은 표시를 그대로 쓴다. 수치는 초안.
/// </summary>
public class AttackBrace : MonoBehaviour
{
    public static Color IdleColor = new(0.62f, 0.62f, 0.64f, 0.9f);
    public static Color HotColor = new(1f, 0.12f, 0.08f, 1f);
    public static Color CueColor = new(1f, 0.92f, 0.25f, 1f);
    [Tooltip("다른 적의 괄호가 이 거리 안에 있고 더 먼저 공격하면 이 괄호는 숨긴다")]
    public static float ClusterRadius = 1.3f;

    static readonly List<AttackBrace> active = new();
    static int nextOrder;
    int order; // 같은 때 공격하면 먼저 생긴 괄호가 보인다

    Enemy self;
    Transform root;
    readonly List<SpriteRenderer> parts = new();
    float progress = -1f; // <0: 숨김
    float cueTimer, cueTime;
    int side = -1;

    /// <summary>예고 중이거나 패링 타이밍이다.</summary>
    public bool Showing => progress >= 0f || cueTimer > 0f;
    /// <summary>먼저 공격하는 순서 (패링 타이밍이 가장 앞).</summary>
    float Urgency => cueTimer > 0f ? 2f + cueTimer : progress;

    public static AttackBrace For(Enemy e)
    {
        if (!e) return null;
        if (!e.TryGetComponent(out AttackBrace b)) b = e.gameObject.AddComponent<AttackBrace>();
        return b;
    }

    void Awake()
    {
        self = GetComponent<Enemy>();
        order = nextOrder++;
        root = new GameObject("AttackBrace").transform;
        root.SetParent(transform, false);
        // '{' 모양: 위 끝 → 위 기둥 → 가운데 뾰족 → 아래 기둥 → 아래 끝 (뾰족한 쪽이 -x, 주인공 쪽)
        Vector2[] pts =
        {
            new(0.16f, 0.62f), new(0.06f, 0.52f), new(0.06f, 0.14f), new(-0.1f, 0f),
            new(0.06f, -0.14f), new(0.06f, -0.52f), new(0.16f, -0.62f),
        };
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vector2 a = pts[i], c = pts[i + 1];
            var sr = Effects.Quad(Vector2.zero, Vector2.one, IdleColor, 40);
            sr.name = "BraceStroke";
            var t = sr.transform;
            t.SetParent(root, false);
            t.localPosition = (a + c) * 0.5f;
            t.localScale = new Vector3((c - a).magnitude + 0.04f, 0.07f, 1f);
            t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(c.y - a.y, c.x - a.x) * Mathf.Rad2Deg);
            parts.Add(sr);
        }
        SetVisible(false);
    }

    void OnEnable() => active.Add(this);
    void OnDisable()
    {
        active.Remove(this);
        progress = -1f;
        cueTimer = 0f;
        SetVisible(false);
    }

    /// <summary>예고 진행 (0~1). 주인공 쪽(sideX)에 괄호를 그린다.</summary>
    public void Wind(float t, int sideX)
    {
        progress = Mathf.Clamp01(t);
        cueTimer = 0f;
        side = sideX;
    }

    /// <summary>패링 타이밍: 노랗게 번쩍이고 duration 뒤에 사라진다.</summary>
    public void Cue(float duration, int sideX)
    {
        progress = -1f;
        cueTime = cueTimer = Mathf.Max(0.05f, duration);
        side = sideX;
        Sfx.Play("brace", 0.5f, 1f, 0f); // 패링 타이밍 신호 (번쩍임과 함께)
    }

    public void Hide()
    {
        progress = -1f;
        cueTimer = 0f;
    }

    void LateUpdate()
    {
        if (cueTimer > 0f) cueTimer -= Time.deltaTime;
        bool show = Showing && self && self.Alive && !IsOutshone();
        SetVisible(show);
        if (!show) return;

        Bounds b = self.Col.bounds;
        float h = b.size.y * 0.75f;
        Color c;
        float shake = 0f, scale = 1f;
        if (cueTimer > 0f)
        {
            // 패링 타이밍: 노랗게 크게 번쩍였다가 줄어들며 사라진다
            float k = cueTimer / cueTime;
            c = Color.Lerp(new Color(CueColor.r, CueColor.g, CueColor.b, 0f), CueColor, Mathf.Clamp01(k * 1.5f));
            scale = 1f + 0.35f * k;
        }
        else
        {
            float p = progress;
            c = Color.Lerp(IdleColor, HotColor, p * p);
            // 임박할수록 위아래로 크게, 빠르게 요동친다
            shake = Mathf.Sin(Time.time * Mathf.Lerp(18f, 55f, p)) * 0.09f * p * p;
        }
        foreach (var sr in parts) sr.color = c;
        root.position = new Vector3(b.center.x + side * (b.extents.x + 0.3f), b.center.y + shake, 0f);
        // 뾰족한 쪽이 주인공을 향한다: 오른쪽이면 '}'
        root.localScale = new Vector3(-side * h * scale / Mathf.Abs(transform.lossyScale.x), h * scale / Mathf.Abs(transform.lossyScale.y), 1f);
    }

    /// <summary>뭉친 적 가운데 더 먼저 공격하는 적이 가까이 있으면 이 괄호는 숨긴다.</summary>
    bool IsOutshone()
    {
        float me = Urgency;
        Vector2 pos = transform.position;
        foreach (var o in active)
        {
            if (o == this || !o.Showing || !o.self || !o.self.Alive) continue;
            if (((Vector2)o.transform.position - pos).sqrMagnitude > ClusterRadius * ClusterRadius) continue;
            float u = o.Urgency;
            if (u > me || (Mathf.Approximately(u, me) && o.order < order)) return true;
        }
        return false;
    }

    void SetVisible(bool on)
    {
        foreach (var sr in parts) if (sr && sr.enabled != on) sr.enabled = on;
    }
}
