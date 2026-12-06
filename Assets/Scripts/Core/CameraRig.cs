using System.Collections;
using UnityEngine;

/// <summary>
/// 플레이어 추적 카메라 + 타격감(화면 흔들림, 히트스톱).
/// 나중에 Cinemachine Impulse로 교체할 수 있도록 Shake/HitStop을 정적 메서드로 노출한다.
/// </summary>
public class CameraRig : MonoBehaviour
{
    public static CameraRig Instance { get; private set; }

    public PlayerController target;
    public Vector2 offset = new(0f, 2f);
    public float lookAhead = 2.5f;
    public float smoothTime = 0.18f;

    [Header("Aim Mode (Ctrl 조준)")]
    [Tooltip("조준 모드에서 플레이어와 화면 가장자리 사이에 남길 최소 비율. 0.3 = 플레이어가 화면의 30~70% 안에 머문다")]
    [Range(0.05f, 0.5f)] public float aimEdgeMargin = 0.3f;
    public float aimSmoothTime = 0.25f;

    [Header("Shake Pattern (桜井 #103: 대중소는 크기뿐 아니라 흔들리는 모양도 다르게)")]
    [Tooltip("이보다 작으면 '소': 세로로만 흔들린다")]
    public float smallShake = 0.15f;
    [Tooltip("이 이상이면 '대': 가로 위주로 크게 흔들린다. 그 사이는 '중': 세로 위주 + 가로 약간")]
    public float largeShake = 0.35f;
    [Tooltip("흔들리는 방향이 바뀌는 간격 (프레임)")]
    public int shakeFlipFrames = 2;

    [Header("Screen Flash (桜井 #221: 흰색만 더하지 말고 밝음과 어둠을 번갈아)")]
    public float flashFrameTime = 0.033f;
    public float flashLightAlpha = 0.28f;
    public float flashDarkAlpha = 0.22f;

    Camera cam;

    Vector3 basePos;
    Vector3 velocity;
    float shakeAmp, shakeTime, shakeDur;
    int shakeFrame;
    Coroutine hitStopRoutine;

    // 히트스톱 중인가, 언제 시작했나 (실제 시간). 맞은 쪽/때린 쪽의 떨림이 읽는다
    bool stopping;
    float stopStart;
    // 화면 플래시
    SpriteRenderer flashQuad;
    float flashStart = -10f, flashStrength;
    const int FlashFrames = 4;

    void Awake()
    {
        Instance = this;
        basePos = transform.position;
        cam = GetComponent<Camera>();
    }

    void OnDisable()
    {
        Time.timeScale = 1f;
        stopping = false;
        hitStopRoutine = null;
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        if (target)
        {
            Vector3 goal;
            float smooth = smoothTime;
            if (target.Input.AimMode && cam)
                goal = AimGoal(out smooth);
            else
                goal = target.transform.position + (Vector3)offset + Vector3.right * (target.Facing * lookAhead);
            goal.z = transform.position.z;
            basePos = Vector3.SmoothDamp(basePos, goal, ref velocity, smooth, Mathf.Infinity, dt);
        }

        Vector3 shake = Vector3.zero;
        if (shakeTime > 0f)
        {
            shakeTime -= dt;
            float k = Mathf.Clamp01(shakeTime / shakeDur);
            shake = ShakePattern(shakeAmp * k * k); // 처음 세게, 빠르게 줄어든다
        }
        transform.position = basePos + shake;
        UpdateFlash();
    }

    /// <summary>
    /// 흔들림 모양: 소 = 세로만, 중 = 세로 위주 + 가로 약간, 대 = 가로 위주 + 세로 약간.
    /// 몇 프레임마다 방향이 뒤집히고, 크기는 조금씩 무작위.
    /// </summary>
    Vector3 ShakePattern(float a)
    {
        shakeFrame++;
        float s = (shakeFrame / Mathf.Max(1, shakeFlipFrames)) % 2 == 0 ? 1f : -1f;
        float r = Random.Range(0.7f, 1f);
        if (shakeAmp < smallShake) return new Vector3(0f, s * a * r, 0f);
        if (shakeAmp < largeShake) return new Vector3(Random.Range(-0.35f, 0.35f) * a, s * a * r, 0f);
        return new Vector3(s * a * r, Random.Range(-0.4f, 0.4f) * a, 0f);
    }

    void UpdateFlash()
    {
        float e = Time.unscaledTime - flashStart;
        int frame = Mathf.FloorToInt(e / Mathf.Max(0.005f, flashFrameTime));
        bool on = frame >= 0 && frame < FlashFrames && cam;
        if (!on)
        {
            if (flashQuad) flashQuad.enabled = false;
            return;
        }
        if (!flashQuad)
        {
            flashQuad = Effects.Quad(Vector2.zero, Vector2.one, Color.white, 200);
            flashQuad.name = "ScreenFlash";
            flashQuad.transform.SetParent(transform, false);
        }
        float h = cam.orthographicSize * 2.2f;
        flashQuad.transform.localPosition = new Vector3(0f, 0f, 1f);
        flashQuad.transform.localScale = new Vector3(h * cam.aspect, h, 1f);
        // 밝음 → 어둠 → 밝음(약하게) → 어둠(약하게)
        float fade = frame < 2 ? 1f : 0.5f;
        flashQuad.color = frame % 2 == 0
            ? new Color(1f, 0.97f, 0.9f, flashLightAlpha * flashStrength * fade)
            : new Color(0f, 0f, 0f, flashDarkAlpha * flashStrength * fade);
        flashQuad.enabled = true;
    }

