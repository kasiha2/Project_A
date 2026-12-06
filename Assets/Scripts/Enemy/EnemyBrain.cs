using UnityEngine;

/// <summary>
/// 적 AI의 큰 흐름: 순찰 → 발견 → 교전. 교전 중의 공격 예고 → 공격 → 쿨다운은 EnemyAttacker가 맡는다.
/// 수치는 Enemy.data(EnemyData)에서 읽는다.
/// - 순찰(Patrol): 시작 위치를 중심으로 좌우로 오간다 (반지름 0이면 제자리를 지킨다). 교전을 놓치면 여기로 돌아온다.
/// - 발견(Notice): 주인공이 감지 범위에 들어오면 머리 위에 '!'를 띄우고 잠깐 멈칫한다 (플레이어에게 반응할 틈).
/// - 교전(Engage): 근접은 멈춤 거리까지 다가가고, 원거리는 제자리에서 쏜다. 멀어지면 놓친다.
/// 낭떠러지와 벽 앞에서는 걸음을 멈춘다. 맞거나 밀리거나 스턴되면 스스로 움직이지 않는다.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class EnemyBrain : MonoBehaviour
{
    public enum Mode { Patrol, Notice, Engage }

    [Tooltip("처음부터 주인공을 알아챈 채 달려든다 (현상금 표식으로 스폰된 잡몹). 놓치지 않는다")]
    public bool startAlerted;
    [Tooltip("0 이상이면 데이터 대신 이 감지 거리를 쓴다 (배치마다 다르게)")]
    public float detectRangeOverride = -1f;
    [Tooltip("0 이상이면 데이터 대신 이 순찰 반지름을 쓴다 (배치마다 다르게)")]
    public float patrolRadiusOverride = -1f;
    [Tooltip("교전해도 다가오지 않고 제자리를 지킨다 (방패 연습처럼 자리가 정해진 배치)")]
    public bool holdGround;

    public Mode Current { get; private set; } = Mode.Patrol;

    /// <summary>순찰 중에 주인공을 발견한 순간 ('!'). 대사(EnemyBarks)가 듣는다.</summary>
    public event System.Action Noticed;

    Enemy self;
    EnemyAttacker attacker;
    EnemyData d;
    float homeX, timer, pauseTimer;
    int patrolDir = 1;

    float DetectRange => detectRangeOverride >= 0f ? detectRangeOverride : d.detectRange;
    float PatrolRadius => patrolRadiusOverride >= 0f ? patrolRadiusOverride : d.patrolRadius;

    void Awake()
    {
        self = GetComponent<Enemy>();
        attacker = GetComponent<EnemyAttacker>();
        d = self.data ? self.data : ScriptableObject.CreateInstance<EnemyData>();
        homeX = transform.position.x;
        patrolDir = Random.value < 0.5f ? 1 : -1;
        var player = PlayerController.Current;
        if (player) self.FacingX = player.transform.position.x > homeX ? 1 : -1; // 처음에는 주인공 쪽(시작 지점 쪽)을 본다
        if (startAlerted) Current = Mode.Engage;
        if (attacker) attacker.Allowed = Current == Mode.Engage;
    }

    void Start() => self.Health.Died += OnDied;

    void OnDestroy()
    {
        if (self && self.Health) self.Health.Died -= OnDied;
    }

    /// <summary>쓰러지면 순찰부터 다시 (제자리에서 다시 나타나는 적).</summary>
    void OnDied() => SetMode(startAlerted ? Mode.Engage : Mode.Patrol);

    /// <summary>바로 교전을 시작한다 (공격을 받았을 때 등).</summary>
    public void Alert()
    {
        if (Current == Mode.Patrol) SetMode(Mode.Engage);
    }

    void SetMode(Mode m)
    {
        Current = m;
        if (attacker) attacker.Allowed = m == Mode.Engage;
    }

    // ── 판단 (매 프레임) ──
    void Update()
    {
        var p = PlayerController.Current;
        if (!p || !self.Alive) return;
        Vector2 to = (Vector2)p.Col.bounds.center - (Vector2)self.Col.bounds.center;
        // 발견하고 나면 주인공 쪽을 본다 (방패를 든 적은 이쪽으로 방패를 돌린다). 맞거나 스턴 중에는 돌아서지 못한다
        if (Current != Mode.Patrol && self.CanAct && Mathf.Abs(to.x) > 0.1f && !self.FacingLocked) self.FacingX = to.x > 0f ? 1 : -1;

        switch (Current)
        {
            case Mode.Patrol:
                if (Mathf.Abs(to.x) <= DetectRange && Mathf.Abs(to.y) <= d.detectHeight)
                {
                    SetMode(Mode.Notice);
                    timer = d.noticeTime;
                    WorldText.Say("!", (Vector2)self.Col.bounds.center + new Vector2(0f, self.Col.bounds.extents.y + 0.6f),
                        new Color(1f, 0.85f, 0.3f), Mathf.Max(0.4f, d.noticeTime + 0.2f));
                    Noticed?.Invoke();
                }
                break;
            case Mode.Notice:
                timer -= Time.deltaTime;
                if (timer <= 0f) SetMode(Mode.Engage);
                break;
            case Mode.Engage:
                if (!startAlerted && (Mathf.Abs(to.x) > d.loseRange || Mathf.Abs(to.y) > d.detectHeight * 2f))
                    SetMode(Mode.Patrol); // 놓쳤다: 시작 위치 쪽으로 돌아가며 순찰
                break;
        }
    }

    // ── 이동 (물리 스텝) ──
    void FixedUpdate()
    {
        var p = PlayerController.Current;
        if (!p || !self.CanAct || (attacker && attacker.Winding)) return;
        float dt = Time.fixedDeltaTime;

        switch (Current)
        {
            case Mode.Patrol:
                Patrol(dt);
                break;
            case Mode.Engage:
                if (d.chaseSpeed <= 0f || holdGround) break;
                float dx = p.transform.position.x - transform.position.x;
                if (Mathf.Abs(dx) > d.stopRange) TryWalk((int)Mathf.Sign(dx), d.chaseSpeed);
                break;
        }
    }

    void Patrol(float dt)
    {
        float radius = PatrolRadius;
        float x = transform.position.x;
        // 교전을 놓친 뒤 순찰 범위 밖이면 먼저 돌아온다
        if (Mathf.Abs(x - homeX) > radius + 0.3f)
        {
            TryWalk(x < homeX ? 1 : -1, d.patrolSpeed);
            return;
        }
        if (radius <= 0f) return;
        if (pauseTimer > 0f) { pauseTimer -= dt; return; }
        float target = homeX + patrolDir * radius;
        if ((target - x) * patrolDir <= 0.05f || !TryWalk(patrolDir, d.patrolSpeed))
        {
            patrolDir = -patrolDir; // 끝에 닿았거나 막혔다: 잠깐 쉬고 돌아선다
            pauseTimer = d.patrolPause;
        }
    }

    /// <summary>앞이 낭떠러지나 벽이 아니면 걷는다. 걸었으면 true.</summary>
    bool TryWalk(int dir, float speed)
    {
        Bounds b = self.Col.bounds;
        Vector2 front = new(b.center.x + dir * (b.extents.x + 0.25f), b.min.y + 0.1f);
        bool ground = Physics2D.Raycast(front, Vector2.down, 0.8f, Layers.GroundMask).collider;
        if (!ground) return false;
        if (self.Motor.WallDistance(dir, Layers.GroundMask, 0.3f) < 0.15f) return false;
        self.Motor.Walk(dir * speed);
        if (!self.FacingLocked) self.FacingX = dir;
        return true;
    }
}
