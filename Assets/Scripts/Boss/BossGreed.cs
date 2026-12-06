using System.Collections;
using UnityEngine;

/// <summary>
/// 돈을 중시하는 파의 수장: 약탈로 무기를 빼앗아 도망다닌다.
/// - 동전 뿌리기: 동전 세 닢을 부채꼴로 던진다 (디버프 없음, 패링하면 되돌아간다).
/// - 낚아채기: 예고 뒤 달려들어, 맞으면 약탈 (손에 든 도끼, 없으면 방패).
/// - 훔친 뒤: 아레나 안을 도망다니며 놀린다. 벽에 몰리고 주인공이 가까우면 머리 위로 뛰어넘는다.
///   주인공에게서 먼 발판으로 뛰어올라 도망치고, 발판까지 쫓아오면 반대쪽으로 뛰어내린다.
/// - 훔치지 않았을 때도 가끔 발판 위로 올라가 위에서 동전을 뿌린다.
///   훔친 동안 무엇에든 맞으면 보따리를 떨어뜨리고 휘청인다 (주먹으로도 되찾을 수 있다).
/// - 강해지면: 휘파람으로 부하를 부른다 (hireCooldown마다).
/// 수치는 초안.
/// </summary>
public class BossGreed : BossBase, ILootCarrier
{
    public DebuffDef lootPayload;
    public float coinTelegraph = 0.5f;
    public float coinSpeed = 10f;
    public float snatchTelegraph = 0.6f;
    public float snatchSpeed = 11f;
    public float snatchTime = 0.5f;
    [Tooltip("훔친 뒤 도망치는 속도 (주인공 걷기 4보다 조금 빠르다. 관성 돌진이면 따라잡는다)")]
    public float fleeSpeed = 4.6f;
    public float leapCooldown = 2f;
    [Tooltip("발판으로 뛰어오르는 간격 (도망칠 때)")]
    public float platformCooldown = 3f;
    [Tooltip("훔치지 않았을 때 발판에 올라가는 간격")]
    public float perchCooldown = 6f;
    public float dropStunTime = 1.1f;

    [Header("강해지면: 부하 부르기")]
    public GameObject henchmanPrefab;
    public int henchmen = 3;
    public float hireCooldown = 14f;
    [Tooltip("부하가 나타나는 자리 (아레나 양쪽 안쪽 x)")]
    public float hireLeftX, hireRightX;

    static readonly Color CoinColor = new(1f, 0.82f, 0.25f);
    static readonly string[] Taunts = { "이 도끼, 값 좀 나가겠는데?", "잡아 보시지, 굼벵이!", "돈이면 다 되는 세상이야!", "갖고 싶으면 값을 불러!" };

    LootDebuff carried;
    SpriteRenderer sack;
    float leapTimer, tauntTimer, hireTimer, platformTimer, perchTimer;

    public bool Carrying => carried != null && !carried.Removed;

    protected override void Start()
    {
        base.Start();
        self.Hit += OnHit;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (self) self.Hit -= OnHit;
    }

    public void OnStole(LootDebuff loot)
    {
        carried = loot;
        if (!sack)
        {
            sack = PropArt.Spawn("bundle", Vector2.zero, new Vector2(0.6f, 0.55f), new Color(0.6f, 0.45f, 0.25f), 6); // 보따리 그림 (17)
            sack.name = "LootSack";
            sack.transform.SetParent(transform, false);
            sack.transform.localPosition = new Vector3(-0.4f, 0.3f, 0f);
        }
        sack.enabled = true;
        Say("헤헤, 이건 이제 내 거다!");
    }

    protected override void Update()
    {
        base.Update();
        if (carried != null && carried.Removed) EndCarry(); // 보따리를 주웠거나 초기화됨
        if (!Carrying || !Alive) return;
        tauntTimer -= Time.deltaTime;
        if (tauntTimer <= 0f) { Say(Taunts[Random.Range(0, Taunts.Length)], 1.8f); tauntTimer = 3.2f; }
    }