    /// <summary>큰 충격(압사, 가벽 파괴, 패링, 봉인)에 화면 전체를 짧게 번쩍인다. strength 0~1.</summary>
    public static void ScreenFlash(float strength = 1f)
    {
        var r = Instance;
        if (!r) return;
        bool running = Time.unscaledTime - r.flashStart < r.flashFrameTime * FlashFrames;
        if (running && strength <= r.flashStrength) return;
        r.flashStart = Time.unscaledTime;
        r.flashStrength = Mathf.Clamp01(strength);
    }

    /// <summary>지금 히트스톱 중인가.</summary>
    public static bool Stopping => Instance && Instance.stopping;
    /// <summary>지금 히트스톱이 시작된 실제 시각.</summary>
    public static float StopStart => Instance ? Instance.stopStart : -10f;

    /// <summary>
    /// 히트스톱 중의 떨림 (桜井 #047): 맞은 쪽은 크게, 때린 쪽은 작게. 프레임마다 방향이 바뀌고 큰 데서 작게 줄어든다.
    /// 판정은 움직이지 않고 외형에만 더한다. 히트스톱이 아니면 0.
    /// </summary>
    public static float StopJitter(float amplitude)
    {
        var r = Instance;
        if (!r || !r.stopping) return 0f;
        float k = 1f - Mathf.Clamp01((Time.unscaledTime - r.stopStart) / Mathf.Max(0.01f, r.stopEnd - r.stopStart));
        return ((Time.frameCount & 1) == 0 ? 1f : -1f) * amplitude * k;
    }

    /// <summary>
    /// 조준 모드: 마우스가 화면 중앙에서 벗어난 만큼 카메라가 그쪽으로 옮겨 간다.
    /// 단, 플레이어가 화면 가장자리에서 aimEdgeMargin(30%) 안쪽에 머무는 범위까지만.
    /// 마우스의 화면 위치(뷰포트)를 기준으로 하므로 카메라가 움직여도 계속 끌려가지 않는다.
    /// </summary>
    Vector3 AimGoal(out float smooth)
    {
        smooth = aimSmoothTime;
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        Vector2 playerCenter = (Vector2)target.transform.position + new Vector2(0f, 0.9f);
        Vector2 normal = (Vector2)target.transform.position + offset; // 평소 카메라 위치 (앞쪽 보기 제외)

        // 마우스의 화면 위치 (-1 ~ 1). 자동 테스트 중이면 조준 지점을 화면 위치로 바꿔 쓴다
        Vector2 vp;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (target.Input.Scripted.HasValue || mouse == null)
            vp = cam.WorldToViewportPoint(target.Input.AimPoint);
        else
            vp = cam.ScreenToViewportPoint(mouse.position.ReadValue());
        Vector2 n = new(Mathf.Clamp((vp.x - 0.5f) * 2f, -1f, 1f), Mathf.Clamp((vp.y - 0.5f) * 2f, -1f, 1f));

        // 플레이어가 화면의 [margin, 1-margin] 안에 있으려면 카메라는 플레이어에서 이만큼까지만 벗어날 수 있다
        float maxX = (0.5f - aimEdgeMargin) * 2f * halfW;
        float maxY = (0.5f - aimEdgeMargin) * 2f * halfH;
        Vector2 goal = normal + new Vector2(n.x * maxX, n.y * maxY);
        goal.x = Mathf.Clamp(goal.x, playerCenter.x - maxX, playerCenter.x + maxX);
        goal.y = Mathf.Clamp(goal.y, playerCenter.y - maxY, playerCenter.y + maxY);
        return goal;
    }

    /// <summary>순간이동 직후: 따라가지 않고 바로 목표 위치로.</summary>
    public static void Snap()
    {
        var r = Instance;
        if (!r || !r.target) return;
        Vector3 goal = r.target.transform.position + (Vector3)r.offset + Vector3.right * (r.target.Facing * r.lookAhead);
        goal.z = r.transform.position.z;
        r.basePos = goal;
        r.velocity = Vector3.zero;
        r.transform.position = goal;
    }

    public static void Shake(float amplitude, float duration)
    {
        var r = Instance;
        amplitude *= GameSettings.ShakeScale; // 설정: 화면 흔들림 (0이면 끔)
        if (!r || duration <= 0f || amplitude <= 0f) return;
        float current = r.shakeTime > 0f ? r.shakeAmp * (r.shakeTime / r.shakeDur) : 0f;
        if (amplitude < current) return;
        r.shakeAmp = amplitude;
        r.shakeDur = r.shakeTime = duration;
    }

    /// <summary>히트스톱. 이미 멈춰 있으면 무시한다. extend면 지금 멈춤이 더 짧을 때 이 길이까지 늘린다 (봉인처럼 꼭 보여야 하는 순간).</summary>
    public static void HitStop(float duration, bool extend = false)
    {
        var r = Instance;
        if (!r || duration <= 0f) return;
        if (r.hitStopRoutine != null)
        {
            if (extend) r.stopEnd = Mathf.Max(r.stopEnd, Time.unscaledTime + duration);
            return;
        }
        r.hitStopRoutine = r.StartCoroutine(r.DoHitStop(duration));
    }

    float stopEnd;

    IEnumerator DoHitStop(float duration)
    {
        stopping = true;
        stopStart = Time.unscaledTime;
        stopEnd = stopStart + duration;
        Time.timeScale = 0f;
        while (Time.unscaledTime < stopEnd) yield return null;
        Time.timeScale = 1f;
        stopping = false;
        hitStopRoutine = null;
    }
}
