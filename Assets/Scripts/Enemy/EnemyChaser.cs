using UnityEngine;

/// <summary>주인공에게 달려드는 잡몹 이동 (현상금 표식으로 추가 스폰된 잡몹 등). 공격은 EnemyAttacker가 한다.</summary>
[RequireComponent(typeof(Enemy))]
public class EnemyChaser : MonoBehaviour
{
    public float speed = 3.4f;
    [Tooltip("이 거리까지 다가가면 멈추고 공격한다")]
    public float stopRange = 1.2f;
    public float detectRange = 30f;

    Enemy self;
    EnemyAttacker attacker;

    void Awake()
    {
        self = GetComponent<Enemy>();
        attacker = GetComponent<EnemyAttacker>();
    }

    void FixedUpdate()
    {
        var p = PlayerController.Current;
        if (!p || !self.CanAct || (attacker && attacker.Winding)) return;
        float dx = p.transform.position.x - transform.position.x;
        if (Mathf.Abs(dx) > stopRange && Mathf.Abs(dx) < detectRange) self.Motor.Walk(Mathf.Sign(dx) * speed);
    }
}
