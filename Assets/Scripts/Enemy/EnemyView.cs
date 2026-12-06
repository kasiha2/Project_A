using UnityEngine;

/// <summary>
/// 적의 외형: 체력에 따라 어두워지는 색, 피격 섬광, 공격 예고(노랑), 스턴(잿빛), 죽을 때 파편.
/// 맞은 순간 (桜井 #140, #047): 첫 프레임부터 평소와 전혀 다른 극단적인 아픈 자세(맞은 반대쪽으로 꺾이고 찌그러짐),
/// 히트스톱 동안은 크게 떨리고(외형만, 판정은 그대로), 끝나면 짧게 평소 자세로 돌아온다.
/// </summary>
public class EnemyView : MonoBehaviour
{
    public SpriteRenderer body;
    public Color telegraphColor = new(1f, 0.85f, 0.2f);
    public Color stunColor = new(0.55f, 0.6f, 0.75f);

    Enemy self;
    Color baseColor;
    float flashTimer;
    /// <summary>체력이 바닥일 때의 밝기 (도형 0.45, 그림은 너무 탁해지지 않게 더 밝게).</summary>
    float hpDarken = 0.45f;
    Vector3 bodyBase, bodyScale;
    Quaternion bodyRot;
    [Tooltip("맞은 순간 몸이 꺾이는 각도")]
    public float painTilt = 22f;
    [Tooltip("아픈 자세에서 평소 자세로 돌아오는 시간 (히트스톱이 끝난 뒤)")]
    public float painRecover = 0.18f;
    [Tooltip("히트스톱 중 맞은 쪽이 떨리는 폭 (맞은 쪽은 크게)")]
    public float stopJitter = 0.12f;
    float painTimer;
    int painDir = 1;
    float lastHitRealtime = -10f;
    /// <summary>몸을 흔들거나 띄우는 오프셋 (도둑의 조롱, 떨림 등).</summary>
    [System.NonSerialized] public Vector2 bodyOffset;

    // 돌진 더미 안에서 뒤엉킨 모습 (PlayerPlow가 물리 스텝마다 준다, 끊기면 서서히 바로 선다)
    float jostleTilt, jostleLift, jostleTiltTarget, jostleLiftTarget, jostleTime = -10f;

    void Awake()
    {
        self = GetComponent<Enemy>();
        if (!body) body = GetComponentInChildren<SpriteRenderer>();
        baseColor = body.color;
        bodyBase = body.transform.localPosition;
        bodyScale = body.transform.localScale;
        bodyRot = body.transform.localRotation;
    }

    public void Flash() => flashTimer = 0.08f;

    /// <summary>돌진 더미 안에서 뒤엉켜 있는 중.</summary>
    public bool Jostling => Time.time - jostleTime < 0.1f;
    /// <summary>마지막으로 맞은 뒤 지난 시간 (실제 시간).</summary>
    public float SinceHit => Time.unscaledTime - lastHitRealtime;

    /// <summary>
    /// 그리는 몸을 바꾼다 (EnemySpriteView가 도형 대신 스프라이트로). 자세 기준값과 기본색을 다시 잡는다.
    /// 기본색은 흰색(원래 그림)에 가깝게: 체력, 예고, 스턴 색은 그 위에 섞인다.
    /// </summary>
    public void SetBody(SpriteRenderer sr, Color baseTint)
    {
        body = sr;
        baseColor = baseTint;
        hpDarken = 0.72f;
        bodyBase = sr.transform.localPosition;
        bodyScale = sr.transform.localScale;
        bodyRot = sr.transform.localRotation;
    }

    /// <summary>맞았다: 섬광 + 아픈 자세. dir은 맞은 힘의 방향 (그쪽으로 꺾인다).</summary>
    public void Flash(Vector2 dir)
    {
        Flash();
        if (Mathf.Abs(dir.x) > 0.01f) painDir = dir.x > 0f ? 1 : -1;
        painTimer = painRecover;
        lastHitRealtime = Time.unscaledTime;
    }

