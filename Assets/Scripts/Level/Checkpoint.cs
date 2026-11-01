using UnityEngine;

/// <summary>플레이어가 지나가면 낙사 시 부활 위치를 갱신한다.</summary>
[RequireComponent(typeof(Collider2D))]
public class Checkpoint : MonoBehaviour
{
    void OnTriggerEnter2D(Collider2D other)
    {
        var player = other.GetComponentInParent<PlayerController>();
        if (player) player.respawnPoint = transform.position;
    }
}
