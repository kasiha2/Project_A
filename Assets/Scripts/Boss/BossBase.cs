using System.Collections;
using UnityEngine;

/// <summary>
/// 수장 한 명의 바탕: 몸(Enemy: 피격, 체력, 날림)은 그대로 쓰고, 행동만 수장마다 다르게 만든다.
/// - 차례(BossGroup)를 잡았을 때만 패턴(Pattern)을 쓰고, 기다리는 동안은 IdleMove로 자리를 잡는다.
/// - 패턴은 예고(몸이 노랗게) → 공격 → 쉼. 예고는 패링 스턴이나 압사로만 끊긴다 (평범한 평타로는 끊기지 않는다).
/// - 동료가 쓰러지면 강해진다(Enrage): 쉼과 예고가 짧아지고, 수장마다 패턴이 하나 늘어난다.
/// 수치는 초안 (플레이테스트로 조정).
/// </summary>
[RequireComponent(typeof(Enemy))]
public abstract class BossBase : MonoBehaviour
{
    [Header("이름과 대사")]
    public string displayName = "수장";
    public string epithet = "";
    [TextArea] public string introLine = "";
    [TextArea] public string enrageLine = "";
    [TextArea] public string deathLine = "";
    public Color lineColor = new(1f, 0.85f, 0.7f);

    [Header("움직임")]
    public float moveSpeed = 2.6f;
    [Tooltip("패턴을 끝낸 뒤 다음 패턴까지")]
    public float cooldown = 1.8f;
    [Tooltip("강해진 뒤 쉼 배율")]
    public float enragedCooldownScale = 0.6f;
    [Tooltip("강해진 뒤 예고 배율")]
    public float enragedTelegraphScale = 0.8f;

    protected Enemy self;
    protected Rigidbody2D rb;
    protected BossGroup group;
    protected bool enraged, fighting;
    float cd, dashTimer;
    Vector2 dashVelocity;

    public bool Alive => self && self.Alive;
    public bool Enraged => enraged;
    public bool Acting { get; private set; }
    public Enemy Body => self;
    public string FullName => string.IsNullOrEmpty(epithet) ? displayName : "'" + epithet + "' " + displayName;

    protected static PlayerController Player => PlayerController.Current;
    /// <summary>패턴을 이어 가도 되는가 (살아 있고, 패링 스턴이나 압사로 휘청이지 않음).</summary>
    protected bool Ok => Alive && !self.Stunned && !self.Motor.Flying;
    protected int DirToPlayer => Player && Player.transform.position.x > transform.position.x ? 1 : -1;
    protected float DistToPlayer => Player ? Mathf.Abs(Player.transform.position.x - transform.position.x) : 99f;
    protected Vector2 Center => self.Col.bounds.center;
    protected float Tele(float t) => t * (enraged ? enragedTelegraphScale : 1f);

    protected virtual void Awake()
    {
        self = GetComponent<Enemy>();
        rb = GetComponent<Rigidbody2D>();
    }

    protected virtual void Start()
    {
        self.Health.Died += OnDied;
    }

    protected virtual void OnDestroy()
    {
        if (self && self.Health) self.Health.Died -= OnDied;
    }

    public void BeginFight(BossGroup g, float firstDelay)
    {
        group = g;
        fighting = true;
        cd = firstDelay;
        StartCoroutine(Loop());
    }

    IEnumerator Loop()
    {
        while (fighting && Alive)
        {
            if (Player && Ok && !Acting)
            {
                if (self.CanAct) self.FacingX = DirToPlayer;
                cd -= Time.deltaTime;
                if (cd <= 0f && self.CanAct && group.TryAcquire(this))
                {
                    Acting = true;
                    yield return Pattern();
                    self.telegraph = 0f;
                    dashTimer = 0f;
                    Acting = false;
                    group.Release(this);
                    cd = cooldown * (enraged ? enragedCooldownScale : 1f) * Random.Range(0.85f, 1.15f);
                }
            }
            yield return null;
        }
    }

    /// <summary>차례를 잡았을 때 쓰는 패턴 하나.</summary>
    protected abstract IEnumerator Pattern();

    /// <summary>차례를 기다리는 동안의 움직임 (물리 스텝마다).</summary>
    protected virtual void IdleMove() { }

    protected virtual void FixedUpdate()
    {
        if (!Alive) return;
        if (dashTimer > 0f)
        {
            dashTimer -= Time.fixedDeltaTime;
            if (!self.Stunned) rb.linearVelocity = new Vector2(dashVelocity.x, rb.linearVelocity.y);
            return;
        }
        if (fighting && !Acting && self.CanAct && Player) IdleMove();
    }

    // ── 패턴에서 쓰는 도구 ──

