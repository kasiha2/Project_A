using UnityEngine;

/// <summary>적의 외형: 체력에 따라 어두워지는 색, 피격 섬광, 공격 예고(노랑), 스턴(잿빛), 죽을 때 파편.</summary>
public class EnemyView : MonoBehaviour
{
    public SpriteRenderer body;
    public Color telegraphColor = new(1f, 0.85f, 0.2f);
    public Color stunColor = new(0.55f, 0.6f, 0.75f);

    Enemy self;
    Color baseColor;
    float flashTimer;
    Vector3 bodyBase;
    /// <summary>몸을 흔들거나 띄우는 오프셋 (도둑의 조롱, 떨림 등).</summary>
    [System.NonSerialized] public Vector2 bodyOffset;

    void Awake()
    {
        self = GetComponent<Enemy>();
        if (!body) body = GetComponentInChildren<SpriteRenderer>();
        baseColor = body.color;
        bodyBase = body.transform.localPosition;
    }

    public void Flash() => flashTimer = 0.08f;

    public void SetVisible(bool on) => body.enabled = on;

    void Update()
    {
        flashTimer -= Time.deltaTime;
        body.transform.localPosition = bodyBase + (Vector3)bodyOffset;
        if (flashTimer > 0f) { body.color = Color.white; return; }
        float hpRatio = Mathf.Clamp01((float)self.Hp / self.Health.maxHp);
        Color c = Color.Lerp(baseColor * 0.45f, baseColor, hpRatio);
        if (self.telegraph > 0f) c = Color.Lerp(c, telegraphColor, self.telegraph);
        if (self.Stunned) c = Color.Lerp(c, stunColor, 0.6f);
        body.color = c;
    }

    /// <summary>압사: 납작하게 눌린 섬광 + 벽 반대쪽으로 크게 튀는 파편.</summary>
    public void CrushBurst(Bounds b, int dirX)
    {
        Effects.Flash(new Vector2(b.center.x + dirX * b.extents.x * 0.6f, b.center.y), new Vector2(0.25f, b.size.y * 1.3f), Color.white, 0.12f);
        Effects.Debris(b, baseColor, 24, new Vector2(-dirX * 6f, 3f), 1.4f);
        Effects.Debris(b, baseColor * 0.5f, 10, new Vector2(-dirX * 3f, 6f), 1f);
    }

    public void BreakBurst(Bounds b) => Effects.Debris(b, baseColor, 8);
}
