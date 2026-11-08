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

    Camera cam;

    Vector3 basePos;
    Vector3 velocity;
    float shakeAmp, shakeTime, shakeDur;
    Coroutine hitStopRoutine;

    void Awake()
    {
        Instance = this;
        basePos = transform.position;
        cam = GetComponent<Camera>();
    }

    void OnDisable()
    {
        Time.timeScale = 1f;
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
            shake = (Vector3)(Random.insideUnitCircle * (shakeAmp * k));
        }
        transform.position = basePos + shake;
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
        if (!r || duration <= 0f) return;
        float current = r.shakeTime > 0f ? r.shakeAmp * (r.shakeTime / r.shakeDur) : 0f;
        if (amplitude < current) return;
        r.shakeAmp = amplitude;
        r.shakeDur = r.shakeTime = duration;
    }

    public static void HitStop(float duration)
    {
        var r = Instance;
        if (!r || duration <= 0f || r.hitStopRoutine != null) return;
        r.hitStopRoutine = r.StartCoroutine(r.DoHitStop(duration));
    }

    IEnumerator DoHitStop(float duration)
    {
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = 1f;
        hitStopRoutine = null;
    }
}
