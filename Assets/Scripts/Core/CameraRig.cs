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

    Vector3 basePos;
    Vector3 velocity;
    float shakeAmp, shakeTime, shakeDur;
    Coroutine hitStopRoutine;

    void Awake()
    {
        Instance = this;
        basePos = transform.position;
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
            Vector3 goal = target.transform.position + (Vector3)offset + Vector3.right * (target.Facing * lookAhead);
            goal.z = transform.position.z;
            basePos = Vector3.SmoothDamp(basePos, goal, ref velocity, smoothTime, Mathf.Infinity, dt);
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