    /// <summary>예고: 몸이 점점 노랗게 달아오른다. 끊기면(Ok가 아니게 되면) false.</summary>
    protected IEnumerator Telegraph(float time, System.Action<bool> done)
    {
        float t = 0f;
        while (t < time)
        {
            if (!Ok) { self.telegraph = 0f; done(false); yield break; }
            if (Player) self.FacingX = DirToPlayer;
            t += Time.deltaTime;
            self.telegraph = Mathf.Clamp01(t / time);
            yield return null;
        }
        self.telegraph = 0f;
        done(true);
    }

    /// <summary>이 시간 동안 가로로 이 속도로 미끄러지듯 달린다 (휘청여도 멈추지 않는다, 패링 스턴이면 멈춘다).</summary>
    protected void Dash(float velocityX, float time)
    {
        dashVelocity = new Vector2(velocityX, 0f);
        dashTimer = time;
    }

    protected void StopDash() => dashTimer = 0f;
    protected bool Dashing => dashTimer > 0f;

    /// <summary>뛰어오른다 (뒤로 물러나기, 주인공 넘기).</summary>
    protected void Leap(Vector2 velocity)
    {
        dashTimer = 0f;
        rb.linearVelocity = velocity;
    }

    protected bool Grounded => Mathf.Abs(rb.linearVelocity.y) < 0.05f;

    /// <summary>앞이 낭떠러지나 벽이 아니면 걷는다.</summary>
    protected bool Walk(int dir, float speed)
    {
        Bounds b = self.Col.bounds;
        Vector2 front = new(b.center.x + dir * (b.extents.x + 0.25f), b.min.y + 0.1f);
        if (!Physics2D.Raycast(front, Vector2.down, 0.8f, Layers.GroundMask).collider) return false;
        if (self.Motor.WallDistance(dir, Layers.GroundMask, 0.3f) < 0.15f) return false;
        self.Motor.Walk(dir * speed);
        return true;
    }

    /// <summary>주인공과의 거리를 [min, max] 안으로 맞춘다.</summary>
    protected void KeepDistance(float min, float max, float speed)
    {
        float d = DistToPlayer;
        if (d > max) Walk(DirToPlayer, speed);
        else if (d < min) Walk(-DirToPlayer, speed);
    }

    /// <summary>근접 공격: 주인공이 닿는 거리면 방패 판정(가드, 패링, 피격)으로 넘긴다.</summary>
    protected DefenseResult? MeleeHit(float reach, DebuffDef payload, float height = 1.6f)
    {
        var p = Player;
        Vector2 me = Center;
        int dir = DirToPlayer;
        Effects.Slash(me, new Vector2(dir, 0f), reach * 0.7f, 110f, 0.25f, new Color(1f, 0.45f, 0.35f, 0.8f), 0.1f);
        if (!p) return null;
        Vector2 to = (Vector2)p.Col.bounds.center - me;
        if (Mathf.Abs(to.x) > reach || Mathf.Abs(to.y) > height) return null;
        return p.Shield.ReceiveAttack(new EnemyAttack { origin = me, projectile = false, source = self, payload = payload });
    }

    /// <summary>주인공 쪽(각도 offsetDeg만큼 틀어서)으로 투사체.</summary>
    protected void Shoot(float offsetDeg, float speed, DebuffDef payload, Color color, int reflectedDamage = 3)
    {
        var p = Player;
        if (!p) return;
        Vector2 me = Center + new Vector2(DirToPlayer * 0.4f, 0.2f);
        Vector2 dir = ((Vector2)p.Col.bounds.center - me).normalized;
        dir = Quaternion.Euler(0f, 0f, offsetDeg) * dir;
        Projectile.Fire(me, dir * speed, self, reflectedDamage, payload, color);
    }

    protected void Say(string line, float life = 2.2f)
    {
        if (!string.IsNullOrEmpty(line) && Alive) EnemyBarks.Say(self, line, lineColor, life, 0.27f);
    }

    public void SayIntro() => Say(introLine, 2.6f);

    /// <summary>동료가 쓰러졌다: 강해진다.</summary>
    public virtual void Enrage()
    {
        if (enraged || !Alive) return;
        enraged = true;
        Say(enrageLine, 2.4f);
        Effects.CircleWave(Center, 2.2f, new Color(1f, 0.35f, 0.25f, 0.9f), 0.35f);
        CameraRig.Shake(0.2f, 0.2f);
    }

    protected virtual void OnDied()
    {
        fighting = false;
        // 몸(콜라이더)은 이미 꺼져 있으므로 자리로 띄운다
        if (!string.IsNullOrEmpty(deathLine))
            WorldText.Say(deathLine, (Vector2)transform.position + Vector2.up * 1.6f, lineColor, 2.6f, 0.27f);
        CameraRig.ScreenFlash(0.8f);
        CameraRig.HitStop(0.2f, true);
        if (group) group.OnBossDied(this);
    }
}
