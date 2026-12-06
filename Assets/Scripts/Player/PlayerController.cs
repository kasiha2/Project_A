using UnityEngine;

public enum PlayerState { Idle, Move, Charge, SuperJumpCharge, Attack, Throw, Pull, AxeDash, WallStick, WallExit, LedgeClimb, Slam, Sealed }

/// <summary>
/// 중갑 기사의 중심: 상태 머신과 기능 컴포넌트 연결, 행동 시작 판단, 리스폰.
/// 기능은 컴포넌트마다 나뉘어 있다.
/// - PlayerInput: 입력 / PlayerMotor: 이동, 점프, 착지 / PlayerPlow: 돌진에 휘말린 적
/// - PlayerCharge: 관성 돌진 / PlayerMelee: 평타 / PlayerSlam: 내려찍기, 착지 충격파
/// - PlayerAxeSkills: 도끼 던지기, E 발판 오르기, Q 도끼 돌진 / PlayerWallStick: 벽 박힘, 가장자리 잡기
/// - PlayerShield: 대방패 / PlayerView: 외형 / DebuffManager: 봉인 디버프와 게임오버
/// 행동 제한(방패 가드, 디버프)은 Modifiers(IPlayerModifier)로 건다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(PlayerInput))]
[RequireComponent(typeof(PlayerMotor), typeof(PlayerPlow), typeof(PlayerCharge))]
[RequireComponent(typeof(PlayerMelee), typeof(PlayerSlam), typeof(PlayerAxeSkills))]
[RequireComponent(typeof(PlayerWallStick), typeof(PlayerShield), typeof(PlayerView))]
[RequireComponent(typeof(DebuffManager))]
public class PlayerController : MonoBehaviour
{
    /// <summary>지금 씬의 주인공 (적 AI 등이 매번 찾지 않도록).</summary>
    public static PlayerController Current { get; private set; }

    [Header("References")]
    public Transform visual;
    public Transform hand;
    public SpriteRenderer body;
    public Axe axe;
    public LayerMask groundMask;
    public LayerMask hittableMask;

    [Header("Respawn")]
    public float killY = -12f;
    public Vector3 respawnPoint;

    public PlayerState State { get; private set; }
    [System.NonSerialized] public float stateTimer;
    public int Facing { get; private set; } = 1;

    public PlayerInput Input { get; private set; }
    public PlayerMotor Motor { get; private set; }
    public PlayerPlow Plow { get; private set; }
    public PlayerCharge Charge { get; private set; }
    public PlayerMelee Melee { get; private set; }
    public PlayerSlam Slam { get; private set; }
    public PlayerAxeSkills AxeSkills { get; private set; }
    public PlayerWallStick WallStick { get; private set; }
    public PlayerShield Shield { get; private set; }
    public PlayerView View { get; private set; }
    public DebuffManager Debuffs { get; private set; }
    public Rigidbody2D Rb { get; private set; }
    public Collider2D Col { get; private set; }
    public PlayerModifiers Modifiers { get; } = new();
    public PlayerEquipment Equipment { get; } = new();

    public LayerMask EnemyMask => hittableMask & ~groundMask;
    public bool Grounded => Motor.Grounded;
    public bool InControl => State == PlayerState.Idle || State == PlayerState.Move;
    /// <summary>마우스 쪽을 바라보는가 (조준 모드, 또는 마우스 조준으로 가드 중).</summary>
    public bool LooksAtAim => Input.AimMode || (Shield.Guarding && Input.Aiming);

    void Awake()
    {
        Current = this;
        Input = GetComponent<PlayerInput>();
        Motor = GetComponent<PlayerMotor>();
        Plow = GetComponent<PlayerPlow>();
        Charge = GetComponent<PlayerCharge>();
        Melee = GetComponent<PlayerMelee>();
        Slam = GetComponent<PlayerSlam>();
        AxeSkills = GetComponent<PlayerAxeSkills>();
        WallStick = GetComponent<PlayerWallStick>();
        Shield = GetComponent<PlayerShield>();
        View = GetComponent<PlayerView>();
        Debuffs = GetComponent<DebuffManager>();
        Rb = GetComponent<Rigidbody2D>();
        Col = GetComponent<Collider2D>();
        // 스프라이트 외형: 씬을 다시 만들지 않아도 붙는다 (HeroSprites 에셋이 없으면 스스로 꺼진다)
        if (!GetComponent<PlayerSpriteView>()) gameObject.AddComponent<PlayerSpriteView>();
        respawnPoint = transform.position;
    }

    void Start() => PlayerProgress.ApplyUpgrades(this); // 헌금함에서 받은 강화

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    public void SetState(PlayerState s)
    {
        State = s;
        stateTimer = 0f;
    }

    public void SetFacing(int dir)
    {
        if (dir != 0) Facing = dir;
    }

    void Update()
    {
        Input.Read();
        // 조준 모드와 가드 중에는 마우스 쪽을 바라본다 (이동/점프 중에도)
        if (LooksAtAim && InControl)
        {
            float ax = Input.AimPoint.x - transform.position.x;
            if (Mathf.Abs(ax) > 0.1f) SetFacing(ax > 0f ? 1 : -1);
        }
        View.Tick();
    }

    void LateUpdate() => View.LateTick();

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Motor.BeginStep(dt);
        Shield.Tick(dt);
        Charge.TrackRelease();
        if (Input.UseItemPressed && State != PlayerState.Sealed) PlayerProgress.UseCharm(this); // G: 정화 부적

