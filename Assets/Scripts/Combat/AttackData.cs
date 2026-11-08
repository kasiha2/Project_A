using UnityEngine;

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

    public float Duration => windup + active + recovery;
}
