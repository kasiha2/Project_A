using UnityEngine;

/// <summary>
/// 주인공 기능 컴포넌트의 바탕 (이동, 돌진, 평타, 도끼 기술 등).
/// 다른 기능은 P(PlayerController)를 통해 찾는다. Awake 순서에 기대지 않도록 P의 기능 참조는 메서드 안에서만 쓴다.
/// </summary>
public abstract class PlayerAbility : MonoBehaviour
{
    protected PlayerController P { get; private set; }
    protected PlayerInput In { get; private set; }
    protected PlayerMotor Motor { get; private set; }
    protected Rigidbody2D rb { get; private set; }
    protected Collider2D col { get; private set; }

    protected virtual void Awake()
    {
        P = GetComponent<PlayerController>();
        In = GetComponent<PlayerInput>();
        Motor = GetComponent<PlayerMotor>();
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
    }

    protected int Facing => P.Facing;
    protected PlayerState State => P.State;
    protected float StateTime { get => P.stateTimer; set => P.stateTimer = value; }
}