        switch (State)
        {
            case PlayerState.Idle:
            case PlayerState.Move:
                Motor.Locomotion(dt);
                TryStartActions();
                break;
            case PlayerState.Charge: Charge.Tick(dt); break;
            case PlayerState.SuperJumpCharge: Motor.SuperJumpTick(dt); break;
            case PlayerState.Attack: Melee.Tick(dt); break;
            case PlayerState.Throw: AxeSkills.ThrowTick(dt); break;
            case PlayerState.Pull: AxeSkills.PullTick(dt); break;
            case PlayerState.AxeDash: AxeSkills.DashTick(dt); break;
            case PlayerState.WallStick: WallStick.StickTick(dt); break;
            case PlayerState.WallExit: WallStick.ExitTick(dt); break;
            case PlayerState.LedgeClimb: WallStick.ClimbTick(dt); break;
            case PlayerState.Slam: Slam.Tick(dt); break;
            case PlayerState.Sealed: Rb.linearVelocity = Vector2.zero; break;
        }
        Slam.StepOffEnemies(); // 적 머리 위에 얹혔으면 밀어내고 내려선다
        Debuffs.FixedTick(dt); // 족쇄 사슬 당김, 몸부림 등 (이동이 끝난 뒤)

        chargeHeldBefore = Input.ChargeHeld;
        Input.ConsumeLatches();
        Plow.AfterStep(State);
        if (transform.position.y < killY) Respawn();
    }

    /// <summary>서 있거나 걷는 중: 입력에 따라 행동을 시작한다. 막힌 행동(Modifiers)은 건너뛴다.</summary>
    void TryStartActions()
    {
        var m = Modifiers;
        DenyBlockedInputs(Input.ChargeHeld && !chargeHeldBefore);
        if (Input.SwitchPressed && m.Allows(PlayerAction.ShieldSwitch)) { Shield.StartSwitch(); return; }
        if (Input.SlamPressed && !Grounded && m.Allows(PlayerAction.Slam)) { Slam.Begin(); return; }
        if (Input.AttackBuffered && m.Allows(PlayerAction.Attack)) { Melee.StartAttack(0); return; }
        if (Input.RecallPressed && axe.State != AxeState.Held && !Interactable.TryInteractNear(this))
        {
            axe.Recall(); // F: 날아가는 중, 벽, 바닥, 방패에 박힌 도끼 모두 한 번에 돌아온다
            return;
        }
        if (Input.RecallPressed && Interactable.TryInteractNear(this)) return;
        if (Input.ThrowPressed && m.Allows(PlayerAction.Throw))
        {
            if (axe.State == AxeState.Held) AxeSkills.StartThrow();
            else axe.Recall();
            return;
        }
        if (m.Allows(PlayerAction.AxeSkill) && axe.StuckInShield && Input.DashPressed) { AxeSkills.StartDash(); return; }
        if (m.Allows(PlayerAction.AxeSkill) && axe.IsStuckInWall)
        {
            // E(발판 서기)는 사슬에 관절이 있으면 쓸 수 없다 (Q로 관절까지 날아가야 한다).
            // 바닥/천장에 박힌 도끼에는 E, Q가 반응하지 않는다 (벽에 박힌 도끼만 발판과 돌진 대상이 된다)
            if (Input.PullPressed && axe.JointCount == 0) { AxeSkills.StartPull(); return; }
            if (Input.DashPressed) { AxeSkills.StartDash(); return; }
        }
        if (Input.ChargeHeld && Grounded && Input.Move != 0f && m.Allows(PlayerAction.Charge) && Charge.CanBegin) Charge.Begin();
    }

    bool chargeHeldBefore;

    /// <summary>
    /// 눌렀는데 막혀 있는 행동 (디버프, 가드): 아무 일도 안 일어나는 버튼이 없게 몸이 움찔한다 (桜井 #104).
    /// 평타는 무장 봉쇄의 몸부림이 반응하므로 여기서 다루지 않는다.
    /// </summary>
    void DenyBlockedInputs(bool chargePressed)
    {
        var m = Modifiers;
        bool denied = (Input.SwitchPressed && m.Blocks(PlayerAction.ShieldSwitch))
            || (Input.ThrowPressed && m.Blocks(PlayerAction.Throw))
            || ((Input.PullPressed || Input.DashPressed) && axe.IsStuckInWall && m.Blocks(PlayerAction.AxeSkill))
            || (Input.DashPressed && axe.StuckInShield && m.Blocks(PlayerAction.AxeSkill))
            || (Input.SlamPressed && !Grounded && m.Blocks(PlayerAction.Slam))
            || (chargePressed && Grounded && m.Blocks(PlayerAction.Charge));
        if (denied) View.Denied();
    }

    // ───────────────────────── 리스폰 ─────────────────────────
    /// <summary>순간이동: 그 자리를 부활 지점으로 삼고 모든 상태를 초기화한다.</summary>
    public void TeleportTo(Vector3 position)
    {
        respawnPoint = position;
        Respawn();
        Rb.position = position;
        if (axe.State != AxeState.Held) axe.Catch();
    }

    void Respawn()
    {
        if (State == PlayerState.Sealed) return; // 봉인되면 DebuffManager가 필드를 다시 시작한다
        if (Rb.bodyType != RigidbodyType2D.Dynamic) Rb.bodyType = RigidbodyType2D.Dynamic;
        View.SetBehindWall(false);
        transform.position = respawnPoint;
        Rb.linearVelocity = Vector2.zero;
        Motor.ResetMotion(respawnPoint.y);
        SetState(PlayerState.Idle);
        Plow.ResetAll();
        Shield.ResetState();
        Debuffs.ClearAll();
        Equipment.Reset();
        if (axe.State != AxeState.Held) axe.Recall();
    }

    void OnDrawGizmosSelected()
    {
        var slam = GetComponent<PlayerSlam>();
        if (!slam) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, slam.shockwaveRadius);
    }
}