    protected override void IdleMove()
    {
        PoseHint = Carrying ? "flee" : null; // 훔친 보따리를 안고 도망다닌다
        leapTimer -= Time.fixedDeltaTime;
        platformTimer -= Time.fixedDeltaTime;
        perchTimer -= Time.fixedDeltaTime;
        bool onPlatform = OnPlatform(out _);
        if (!Carrying)
        {
            // 가끔 발판 위로 올라가 위에서 동전을 뿌린다. 주인공이 가까이 오면 내려온다
            if (onPlatform)
            {
                if (DistToPlayer < 2.8f && Grounded && leapTimer <= 0f) { leapTimer = leapCooldown; Leap(new Vector2(-DirToPlayer * 6f, 7f)); }
                return;
            }
            if (perchTimer <= 0f && Grounded && FarPlatform(out var perch))
            {
                perchTimer = perchCooldown * Random.Range(0.8f, 1.3f);
                JumpTo(new Vector2(perch.x, perch.top));
                return;
            }
            KeepDistance(3.5f, 6f, moveSpeed);
            return;
        }
        // 도망: 주인공 반대쪽으로. 벽에 몰렸고 주인공이 가까우면 머리 위로 뛰어넘는다
        int away = -DirToPlayer;
        if (onPlatform)
        {
            // 발판 위: 주인공이 쫓아 올라오거나 바로 아래까지 오면 반대쪽으로 뛰어내린다
            if (DistToPlayer < 3f && Grounded && leapTimer <= 0f)
            {
                leapTimer = leapCooldown;
                Leap(new Vector2(away * 7f, 8f));
                Say("어림없지!", 1f);
            }
            return;
        }
        if (platformTimer <= 0f && Grounded && DistToPlayer < 6f && FarPlatform(out var p))
        {
            platformTimer = platformCooldown;
            JumpTo(new Vector2(p.x, p.top));
            Say("여기까지 올라와 보시지!", 1.2f);
            return;
        }
        bool cornered = self.Motor.WallDistance(away, Layers.GroundMask, 1f) < 0.8f;
        if (cornered && DistToPlayer < 3.2f && leapTimer <= 0f && Grounded)
        {
            leapTimer = leapCooldown;
            Leap(new Vector2(DirToPlayer * 7.5f, 15f));
            Say("어딜!", 1f);
            return;
        }
        if (DistToPlayer < 9f) Walk(away, fleeSpeed);
    }

    protected override IEnumerator Pattern()
    {
        if (enraged && !Carrying && hireTimer <= Time.time && henchmanPrefab)
        {
            yield return Hire();
            yield break;
        }
        bool canSnatch = !Carrying && Player && (Player.Equipment.HasAxe || Player.Equipment.HasShield);
        if (canSnatch && Random.value < 0.55f) yield return Snatch();
        else yield return Coins();
    }

    IEnumerator Coins()
    {
        bool ok = false;
        yield return Telegraph(Tele(coinTelegraph), r => ok = r);
        if (!ok) yield break;
        PoseHint = "toss";
        for (int i = -1; i <= 1; i++) Shoot(i * 12f, coinSpeed, null, CoinColor, 2, "coin");
        yield return new WaitForSeconds(0.35f);
    }

    IEnumerator Snatch()
    {
        bool ok = false;
        yield return Telegraph(Tele(snatchTelegraph), r => ok = r, true);
        if (!ok) yield break;
        int dir = DirToPlayer;
        Dash(dir * snatchSpeed, snatchTime);
        PoseHint = "snatch";
        while (Dashing && Ok)
        {
            var p = Player;
            if (p)
            {
                Vector2 to = (Vector2)p.Col.bounds.center - Center;
                if (Mathf.Abs(to.x) < 1.2f && Mathf.Abs(to.y) < 1.5f)
                {
                    StopDash();
                    p.Shield.ReceiveAttack(new EnemyAttack { origin = Center, projectile = false, source = self, payload = lootPayload });
                    break;
                }
            }
            if (self.Motor.WallDistance(dir, Layers.GroundMask, 0.3f) < 0.1f) StopDash();
            yield return null;
        }
        yield return new WaitForSeconds(0.4f);
    }

    IEnumerator Hire()
    {
        hireTimer = Time.time + hireCooldown;
        bool ok = false;
        PoseHint = "taunt";
        yield return Telegraph(Tele(0.6f), r => ok = r);
        if (!ok) yield break;
        Say("너희들! 돈값 해라!", 2f);
        Effects.CircleWave(Center, 1.6f, CoinColor, 0.3f);
        for (int i = 0; i < henchmen; i++)
        {
            float x = i % 2 == 0 ? hireLeftX : hireRightX;
            var go = Instantiate(henchmanPrefab, new Vector3(x, transform.position.y, 0f), Quaternion.identity);
            if (go.TryGetComponent(out Enemy e)) e.FacingX = x < transform.position.x ? 1 : -1;
            yield return new WaitForSeconds(0.25f);
        }
        yield return new WaitForSeconds(0.3f);
    }

    void OnHit(HitInfo hit)
    {
        if (!Carrying) return;
        // 훔친 동안 맞으면 보따리를 떨어뜨린다 (주먹, 방패, 던진 도끼 무엇이든)
        DropBundle();
        self.Stun(dropStunTime);
        Say("내, 내 돈…!", 1.4f);
    }

    protected override void OnDied()
    {
        if (Carrying) DropBundle();
        base.OnDied();
    }

    void DropBundle()
    {
        var p = Player;
        LootBundle.Drop(self.Col.enabled ? (Vector2)self.Col.bounds.center : (Vector2)transform.position, carried, p ? p.groundMask : Layers.GroundMask);
        EndCarry();
    }

    void EndCarry()
    {
        carried = null;
        if (sack) sack.enabled = false;
    }
}
