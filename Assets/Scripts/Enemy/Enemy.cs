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
    [Tooltip("이 적의 수치 (등급, 체력, 감지, 이동, 공격). 비우면 각 컴포넌트의 값을 그대로 쓴다")]
    public EnemyData data;
    [Tooltip("맞았을 때 휘청이는 시간 (그동안 행동하지 않고 마찰로 멈추지 않는다)")]
    public float hitStunTime = 0.35f;

    public EnemyGrade Grade => data ? data.grade : EnemyGrade.Veteran;

    /// <summary>바라보는 쪽 (1 오른쪽, -1 왼쪽). EnemyBrain이 정한다. 방패(EnemyShield)와 돌진 막기(ChargeBlocker)가 앞뒤를 가린다.</summary>
    [System.NonSerialized] public int FacingX = -1;
    /// <summary>바라보는 쪽을 바꾸지 못한다 (방패에 도끼가 박혀 주인공을 등지지 못함). 고정한 쪽이 FacingX를 정한다.</summary>
    [System.NonSerialized] public bool FacingLocked;
    /// <summary>방패병의 방패 (없으면 null).</summary>
    public EnemyShield Shield { get; private set; }

    /// <summary>제자리에서 다시 나타났다 (방패를 되살리는 등).</summary>
    public event System.Action Respawned;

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

    /// <summary>이 시각까지 돌진에 휘말리지 않는다 (압사를 버틴 수장이 빠져나가는 동안).</summary>
    [System.NonSerialized] public float plowImmuneUntil;
    public bool PlowImmune => Time.time < plowImmuneUntil;

    void Awake()
    {
        Motor = GetComponent<EnemyMotor>();
        Health = GetComponent<EnemyHealth>();
        View = GetComponent<EnemyView>();
        Col = GetComponent<Collider2D>();
        Shield = GetComponent<EnemyShield>();
        if (data)
        {
            hitStunTime = data.hitStunTime;
            gameObject.layer = data.Layer; // 잡몹은 Grunt 레이어: 잡몹끼리 부딪히지 않는다
            // 그림: 데이터 이름으로 그림 묶음을 찾아 붙인다 (없으면 예전 도형 그대로)
            var sprites = EnemySpriteLibrary.Find(data);
            if (sprites && !GetComponent<EnemySpriteView>()) gameObject.AddComponent<EnemySpriteView>().Init(sprites);
        }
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
        if (TryGetComponent(out EnemyBrain brain)) brain.Alert(); // 순찰 중에 맞으면 바로 교전
        if (Shield && Shield.Blocks(hit)) return; // 정면 방패에 막혔다 (차지 공격, 도끼 돌진은 방패를 가르고 들어간다)
        Hit?.Invoke(hit);
        // 네임드: 한 번에 받는 데미지에 상한이 있고 덜 밀린다
        int damage = data && data.maxHitDamage > 0 ? Mathf.Min(hit.damage, data.maxHitDamage) : hit.damage;
        Vector2 knock = hit.knockback * (data ? data.knockbackScale : 1f);
        Health.ApplyDamage(damage);
        Motor.Knock(knock, hitStunTime);
        View.Flash(knock);
        // 히트 마크: 공격과 몸이 겹친 자리에서 (桜井 #130)
        if (damage > 0) Effects.HitMark(Col.ClosestPoint(hit.point), hit.knockback, damage);
        if (damage > 0) Sfx.Play(damage >= 3 || hit.charged ? "hit_heavy" : "hit");
        if (Health.Hp <= 0) Health.Kill(false, 0);
    }

    /// <summary>압사나 벽 충돌을 버텼다 (네임드). 수장 AI가 휘청이는 동안 패턴을 끊는다.</summary>
    public event System.Action Crushed;

    /// <summary>피격 표시와 데미지 (날려 보내지 않는다). nonLethal이면 체력이 1 아래로 내려가지 않는다 (돌진에 휘말린 데미지).</summary>
    public void Damage(int amount, bool nonLethal = false)
    {
        if (!Alive) return;
        Health.ApplyDamage(amount, nonLethal);
        View.Flash();
        Effects.HitMark(Col.bounds.center, Vector2.zero, amount);
        if (Health.Hp <= 0) Health.Kill(false, 0);
    }

    /// <summary>
    /// 벽과 주인공 사이에 끼어 한 번에 터진다 (날아가다 벽에 부딪혀도 같다). dirX는 벽 쪽.
    /// solo=false면 히트스톱/화면 흔들림을 생략한다(여럿을 동시에 터뜨릴 때 한 번만).
    /// 네임드(data.crushDamage > 0)는 터지지 않고 큰 데미지를 받은 뒤 벽 반대쪽으로 튕겨 휘청인다.
    /// </summary>
    public void Crush(int dirX, bool solo = true)
    {
        if (!Alive) return;
        Sfx.Play(data && data.crushDamage > 0 ? "hit_heavy" : "crush");
        if (data && data.crushDamage > 0)
        {
            Motor.EndFlight();
            Motor.SetEnemyCollision(true);
            Damage(data.crushDamage);
            if (!Alive) return;
            Motor.Knock(new Vector2(-dirX * 5f, 6f), hitStunTime + 0.5f);
            Stun(0.9f);
            Effects.Debris(Col.bounds, View.body ? View.body.color : Color.gray, 8, new Vector2(-dirX * 4f, 3f));
            CameraRig.HitStop(0.12f);
            CameraRig.Shake(0.4f, 0.25f);
            Crushed?.Invoke();
            return;
        }
        Health.Kill(true, dirX, solo);
    }

    /// <summary>다시 나타날 때: 스턴과 예고를 지운다.</summary>
    public void ResetStatus()
    {
        stunTimer = 0f;
        telegraph = 0f;
        Respawned?.Invoke();
    }
}
