using UnityEngine;

/// <summary>
/// 약탈 도둑 (엘리트). EnemyAttacker(근접, payload = 약탈)와 함께 쓴다.
/// - Hunting: 주인공에게 다가가 장비를 노린다.
/// - 훔치면 보따리를 등에 메고, 주인공이 가까이 오면 잠깐 뒤(reactionDelay) 반대쪽으로 도망친다.
///   멀리 떨어지면(또는 화면 끝이면) 주인공 쪽을 보며 조롱한다(Taunting). 화면 밖으로는 나가지 않는다.
/// - 도망칠 쪽이 막다른 길(넘을 수 없는 벽, 낭떠러지)이면 Cornered: 벌벌 떨며 목숨을 구걸하고,
///   주인공이 가까이 오면 마지막 발악으로 연막(실명)을 한 번 던진다.
/// - 처치하면 보따리를 떨어뜨린다. 방패를 훔쳤다면(도끼가 있으면) 던진 도끼에 맞아 넘어지며 떨어뜨린다.
/// </summary>
[RequireComponent(typeof(Enemy), typeof(EnemyAttacker))]
public class EnemyThief : MonoBehaviour, ILootCarrier
{
    public enum Mode { Hunting, Fleeing, Taunting, Cornered }

    public float detectRange = 12f;
    public float chaseSpeed = 4.2f;
    [Tooltip("주인공 걷기(4)보다 조금 빠르다. 관성 돌진(최대 12)이면 따라잡는다")]
    public float fleeSpeed = 5.2f;
    [Tooltip("주인공이 이 거리 안으로 오면 도망친다")]
    public float fleeTriggerDistance = 6.5f;
    [Tooltip("주인공이 다가온 뒤 도망치기 시작할 때까지 (놀리듯 늦게 반응)")]
    public float reactionDelay = 0.35f;
    [Tooltip("화면 가장자리에서 이만큼 안쪽까지만 도망친다")]
    public float screenMargin = 1.2f;
    [Tooltip("이 높이까지의 턱은 뛰어넘는다. 더 높은 벽은 막다른 길")]
    public float hopHeight = 1.1f;
    public float hopVelocity = 9f;
    [Tooltip("궁지에 몰렸을 때 던지는 연막")]
    public BlindDef smokeDef;
    public float smokeRange = 2.8f;
    public float tripStunTime = 1.5f;

    static readonly string[] TauntLines = { "느려 터졌군!", "이거 찾나?", "여기까지 와 보시지!", "무거워서 못 따라오지?" };
    static readonly string[] PleadLines = { "살, 살려 줘…! 돌려줄게!", "오지 마…! 오지 말라고!", "잘못했어, 제발…!" };

    public Mode Current { get; private set; } = Mode.Hunting;
    public bool Carrying => carried != null && !carried.Removed;

    Enemy self;
    EnemyAttacker attacker;
    LootDebuff carried;
    SpriteRenderer sack;
    float reaction = -1f, talkTimer, t;
    bool smokeUsed;

    void Awake()
    {
        self = GetComponent<Enemy>();
        attacker = GetComponent<EnemyAttacker>();
    }

    // 다른 컴포넌트의 Awake가 끝난 뒤에 구독한다 (Awake 순서는 정해져 있지 않다)
    void Start()
    {
        self.Hit += OnHit;
        GetComponent<EnemyHealth>().Died += OnDied;
    }

    void OnDestroy()
    {
        if (!self) return;
        self.Hit -= OnHit;
        var h = GetComponent<EnemyHealth>();
        if (h) h.Died -= OnDied;
    }

    /// <summary>LootDebuff가 장비를 빼앗는 데 성공했다.</summary>
    public void OnStole(LootDebuff loot)
    {
        carried = loot;
        attacker.enabled = false;
        smokeUsed = false;
        Current = Mode.Fleeing;
        if (!sack)
        {
            sack = PropArt.Spawn("bundle", Vector2.zero, new Vector2(0.55f, 0.5f), new Color(0.6f, 0.45f, 0.25f), 6); // 보따리 그림 (17)
            sack.name = "LootSack";
            sack.transform.SetParent(transform, false);
        }
        sack.enabled = true;
        Say("헤헤, 이건 내 거다!");
    }

