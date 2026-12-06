using UnityEngine;

/// <summary>
/// 일반 필드의 끝: 주인공이 triggerX를 넘으면 스테이지 클리어 (StageFlow 클리어 화면 → 다음 스테이지).
/// 수장 필드는 BossArena가 클리어를 알린다.
/// </summary>
public class StageExit : MonoBehaviour
{
    public PlayerController player;
    public float triggerX;
    [Tooltip("닿은 뒤 클리어 화면이 뜨기까지")]
    public float delay = 0.8f;
    public string line = "";

    bool done;

    void Update()
    {
        if (done || !player || player.transform.position.x < triggerX) return;
        done = true;
        if (line.Length > 0) WorldText.Say(line, (Vector2)player.transform.position + new Vector2(0f, 2.8f), new Color(0.9f, 0.85f, 0.7f), 2f, 0.5f);
        if (StageFlow.Instance) StageFlow.Instance.StageCleared(delay);
    }
}
