using UnityEngine;

/// <summary>
/// 발밑 봉인진: 위험도 표시와 봉인 연출. 2D 사이드뷰라 납작한 타원으로 그리고,
/// 뒤쪽 절반은 캐릭터 뒤(낮은 sortingOrder), 앞쪽 절반은 캐릭터 앞에 그려 바닥에 그려진 원처럼 보이게 한다.
/// - 봉인까지 2개 남음: 희미한 원
/// - 1개 남음: 선명한 원 + 원을 따라 도는 문양 + 깜빡이는 빛기둥
/// - 봉인: 원이 타오르고 사슬이 솟아 몸을 묶는다
/// </summary>
public class SealCircleView : MonoBehaviour
{
    public float radiusX = 1.35f;
    public float radiusY = 0.3f;
    public Color color = new(0.75f, 0.55f, 1f);
    const int Segments = 24, RuneCount = 6;
    const int BackOrder = 3, FrontOrder = 11;

    static Material lineMaterial;
    LineRenderer back, front;
    SpriteRenderer[] runes;
    SpriteRenderer pillar;
    ChainRenderer sealChains;
    float alpha, sealT = -1f;

    void Awake()
    {
        if (!lineMaterial) lineMaterial = new Material(Shader.Find("Sprites/Default"));
        back = MakeLine("SealBack", BackOrder);
        front = MakeLine("SealFront", FrontOrder);
        runes = new SpriteRenderer[RuneCount];
        for (int i = 0; i < RuneCount; i++)
        {
            runes[i] = Effects.Quad(Vector2.zero, new Vector2(0.16f, 0.16f), color, FrontOrder);
            runes[i].name = "Rune";
            runes[i].transform.SetParent(transform, false);
            runes[i].transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            if (PropArt.Apply(runes[i], i % 2 == 0 ? "fx_rune" : "fx_rune2")) // 봉인 문양 그림 (21)
            {
                runes[i].transform.localRotation = Quaternion.identity;
                runes[i].transform.localScale = Vector3.one * 0.8f;
                runes[i].color = color;
            }
        }
        pillar = Effects.Quad(Vector2.zero, new Vector2(radiusX * 1.6f, 3.2f), color, BackOrder - 1);
        pillar.name = "SealPillar";
        pillar.transform.SetParent(transform, false);
        pillar.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        SetAlpha(0f, 0f, 0f);
    }

    LineRenderer MakeLine(string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = lineMaterial;
        lr.useWorldSpace = false;
        lr.widthMultiplier = 0.07f;
        lr.positionCount = Segments + 1;
        lr.sortingOrder = order;
        lr.numCapVertices = 2;
        return lr;
    }

    void OnDestroy() => sealChains?.Destroy();

    /// <summary>매 프레임: 봉인까지 남은 디버프 수에 따라 보인다.</summary>
    public void Show(int stepsToSeal, bool sealedNow)
    {
        float target = sealedNow ? 1f : stepsToSeal == 1 ? 0.85f : stepsToSeal == 2 ? 0.35f : 0f;
        alpha = Mathf.MoveTowards(alpha, target, Time.deltaTime * 2.5f);
        float t = Time.time;
        bool critical = sealedNow || stepsToSeal == 1;
        float pulse = critical ? 0.75f + 0.25f * Mathf.Sin(t * (sealedNow ? 20f : 8f)) : 1f;
        float runeAlpha = critical ? alpha : 0f;
        float pillarAlpha = sealedNow ? 0.45f : critical ? 0.12f + 0.1f * Mathf.Sin(t * 6f) : 0f;
        SetAlpha(alpha * pulse, runeAlpha, Mathf.Max(0f, pillarAlpha) * alpha);

        if (alpha > 0.001f)
        {
            float scale = sealedNow ? 1f + 0.15f * Mathf.Clamp01(sealT * 3f) : 1f;
            DrawArc(back, Mathf.PI, 2f * Mathf.PI, scale);   // 뒤쪽 절반 (위쪽 호)
            DrawArc(front, 0f, Mathf.PI, scale);              // 앞쪽 절반 (아래쪽 호)
            // 문양: 원을 따라 돈다. 뒤쪽에 있을 때는 캐릭터 뒤에 그린다
            for (int i = 0; i < RuneCount; i++)
            {
                float a = t * 1.6f + i * Mathf.PI * 2f / RuneCount;
                runes[i].transform.localPosition = new Vector3(Mathf.Cos(a) * radiusX * scale, -Mathf.Sin(a) * radiusY * scale + 0.02f, 0f);
                runes[i].sortingOrder = Mathf.Sin(a) > 0f ? FrontOrder : BackOrder;
            }
        }

        if (sealT >= 0f) DrawSealChains();
    }

    /// <summary>봉인: 원 둘레의 네 곳에서 사슬이 솟아 몸을 묶는다.</summary>
    public void PlaySeal()
    {
        sealT = 0f;
        sealChains ??= new ChainRenderer("SealChains", color, new Vector2(0.2f, 0.11f), 0.26f, FrontOrder + 1);
    }

    void DrawSealChains()
    {
        sealT += Time.deltaTime;
        float k = Mathf.Clamp01(sealT / 0.6f);
        float rise = 1f - (1f - k) * (1f - k);
        Vector2 feet = transform.position; // 주인공 발 위치 (주인공의 자식)
        sealChains.Begin();
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.PI * (0.15f + 0.233f * i); // 앞쪽 호 위의 네 점
            Vector2 ground = feet + new Vector2(Mathf.Cos(a) * radiusX, -Mathf.Sin(a) * radiusY);
            Vector2 bodyPoint = feet + new Vector2(Mathf.Cos(a) * 0.25f, 0.5f + 0.35f * i);
            sealChains.Segment(ground, Vector2.Lerp(ground, bodyPoint, rise));
        }
        sealChains.End();
    }

    void DrawArc(LineRenderer lr, float from, float to, float scale)
    {
        for (int i = 0; i <= Segments; i++)
        {
            float a = Mathf.Lerp(from, to, i / (float)Segments);
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radiusX * scale, -Mathf.Sin(a) * radiusY * scale + 0.02f, 0f));
        }
    }

    void SetAlpha(float ring, float rune, float pillarA)
    {
        var c = new Color(color.r, color.g, color.b, ring);
        back.startColor = back.endColor = c;
        front.startColor = front.endColor = c;
        back.enabled = front.enabled = ring > 0.001f;
        var rc = new Color(1f, 0.95f, 1f, rune);
        foreach (var r in runes) { r.color = rc; r.enabled = rune > 0.001f; }
        pillar.color = new Color(color.r, color.g, color.b, pillarA);
        pillar.enabled = pillarA > 0.001f;
    }
}
