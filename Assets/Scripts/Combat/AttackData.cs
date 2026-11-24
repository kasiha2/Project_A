using UnityEngine;

/// <summary>휘두르는 모양 (외형과 풍절 자국). 가로 = 짧게 옆으로 베기, 내리찍기 = 머리 위에서 내려찍기.</summary>
public enum AttackStyle { Horizontal, Overhead }

/// <summary>근접 공격 한 동작의 수치.</summary>
[System.Serializable]
public class AttackData
{
    public string name;
    public float windup;
    public float active;
    public float recovery;
    public int damage;
    public Vector2 knockback;
    public Vector2 boxOffset;
    public Vector2 boxSize;
    [Tooltip("공격이 나가는 순간 무게와 관성으로 몸이 앞으로 쏠리는 속도")]
    public float lunge;
    public float hitStop;
    public float shake;
    [Tooltip("휘두르는 모양: 가로(1·2타) / 내리찍기(3타, 차지 공격)")]
    public AttackStyle style = AttackStyle.Horizontal;
    [Tooltip("방패병의 방패를 반으로 갈라낸다 (차지 공격)")]
    public bool splitsShield;

    public float Duration => windup + active + recovery;
}
