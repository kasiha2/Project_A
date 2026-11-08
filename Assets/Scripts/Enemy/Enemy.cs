using UnityEngine;

/// <summary>
/// 적 하나의 중심. 몸(EnemyMotor: 밀림, 날림, 충돌), 체력(EnemyHealth: 데미지, 죽음, 다시 나타남),
/// 외형(EnemyView: 색)을 묶고, 주인공의 공격(IHittable)과 스턴, 공격 예고 상태를 받는다.
/// 행동(공격)은 EnemyAttacker 같은 별도 컴포넌트가 맡는다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(EnemyMotor), typeof(EnemyHealth), typeof(EnemyView))]
public class Enemy : MonoBehaviour, IHittable
{
    [Tooltip("맞았을 때 휘청이는 시간 (그동안 행동하지 않고 마찰로 멈추지 않는다)")]
    public float hitStunTime = 0.35f;

    public EnemyMotor Motor { get; private set; }
    public EnemyHealth Health { get; private set; }
    public EnemyView View { get; private set; }
    public Collider2D Col { get; private set; }

    public bool Alive => Health.Alive;
    public int Hp => Health.Hp;
    public float HalfWidth => Col.bounds.extents.x;

    // ── 스턴 / 공격 예고 (EnemyAttacker용) ──
    float stunTimer;
    public bool Stunned => stunTimer > 0f;
    /// <summary>스스로 행동할 수 있는가 (살아 있고, 날아가거나 밀리거나 맞아 휘청이거나 스턴 중이 아님).</summary>
    public bool CanAct => Alive && !Motor.Flying && !Motor.Staggered && !Stunned;
    /// <summary>공격 예고 정도 (0~1). 몸이 노랗게 달아오른다.</summary>
    [System.NonSerialized] public float telegraph;

    void Awake()
    {
        Motor = GetComponent<EnemyMotor>();
        Health = GetComponent<EnemyHealth>();
        View = GetComponent<EnemyView>();
        Col = GetComponent<Collider2D>();
    }

    void Update()
    {
        if (stunTimer > 0f) stunTimer -= Time.deltaTime;
    }

    /// <summary>패링 충격파 등으로 잠깐 스턴 (행동 불가).</summary>
    public void Stun(float time)
    {
        if (!Alive) return;
        stunTimer = Mathf.Max(stunTimer, time);
        telegraph = 0f;
    }

    /// <summary>주인공의 공격에 맞을 때마다 (도둑이 도끼에 맞아 넘어지는 등).</summary>
    public event System.Action<HitInfo> Hit;

    /// <summary>주인공의 평타, 도끼, 충격파 등: 데미지를 받고 넉백으로 날아간다.</summary>
    public void TakeHit(HitInfo hit)
    {
        if (!Health.IsLiving) return;
        Hit?.Invoke(hit);
        Health.ApplyDamage(hit.damage);
        Motor.Knock(hit.knockback, hitStunTime);
        View.Flash();
        if (Health.Hp <= 0) Health.Kill(false, 0);
    }

    /// <summary>피격 표시와 데미지 (날려 보내지 않는다). nonLethal이면 체력이 1 아래로 내려가지 않는다 (돌진에 휘말린 데미지).</summary>
    public void Damage(int amount, bool nonLethal = false)
    {
        if (!Alive) return;
        Health.ApplyDamage(amount, nonLethal);
        View.Flash();
        if (Health.Hp <= 0) Health.Kill(false, 0);
    }

    /// <summary>벽과 주인공 사이에 끼어 한 번에 터진다. solo=false면 히트스톱/화면 흔들림을 생략한다(여럿을 동시에 터뜨릴 때 한 번만).</summary>
    public void Crush(int dirX, bool solo = true)
    {
        if (!Alive) return;
        Health.Kill(true, dirX, solo);
    }

    /// <summary>다시 나타날 때: 스턴과 예고를 지운다.</summary>
    public void ResetStatus()
    {
        stunTimer = 0f;
        telegraph = 0f;
    }
}
