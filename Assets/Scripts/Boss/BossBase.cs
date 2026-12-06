using System.Collections;
using UnityEngine;

/// <summary>
/// 수장 한 명의 바탕: 몸(Enemy: 피격, 체력, 날림)은 그대로 쓰고, 행동만 수장마다 다르게 만든다.
/// - 차례(BossGroup)를 잡았을 때만 패턴(Pattern)을 쓰고, 기다리는 동안은 IdleMove로 자리를 잡는다.
/// - 패턴은 예고(몸이 노랗게) → 공격 → 쉼. 예고는 패링 스턴이나 압사로만 끊긴다 (평범한 평타로는 끊기지 않는다).
/// - 동료가 쓰러지면 강해진다(Enrage): 쉼과 예고가 짧아지고, 수장마다 패턴이 하나 늘어난다.
/// - 근접 패턴의 예고는 적 앞의 괄호(AttackBrace)로 보이고, 끝나면 노랗게 번쩍인 뒤 strikeDelay 뒤에 들어간다 (잡몹과 같다).
/// - 압사는 한 번만 크게 먹힌다: 버틴 뒤 crushImmuneTime 동안 돌진에 휘말리지 않고, 휘청임이 풀리면 주인공 머리 위로 뛰어넘어 빠져나간다.
/// - 속도가 붙은 관성 돌진이 정면으로 오면, 패턴 중이 아닐 때 확률로 머리 위로 뛰어넘어 피한다.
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
    [Tooltip("근접: 패링 타이밍(괄호가 노랗게 번쩍임)부터 실제 판정까지")]
    public float strikeDelay = 0.2f;

    [Header("돌진에 대한 반응")]
    [Tooltip("압사를 버틴 뒤 이 시간 동안 돌진에 휘말리지 않는다")]
    public float crushImmuneTime = 3f;
    [Tooltip("관성 돌진을 뛰어넘어 피할 확률 (패턴 중이 아닐 때)")]
    [Range(0, 1)] public float chargeDodgeChance = 0.6f;
    public float chargeDodgeCooldown = 2.5f;
    [Tooltip("주인공 머리 위로 뛰어넘는 속도 (주인공 쪽, 위)")]
    public Vector2 vaultVelocity = new(7.5f, 15f);

    protected Enemy self;
    protected Rigidbody2D rb;
    protected BossGroup group;
    protected bool enraged, fighting;
    float cd, dashTimer, dodgeTimer;
    Vector2 dashVelocity;
    AttackBrace brace;
    Coroutine escape;

    public bool Alive => self && self.Alive;
    public bool Enraged => enraged;
    public bool Acting { get; private set; }
    /// <summary>지금 그릴 자세 그림 이름 (EnemySpriteView가 읽는다). 패턴마다 정하고, 비우면 상태로 고른다.</summary>
    public string PoseHint { get; protected set; }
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
        brace = AttackBrace.For(self);
    }

    protected virtual void Start()
    {
        self.Health.Died += OnDied;
        self.Crushed += OnCrushed;
    }

    protected virtual void OnDestroy()
    {
        if (self && self.Health) self.Health.Died -= OnDied;
        if (self) self.Crushed -= OnCrushed;
    }

    /// <summary>압사를 버텼다: 한동안 돌진에 휘말리지 않고, 휘청임이 풀리면 머리 위로 뛰어넘어 빠져나간다.</summary>
    protected virtual void OnCrushed()
    {
        self.plowImmuneUntil = Time.time + crushImmuneTime;
        if (brace) brace.Hide();
        if (escape != null) StopCoroutine(escape);
        escape = StartCoroutine(EscapeAfterCrush());
    }

    IEnumerator EscapeAfterCrush()
    {
        // 휘청이다가 (Enemy.Crush의 스턴) 땅에 서면 주인공을 뛰어넘어 벽에서 빠져나온다
        yield return null;
        for (float t = 0f; t < 2f && Alive && (self.Stunned || !Grounded); t += Time.deltaTime) yield return null;
        if (Alive && Player && DistToPlayer < 4.5f && Grounded) Vault();
        escape = null;
    }

    /// <summary>주인공 머리 위로 뛰어넘는다 (넘는 동안은 돌진에 휘말리지 않는다).</summary>
    protected void Vault()
    {
        Leap(new Vector2(DirToPlayer * vaultVelocity.x, vaultVelocity.y));
        self.plowImmuneUntil = Mathf.Max(self.plowImmuneUntil, Time.time + 1f);
        Effects.Dust(new Vector2(transform.position.x, self.Col.bounds.min.y), 0.6f, new Color(0.5f, 0.47f, 0.4f, 0.7f));
    }

    /// <summary>속도가 붙은 관성 돌진이 정면에서 다가온다.</summary>
    protected bool ChargeIncoming(float within = 5f)
    {
        var p = Player;
        if (!p || p.State != PlayerState.Charge || p.Charge.ChargeLevel < 0.35f) return false;
        int toMe = transform.position.x > p.transform.position.x ? 1 : -1;
        float d = DistToPlayer;
        return Mathf.Sign(p.Rb.linearVelocity.x) == toMe && d < within && d > 1.2f;
    }

    /// <summary>관성 돌진을 피할 수 있는 상태인가 (벽에 매달린 수장 등은 false로 덮어쓴다).</summary>
    protected virtual bool CanDodge => Grounded;

    protected virtual void Update()
    {
        if (dodgeTimer > 0f) dodgeTimer -= Time.deltaTime;
        if (!fighting || !Alive || Acting || !self.CanAct || !CanDodge || dodgeTimer > 0f || self.PlowImmune) return;
        if (!ChargeIncoming()) return;
        dodgeTimer = chargeDodgeCooldown;
        if (Random.value < chargeDodgeChance) Vault();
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
                    PoseHint = null;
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

    /// <summary>
    /// 예고: 몸이 점점 노랗게 달아오른다. 끊기면(Ok가 아니게 되면) false.
    /// melee면 적 앞에 괄호가 회색 → 빨강으로 요동치고, 끝나면 노랗게 번쩍인 뒤(패링 타이밍) strikeDelay를 더 기다린다.
    /// </summary>
    protected IEnumerator Telegraph(float time, System.Action<bool> done, bool melee = false)
    {
        float t = 0f;
        while (t < time)
        {
            if (!Ok) { CancelTelegraph(); done(false); yield break; }
            if (Player) self.FacingX = DirToPlayer;
            t += Time.deltaTime;
            self.telegraph = Mathf.Clamp01(t / time);
            if (melee && brace) brace.Wind(self.telegraph, DirToPlayer);
            yield return null;
        }
        if (melee && strikeDelay > 0f)
        {
            // 패링 타이밍: 사람이 보고 누르는 시간만큼 뒤에 공격이 들어간다
            if (brace) brace.Cue(strikeDelay, DirToPlayer);
            self.telegraph = 1f;
            for (float c = 0f; c < strikeDelay; c += Time.deltaTime)
            {
                if (!Ok) { CancelTelegraph(); done(false); yield break; }
                yield return null;
            }
        }
        self.telegraph = 0f;
        if (brace) brace.Hide();
        done(true);
    }

    void CancelTelegraph()
    {
        self.telegraph = 0f;
        if (brace) brace.Hide();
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

    /// <summary>target(발 위치)에 떨어지도록 포물선으로 뛴다. 최고점은 둘 중 높은 쪽보다 arc만큼 위.</summary>
    protected void JumpTo(Vector2 target, float arc = 1.2f)
    {
        float g = Mathf.Abs(Physics2D.gravity.y * rb.gravityScale);
        if (g < 0.01f) return;
        Vector2 feet = new(transform.position.x, self.Col.bounds.min.y);
        float apex = Mathf.Max(feet.y, target.y) + arc;
        float up = apex - feet.y, down = apex - target.y;
        float vy = Mathf.Sqrt(2f * g * up);
        float time = vy / g + Mathf.Sqrt(2f * down / g);
        Leap(new Vector2((target.x - feet.x) / Mathf.Max(0.2f, time), vy));
    }

    /// <summary>아레나의 발판 (BossGroup이 들고 있다). 없으면 빈 배열.</summary>
    protected BossGroup.Platform[] Platforms => group && group.platforms != null ? group.platforms : System.Array.Empty<BossGroup.Platform>();

    /// <summary>지금 발판 위에 서 있는가.</summary>
    protected bool OnPlatform(out BossGroup.Platform on)
    {
        float feet = self.Col.bounds.min.y;
        foreach (var p in Platforms)
            if (Mathf.Abs(feet - p.top) < 0.25f && Mathf.Abs(transform.position.x - p.x) <= p.halfWidth + 0.1f) { on = p; return true; }
        on = default;
        return false;
    }

    /// <summary>주인공에게서 먼 쪽의, 지금 서 있지 않은 발판 (없으면 false).</summary>
    protected bool FarPlatform(out BossGroup.Platform best)
    {
        best = default;
        bool found = false, onOne = OnPlatform(out var cur);
        float bestScore = float.NegativeInfinity;
        float px = Player ? Player.transform.position.x : transform.position.x;
        foreach (var p in Platforms)
        {
            if (onOne && Mathf.Approximately(p.x, cur.x)) continue;
            float score = Mathf.Abs(p.x - px) - Mathf.Abs(p.x - transform.position.x) * 0.4f;
            if (score > bestScore) { bestScore = score; best = p; found = true; }
        }
        return found;
    }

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
    protected void Shoot(float offsetDeg, float speed, DebuffDef payload, Color color, int reflectedDamage = 3, string art = null)
    {
        var p = Player;
        if (!p) return;
        Vector2 me = Center + new Vector2(DirToPlayer * 0.4f, 0.2f);
        Vector2 dir = ((Vector2)p.Col.bounds.center - me).normalized;
        dir = Quaternion.Euler(0f, 0f, offsetDeg) * dir;
        Projectile.Fire(me, dir * speed, self, reflectedDamage, payload, color, art);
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
