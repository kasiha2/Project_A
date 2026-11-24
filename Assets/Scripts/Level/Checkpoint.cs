using UnityEngine;

/// <summary>플레이어가 지나가면 낙사 시 부활 위치를 갱신한다. 스테이지에서는 게임오버 뒤 다시 시작할 자리도 된다.</summary>
[RequireComponent(typeof(Collider2D))]
public class Checkpoint : MonoBehaviour
{
    void OnTriggerEnter2D(Collider2D other)
    {
        var player = other.GetComponentInParent<PlayerController>();
        if (!player) return;
        player.respawnPoint = transform.position;
        StageFlow.NotifyCheckpoint(transform.position);
    }
}
