using UnityEngine;

/// <summary>종합 교장의 끝: 주인공이 닿으면 수료를 알린다 (한 번).</summary>
[RequireComponent(typeof(SpriteRenderer))]
public class GoalMarker : MonoBehaviour
{
    public string message = "수료";
    SpriteRenderer sr;
    bool reached;
    Color baseColor;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        baseColor = sr.color;
    }

    void Update()
    {
        sr.color = Color.Lerp(baseColor, Color.white, 0.3f + 0.3f * Mathf.Sin(Time.time * 3f));
        var p = PlayerController.Current;
        if (reached || !p) return;
        if (Mathf.Abs(p.transform.position.x - transform.position.x) < 0.8f && Mathf.Abs(p.transform.position.y - (transform.position.y - transform.localScale.y * 0.5f)) < 2f)
        {
            reached = true;
            WorldText.Say(message, (Vector2)transform.position + Vector2.up * (transform.localScale.y * 0.5f + 0.8f), new Color(1f, 0.9f, 0.5f), 4f, 0.7f);
            Effects.CircleWave(p.Col.bounds.center, 3f, new Color(1f, 0.9f, 0.5f, 0.9f), 0.5f);
            CameraRig.Shake(0.2f, 0.3f);
        }
    }
}
