using UnityEngine;

/// <summary>
/// 봉인 의식 (기사단장 2페이즈): 성기사들(channelers)이 바닥의 봉인진을 유지한다.
/// 주인공이 봉인진 위(x0~x1, 바닥 floorY)에 interval초 머무를 때마다 디버프가 하나씩 붙는다 (payloads를 차례로).
/// 봉인진이 밝아질수록 다음 디버프가 가깝다. 성기사를 모두 쓰러뜨리면 봉인진이 꺼진다. 수치는 초안.
/// 표시 (2026-12-06 초안, 피드백 "바닥 선이 잘 안 보여 어쩌다 디버프가 걸린다고 느낌"): 바닥 띠를 굵게 하고,
/// 위에 서 있으면 봉인진 전체에서 빛의 벽이 차오른다. 다 차오르는 순간(interval초) 디버프가 붙는다.
/// </summary>
public class RitualCircle : MonoBehaviour
{
    public Enemy[] channelers = new Enemy[0];
    public float x0, x1, floorY;
    public float interval = 3f;
    public DebuffDef[] payloads = new DebuffDef[0];
    public Color color = new(0.6f, 0.35f, 0.95f);

    bool active;
    float charge;
    int next;
    SpriteRenderer ring, glow;
    const int Order = 3; // 발밑 봉인진(SealCircleView)의 뒤쪽과 같은 순서: 지형 위, 인물 뒤
    const float RingHeight = 0.3f, GlowMin = 0.25f, GlowMax = 3.4f;
    SpriteRenderer[] beams = new SpriteRenderer[0];

    public bool Active => active;
    public bool PlayerInside { get; private set; }

    void Awake()
    {
        foreach (var c in channelers) if (c) c.gameObject.SetActive(false);
    }

    public void Activate()
    {
        if (active) return;
        active = true;
        charge = 0f;
        ring = Effects.Quad(new Vector2((x0 + x1) * 0.5f, floorY + RingHeight * 0.5f), new Vector2(x1 - x0, RingHeight), color, Order);
        ring.name = "RitualRing";
        ring.transform.SetParent(transform, true);
        glow = Effects.Quad(new Vector2((x0 + x1) * 0.5f, floorY), new Vector2(x1 - x0, GlowMin), new Color(color.r, color.g, color.b, 0.1f), Order - 1);
        glow.name = "RitualGlow";
        glow.transform.SetParent(transform, true);
        Effects.CircleWave(new Vector2((x0 + x1) * 0.5f, floorY + 0.3f), (x1 - x0) * 0.5f, color, 0.4f, 32);
        beams = new SpriteRenderer[channelers.Length];
        for (int i = 0; i < channelers.Length; i++)
        {
            var c = channelers[i];
            if (!c) continue;
            c.gameObject.SetActive(true);
            Effects.Smoke(c.Col.bounds.center, 0.8f, 3);
            beams[i] = Effects.Quad(Vector2.zero, Vector2.one, new Color(color.r, color.g, color.b, 0.45f), -3);
            beams[i].name = "RitualBeam";
            beams[i].transform.SetParent(transform, true);
        }
        CameraRig.Shake(0.25f, 0.25f);
    }

    public void Deactivate()
    {
        if (!active) return;
        active = false;
        if (ring) { Effects.Debris(new Bounds(ring.transform.position, new Vector3(x1 - x0, 0.3f, 0f)), color, 18, Vector2.up * 3f, 1f); Destroy(ring.gameObject); }
        if (glow) Destroy(glow.gameObject);
        foreach (var b in beams) if (b) Destroy(b.gameObject);
        CameraRig.Shake(0.2f, 0.2f);
    }

    void Update()
    {
        if (!active) return;
        bool any = false;
        for (int i = 0; i < channelers.Length; i++)
        {
            var c = channelers[i];
            bool alive = c && c.Alive;
            any |= alive;
            if (beams[i]) beams[i].enabled = alive;
            if (alive && beams[i]) Stretch(beams[i].transform, c.Col.bounds.center, new Vector2((x0 + x1) * 0.5f, floorY));
        }
        if (!any) { Deactivate(); return; }

        var p = PlayerController.Current;
        Vector2 feet = p ? (Vector2)p.transform.position : Vector2.zero;
        PlayerInside = p && feet.x > x0 && feet.x < x1 && feet.y < floorY + 0.4f && !p.Debuffs.Sealed;
        charge = PlayerInside ? charge + Time.deltaTime : Mathf.Max(0f, charge - Time.deltaTime);
        float k = Mathf.Clamp01(charge / interval);
        // 다 차오를수록 빨리 깜빡인다
        float pulse = Mathf.Sin(Time.time * Mathf.Lerp(6f, 22f, k));
        ring.color = new Color(color.r, color.g, color.b, 0.55f + 0.4f * k + 0.05f * pulse);
        float gh = Mathf.Lerp(GlowMin, GlowMax, k);
        glow.transform.localScale = new Vector3(x1 - x0, gh, 1f);
        glow.transform.position = new Vector3((x0 + x1) * 0.5f, floorY + gh * 0.5f, 0f);
        glow.color = new Color(color.r, color.g, color.b, 0.08f + 0.27f * k + (k > 0.6f ? 0.06f * pulse : 0f));
        if (charge < interval || payloads.Length == 0) return;
        charge = 0f;
        var def = payloads[next++ % payloads.Length];
        p.Debuffs.Apply(def, new DebuffContext { hitPoint = feet, direction = Vector2.up });
        Effects.CircleWave(feet + Vector2.up * 0.3f, 1.6f, color, 0.25f, 18);
    }

    static void Stretch(Transform t, Vector2 a, Vector2 b)
    {
        Vector2 d = b - a;
        t.position = (a + b) * 0.5f;
        t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        t.localScale = new Vector3(d.magnitude, 0.08f, 1f);
    }
}