    public void SetVisible(bool on) => body.enabled = on;

    /// <summary>돌진 더미 안에서 기울고(도) 들썩인다(칸). 외형만 바뀐다 (판정은 그대로).</summary>
    public void Jostle(float tiltDeg, float lift)
    {
        jostleTiltTarget = tiltDeg;
        jostleLiftTarget = lift;
        jostleTime = Time.time;
    }

    void Update()
    {
        flashTimer -= Time.deltaTime;
        UpdatePose();
        if (flashTimer > 0f) { body.color = Color.white; return; }
        float hpRatio = Mathf.Clamp01((float)self.Hp / self.Health.maxHp);
        Color c = Color.Lerp(baseColor * hpDarken, baseColor, hpRatio);
        if (self.telegraph > 0f) c = Color.Lerp(c, telegraphColor, self.telegraph);
        if (self.Stunned) c = Color.Lerp(c, stunColor, 0.6f);
        body.color = c;
    }

    void UpdatePose()
    {
        var tr = body.transform;
        if (Time.time - jostleTime > 0.1f) jostleTiltTarget = jostleLiftTarget = 0f;
        float jk = 1f - Mathf.Exp(-18f * Time.deltaTime);
        jostleTilt = Mathf.Lerp(jostleTilt, jostleTiltTarget, jk);
        jostleLift = Mathf.Lerp(jostleLift, jostleLiftTarget, jk);
        Vector3 offset = (Vector3)bodyOffset + new Vector3(0f, jostleLift, 0f);
        // 이번 히트스톱에 맞은 적만 떨린다. 날아가는 중이면 세로로도 떤다 (땅 위에서 세로로 떨면 발이 묻힌다)
        if (CameraRig.Stopping && lastHitRealtime >= CameraRig.StopStart - 0.02f)
        {
            float j = CameraRig.StopJitter(stopJitter);
            offset += new Vector3(j, self.Motor.Flying ? j * 0.6f : 0f, 0f);
        }
        else if (painTimer > 0f) painTimer -= Time.deltaTime; // 히트스톱 동안은 아픈 자세를 그대로 붙잡는다

        float k = painRecover > 0f ? Mathf.Clamp01(painTimer / painRecover) : 0f;
        k *= k;
        // 맞은 쪽으로 몸이 꺾이고(윗몸이 밀려남), 맞은 방향으로 찌그러진다
        tr.localRotation = bodyRot * Quaternion.Euler(0f, 0f, -painDir * painTilt * k + jostleTilt);
        tr.localScale = new Vector3(bodyScale.x * (1f - 0.18f * k), bodyScale.y * (1f + 0.1f * k), bodyScale.z);
        tr.localPosition = bodyBase + offset + new Vector3(painDir * 0.1f * k, 0f, 0f);
    }

    /// <summary>압사: 납작하게 눌린 섬광 + 벽 반대쪽으로 크게 튀는 파편.</summary>
    public void CrushBurst(Bounds b, int dirX)
    {
        Effects.Flash(new Vector2(b.center.x + dirX * b.extents.x * 0.6f, b.center.y), new Vector2(0.25f, b.size.y * 1.3f), Color.white, 0.12f);
        Effects.Debris(b, baseColor, 24, new Vector2(-dirX * 6f, 3f), 1.4f);
        Effects.Debris(b, baseColor * 0.5f, 10, new Vector2(-dirX * 3f, 6f), 1f);
        Effects.Smoke(new Vector2(b.center.x + dirX * b.extents.x * 0.5f, b.center.y), b.size.y, 4);
    }

    /// <summary>쓰러질 때 (桜井 #056): 섬광 → 파편 → 검은 연기.</summary>
    public void BreakBurst(Bounds b)
    {
        Effects.Flash(b.center, b.size * 1.25f, new Color(1f, 0.95f, 0.85f, 0.9f), 0.07f);
        Effects.Debris(b, baseColor, 10);
        Effects.Smoke(b.center, Mathf.Max(b.size.x, b.size.y), 3);
    }
}
