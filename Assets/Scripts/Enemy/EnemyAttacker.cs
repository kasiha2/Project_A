using UnityEngine;

/// <summary>
/// 적의 공격 한 동작: 예고(몸이 노랗게) → 공격 → 쿨다운. 수치는 Enemy.data(EnemyData)에서 읽는다.
/// 언제 공격해도 되는지는 EnemyBrain이 정한다(Allowed: 교전 중일 때만). Brain이 없는 적(도둑)은 늘 허락된 상태.
/// 맞거나 밀리거나 스턴되면 예고가 끊긴다.
/// - Melee: 바로 앞을 내려친다. 예고가 끝날 때 주인공이 아직 닿는 거리면 공격이 들어간다.
/// - Ranged: 주인공 쪽으로 투사체를 쏜다.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class EnemyAttacker : MonoBehaviour
{
    public enum Kind { Melee, Ranged }
    public Kind kind = Kind.Melee;

    [Tooltip("이 거리 안에 주인공이 들어오면 공격 예고를 시작한다")]
    public float range = 1.8f;
    [Tooltip("근접: 예고가 끝날 때 이 거리 안이면 공격이 들어간다")]
    public float meleeReach = 2.1f;
    public float telegraphTime = 0.55f;
    public float cooldown = 1.4f;
    [Tooltip("높이 차이가 이보다 크면 공격하지 않는다")]
    public float verticalRange = 1.6f;

    [Header("Ranged")]
    public float projectileSpeed = 9f;
    public int reflectedDamage = 3;
    public Color projectileColor = new(0.95f, 0.45f, 0.95f);

    [Header("Debuff")]
    [Tooltip("이 공격에 맞으면(피격) 붙는 디버프. 비우면 디버프 없음")]
    public DebuffDef payload;

    [Tooltip("0 이상이면 데이터 대신 이 공격 사거리를 쓴다 (배치마다 다르게)")]
    public float rangeOverride = -1f;

    /// <summary>원거리 공격 속도 배율 (현상금 표식이 붙으면 빨라진다).</summary>
    public static float RangedTempo = 1f;

    /// <summary>새 공격을 시작해도 되는가 (EnemyBrain이 교전 중일 때만 켠다). 이미 시작한 예고는 끝까지 간다.</summary>
    [System.NonSerialized] public bool Allowed = true;

    /// <summary>공격 예고 중 (EnemyBrain 등이 그동안 멈춘다).</summary>
    public bool Winding => winding;

    Enemy self;
    float timer;
    bool winding;

    void Awake()
    {
        self = GetComponent<Enemy>();
        var d = self.data;
        if (d)
        {
            kind = d.kind;
            range = d.range;
            meleeReach = d.meleeReach;
            telegraphTime = d.telegraphTime;
            cooldown = d.cooldown;
            verticalRange = d.verticalRange;
            projectileSpeed = d.projectileSpeed;
            reflectedDamage = d.reflectedDamage;
            projectileColor = d.projectileColor;
            payload = d.payload;
        }
        if (rangeOverride >= 0f) range = rangeOverride;
        timer = Random.Range(0.3f, cooldown); // 여럿이 한꺼번에 치지 않게 엇갈린다
    }

    void Update()
    {
        var player = PlayerController.Current;
        if (!player) return;

        if (!self.CanAct)
        {
            // 맞거나 밀리거나 스턴되면 예고가 끊기고 잠깐 쉰다
            if (winding) { winding = false; timer = cooldown * 0.5f; }
            self.telegraph = 0f;
            return;
        }

        Vector2 me = self.Col.bounds.center;
        Vector2 to = (Vector2)player.Col.bounds.center - me;
        bool inRange = Mathf.Abs(to.x) <= range && Mathf.Abs(to.y) <= verticalRange;

        timer -= Time.deltaTime * (kind == Kind.Ranged ? RangedTempo : 1f);
        if (!winding)
        {
            self.telegraph = 0f;
            if (Allowed && timer <= 0f && inRange)
            {
                winding = true;
                timer = telegraphTime;
            }
            return;
        }

        // 예고 동작: 점점 노랗게 달아오른다
        self.telegraph = Mathf.Clamp01(1f - timer / telegraphTime);
        if (timer > 0f) return;

        winding = false;
        self.telegraph = 0f;
        timer = cooldown;
        if (kind == Kind.Melee)
        {
            // 내려치기: 예고 동안 피했으면 헛친다
            Vector2 strikePoint = me + new Vector2(Mathf.Sign(to.x) * 0.9f, 0.2f);
            Effects.Flash(strikePoint, new Vector2(1.4f, 1.2f), new Color(1f, 0.4f, 0.3f, 0.5f), 0.08f);
            if (Mathf.Abs(to.x) <= meleeReach && Mathf.Abs(to.y) <= verticalRange)
                player.Shield.ReceiveAttack(new EnemyAttack { origin = me, projectile = false, source = self, payload = payload });
        }
        else
        {
            Projectile.Fire(me, to.normalized * projectileSpeed, self, reflectedDamage, payload, projectileColor);
        }
    }
}