    void FixedUpdate()
    {
        var p = PlayerController.Current;
        if (!p || !self.Alive) return;
        if (carried != null && carried.Removed) EndCarry(); // 보따리를 주웠거나 초기화됨
        if (!self.CanAct) return;

        float dx = p.transform.position.x - transform.position.x;
        float dist = Mathf.Abs(dx);
        var motor = self.Motor;

        if (!Carrying)
        {
            Current = Mode.Hunting;
            if (dist < detectRange && dist > 1.3f && !attacker.Winding) motor.Walk(Mathf.Sign(dx) * chaseSpeed);
            return;
        }

        int away = dx > 0f ? -1 : 1;
        if (DeadEnd(away, p.groundMask))
        {
            if (Current != Mode.Cornered) { Current = Mode.Cornered; talkTimer = 0f; }
            if (!smokeUsed && dist < smokeRange && smokeDef)
            {
                // 마지막 발악: 연막 (방패로 막을 수 있다)
                smokeUsed = true;
                Vector2 me = self.Col.bounds.center;
                Projectile.Fire(me, ((Vector2)p.Col.bounds.center - me).normalized * 10f, self, 0, smokeDef, new Color(0.2f, 0.2f, 0.22f), "smoke_bomb");
                Say("오, 오지 마!");
            }
            return;
        }

        if (dist < fleeTriggerDistance && !AtScreenEdge(away))
        {
            // reaction: -1 = 아직 눈치채지 못함, 0보다 크면 반응 지연 중, 0 = 도망치는 중
            if (reaction < 0f) reaction = reactionDelay;
            if (reaction > 0f)
            {
                reaction = Mathf.Max(0f, reaction - Time.fixedDeltaTime);
                if (reaction > 0f) { Current = Mode.Taunting; return; }
            }
            Current = Mode.Fleeing;
            motor.Walk(away * fleeSpeed, 60f);
            HopLowLedge(away, p.groundMask);
        }
        else
        {
            reaction = -1f;
            Current = Mode.Taunting;
        }
    }

    /// <summary>도망칠 쪽이 막다른 길인가: 넘을 수 없는 벽(부서지는 벽 포함) 또는 낭떠러지.</summary>
    bool DeadEnd(int dir, LayerMask ground)
    {
        Bounds b = self.Col.bounds;
        float wall = self.Motor.WallDistance(dir, ground, 0.9f, out Collider2D w);
        if (w && wall < 0.9f && w.bounds.max.y - b.min.y > hopHeight) return true;
        Vector2 probe = new(b.center.x + dir * (b.extents.x + 0.5f), b.min.y + 0.2f);
        int n = Phys.Raycast(probe, Vector2.down, 2.2f, ground);
        for (int i = 0; i < n; i++)
            if (!Phys.Hits[i].collider.usedByEffector) return false;
        return true; // 발 디딜 곳이 없다
    }

    void HopLowLedge(int dir, LayerMask ground)
    {
        Bounds b = self.Col.bounds;
        float wall = self.Motor.WallDistance(dir, ground, 0.5f, out Collider2D w);
        if (w && wall < 0.5f && w.bounds.max.y - b.min.y <= hopHeight && self.Motor.Grounded) self.Motor.Hop(hopVelocity);
    }

    bool AtScreenEdge(int dir)
    {
        var cam = Camera.main;
        if (!cam) return false;
        float halfW = cam.orthographicSize * cam.aspect;
        float edge = cam.transform.position.x + dir * (halfW - screenMargin);
        return (edge - transform.position.x) * dir <= 0f;
    }

    void Update()
    {
        t += Time.deltaTime;
        var view = self.View;
        if (sack) sack.transform.localPosition = new Vector3(-0.35f, 0.25f + (Current == Mode.Taunting ? 0.06f * Mathf.Sin(t * 10f) : 0f), 0f);
        if (!Carrying) { view.bodyOffset = Vector2.zero; return; }

        talkTimer -= Time.deltaTime;
        switch (Current)
        {
            case Mode.Taunting:
                view.bodyOffset = new Vector2(0f, Mathf.Abs(Mathf.Sin(t * 8f)) * 0.12f); // 깡충거리며 놀린다
                if (talkTimer <= 0f) { Say(TauntLines[Random.Range(0, TauntLines.Length)]); talkTimer = 2.8f; }
                break;
            case Mode.Cornered:
                view.bodyOffset = new Vector2(Random.Range(-0.05f, 0.05f), 0f); // 벌벌 떤다
                if (talkTimer <= 0f) { Say(PleadLines[Random.Range(0, PleadLines.Length)]); talkTimer = 3f; }
                break;
            default:
                view.bodyOffset = Vector2.zero;
                break;
        }
    }

    void OnHit(HitInfo hit)
    {
        // 방패를 훔친 도둑은 던진 도끼에 맞으면 넘어지며 보따리를 떨어뜨린다
        if (Carrying && hit.type == HitType.Axe && carried.Stolen == Gear.Shield)
        {
            DropBundle();
            self.Stun(tripStunTime);
            Say("으악!");
        }
    }

    void OnDied()
    {
        if (Carrying) DropBundle();
    }

    void DropBundle()
    {
        var p = PlayerController.Current;
        LootBundle.Drop(self.Col.bounds.center, carried, p ? p.groundMask : Layers.GroundMask);
        EndCarry();
    }

    void EndCarry()
    {
        carried = null;
        if (sack) sack.enabled = false;
        attacker.enabled = true;
        Current = Mode.Hunting;
    }

    void Say(string line) =>
        WorldText.Say(line, Vector2.zero, new Color(1f, 0.95f, 0.8f), 1.8f, 0.24f, transform, new Vector2(0f, self.Col.bounds.extents.y + 0.5f));
}
