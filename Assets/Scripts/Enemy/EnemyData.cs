using UnityEngine;

/// <summary>
/// 적 등급. 크기로 등급을 바로 알아보게 한다: 잡몹 골반, 베테랑 명치, 엘리트 어깨, 네임드 주인공과 비슷한 키.
/// 잡몹은 한꺼번에 썰려 나가고 돌진에 짓뭉개지는 쾌감을 위한 존재라서, 잡몹끼리는 부딪히지 않는다 (Grunt 레이어).
/// </summary>
public enum EnemyGrade { Grunt, Veteran, Elite, Named }

/// <summary>
/// 적 한 종류의 수치 (밸런스 조정용). 에셋은 Assets/Settings/Data/Enemies.
/// 실행할 때 Enemy, EnemyHealth, EnemyAttacker, EnemyBrain이 각자 읽는다 (에셋을 고치면 씬을 다시 만들지 않아도 반영된다).
/// 크기와 색은 씬을 만들 때(Build Prototype Scene) 쓰인다.
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Enemy Data", fileName = "Enemy")]
public class EnemyData : ScriptableObject
{
    [Header("등급과 몸 (크기, 색은 씬을 만들 때 쓰인다)")]
    public EnemyGrade grade = EnemyGrade.Veteran;
    public Vector2 size = new(0.8f, 1.6f);
    public Color color = new(0.75f, 0.2f, 0.18f);

    [Header("체력")]
    public int maxHp = 6;
    [Tooltip("죽은 뒤 제자리에서 다시 나타난다 (시험 필드용)")]
    public bool respawns = true;
    public float respawnDelay = 2.5f;
    [Tooltip("맞았을 때 휘청이는 시간 (그동안 행동하지 않는다)")]
    public float hitStunTime = 0.35f;

    [Header("감지: 순찰 → 발견 → 교전")]
    [Tooltip("주인공이 이 가로 거리 안에 들어오면 발견한다")]
    public float detectRange = 8f;
    [Tooltip("높이 차이가 이보다 크면 발견하지 못한다")]
    public float detectHeight = 4f;
    [Tooltip("교전 중 주인공이 이 거리보다 멀어지면 놓치고 순찰로 돌아간다")]
    public float loseRange = 18f;
    [Tooltip("발견하고 교전을 시작하기까지 멈칫하는 시간 ('!')")]
    public float noticeTime = 0.35f;

    [Header("이동")]
    [Tooltip("순찰: 시작 위치에서 좌우로 이만큼 오간다. 0이면 제자리를 지킨다")]
    public float patrolRadius = 0f;
    public float patrolSpeed = 1.2f;
    [Tooltip("순찰 끝에서 쉬는 시간")]
    public float patrolPause = 1f;
    [Tooltip("교전 중 주인공에게 다가가는 속도. 0이면 제자리에서 공격한다 (원거리)")]
    public float chaseSpeed = 0f;
    [Tooltip("이 거리까지 다가가면 멈추고 공격한다")]
    public float stopRange = 1.2f;

    [Header("공격 (예고 → 공격 → 쿨다운)")]
    [Tooltip("끄면 공격하지 않는다 (허수아비)")]
    public bool attacks = true;
    public EnemyAttacker.Kind kind = EnemyAttacker.Kind.Melee;
    [Tooltip("이 거리 안에 주인공이 들어오면 공격 예고를 시작한다")]
    public float range = 1.8f;
    [Tooltip("근접: 예고가 끝날 때 이 거리 안이면 공격이 들어간다")]
    public float meleeReach = 2.1f;
    public float telegraphTime = 0.55f;
    [Tooltip("근접: 패링 타이밍(괄호가 노랗게 번쩍임)부터 실제 판정까지. 사람이 보고 누르는 시간만큼 늦춘다 (초안)")]
    public float strikeDelay = 0.2f;
    public float cooldown = 1.4f;
    [Tooltip("높이 차이가 이보다 크면 공격하지 않는다")]
    public float verticalRange = 1.6f;
    public float projectileSpeed = 9f;
    [Tooltip("패링으로 되돌아온 투사체가 쏜 적에게 주는 데미지")]
    public int reflectedDamage = 3;
    public Color projectileColor = new(0.95f, 0.45f, 0.95f);
    [Tooltip("투사체 그림 (Resources/Props 이름: arrow, harpoon, poison_vial, smoke_bomb, coin). 비우면 색 사각형(마법 구체)")]
    public string projectileArt = "";
    [Tooltip("이 공격에 맞으면(피격) 붙는 디버프. 비우면 디버프 없음")]
    public DebuffDef payload;

    [Header("네임드 (수장): 한 방에 쓰러지지 않게")]
    [Tooltip("0보다 크면 압사, 날아가 벽에 부딪혀도 죽지 않고 이만큼 데미지를 받는다")]
    public int crushDamage = 0;
    [Tooltip("0보다 크면 한 번에 받는 데미지의 상한 (패링 베기 99 등)")]
    public int maxHitDamage = 0;
    [Tooltip("넉백 배율 (무거운 적은 덜 밀린다)")]
    public float knockbackScale = 1f;

    [Header("대사")]
    [Tooltip("발견, 피격 때 하는 말. 비우면 말하지 않는다")]
    public BarkSet barks;

    /// <summary>잡몹은 잡몹끼리 부딪히지 않는다.</summary>
    public int Layer => grade == EnemyGrade.Grunt ? Layers.Grunt : Layers.Enemy;
}
