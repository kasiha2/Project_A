using System.Collections;
using UnityEngine;

/// <summary>
/// 마지막 수장, 기사단장 (스테이지 4): 주인공을 거둔 옛 상관. 주인공만큼 무겁고 큰 중갑 기사로 대방패와 대검을 든다.
/// 정면 방패(EnemyShield)가 평타를 막고, 관성 돌진을 버틴다(ChargeBlocker). 방패는 차지 공격으로 가르거나,
/// 던진 도끼를 방패에 박고 Q로 깬다(이때 최대 체력의 절반을 잃어 곧바로 2페이즈).
/// - 돌진 베기: 주인공의 관성 돌진을 거울처럼 따라 한다. 속도가 붙은 관성 돌진과 정면으로 맞부딪히면 서로 튕겨 나가고 단장이 휘청인다.
/// - 봉인 선고: 사슬 세 줄을 부채꼴로 (가운데 중압, 양쪽 족쇄). 강해지면 다섯 줄.
/// - 대검 내려찍기: 가까우면 땅을 내려찍어 주변을 친다 (점프로 피하거나 패링).
/// - 2페이즈(체력 ritualAtHp 이하): 봉인 의식. 양쪽 발판에 성기사 둘이 나타나 바닥의 봉인진(RitualCircle)을 유지한다. 단장은 강해진다.
/// - 쓰러지면 주인공이 예전에 쓰던 처형인의 대검을 떨어뜨린다 (칼날의 글귀).
/// 수치는 모두 초안.
/// </summary>
public class BossGrandMaster : BossBase
{
    [Header("돌진 베기")]
    public float chargeTelegraph = 0.6f;
    public float chargeSpeed = 12f;
    public float chargeTime = 0.7f;
    [Tooltip("관성 돌진과 맞부딪혔을 때 서로 튕겨 나가는 속도")]
    public float clashKnock = 9f;
    public float clashStun = 1.2f;
    [TextArea] public string clashLine = "…여전하구나.";

    [Header("봉인 선고")]
    public float sentenceTelegraph = 0.75f;
    public float sentenceSpeed = 9f;
    public float sentenceSpread = 14f;
    public DebuffDef shacklePayload;
    public DebuffDef weightPayload;
    public Color sentenceColor = new(0.95f, 0.85f, 0.5f);

    [Header("대검 내려찍기")]
    public float slamTelegraph = 0.7f;
    public float slamRadius = 3.2f;
    public float slamTrigger = 3f;

    [Header("봉인 의식 (2페이즈)")]
    public RitualCircle ritual;
    [Range(0f, 1f)] public float ritualAtHp = 0.5f;

    [Header("처형인의 대검")]
    public string swordTitle = "처형인의 대검";
    [TextArea] public string swordText = "칼날에 새겨진 글귀\nIUSTITIA ULTRA LEGEM";
    public string swordStamp = "법 너머의 정의";

    bool ritualStarted, clashSaid;

    public bool RitualStarted => ritualStarted;
    bool RitualDue => !ritualStarted && self.Hp <= Mathf.CeilToInt(self.Health.maxHp * ritualAtHp);

    protected override void IdleMove() => KeepDistance(2.5f, 6f, moveSpeed);

    protected override void Update()
    {
        base.Update();
        // 방패를 깨는 Q처럼 패턴 밖에서 체력이 크게 줄어도 곧바로 의식을 시작한다
        if (fighting && Alive && !Acting && RitualDue) StartCoroutine(StartRitual());
    }

    protected override IEnumerator Pattern()
    {
        if (RitualDue) { yield return StartRitual(); yield break; }
        float d = DistToPlayer;
        if (d < slamTrigger) yield return Random.value < 0.6f ? Overhead() : ChargeSlash();
        else yield return Random.value < 0.5f ? Sentence() : ChargeSlash();
        if (enraged && Ok && Random.value < 0.5f) yield return ChargeSlash();
    }

    /// <summary>2페이즈: 봉인 의식을 시작하고 강해진다.</summary>
    IEnumerator StartRitual()
    {
        if (ritualStarted) yield break;
        ritualStarted = true;
        Enrage(); // enrageLine = 의식을 명하는 대사
        if (ritual) ritual.Activate();
        CameraRig.ScreenFlash(0.6f);
        PoseHint = "command";
        if (Grounded && Player) Leap(new Vector2(-DirToPlayer * 5f, 9f));
        yield return new WaitForSeconds(1f);
    }

    IEnumerator ChargeSlash()
    {
        bool ok = false;
        PoseHint = "brace";
        yield return Telegraph(Tele(chargeTelegraph), r => ok = r, true);
        if (!ok) yield break;
        int dir = DirToPlayer;
        Dash(dir * chargeSpeed, chargeTime);
        Effects.Dust(new Vector2(transform.position.x, self.Col.bounds.min.y), 0.7f, new Color(0.5f, 0.47f, 0.4f, 0.7f));
        bool hit = false;
        while (Dashing && Ok)
        {
            var p = Player;
            if (p)
            {
                Vector2 to = (Vector2)p.Col.bounds.center - Center;
                if (Mathf.Abs(to.x) < self.HalfWidth + 0.9f && Mathf.Abs(to.y) < 1.6f)
                {
                    bool counter = p.State == PlayerState.Charge && p.Charge.ChargeLevel >= 0.35f && Mathf.Sign(p.Rb.linearVelocity.x) == -dir;
                    if (counter) { Clash(dir); break; }
                    if (!hit)
                    {
                        hit = true;
                        StopDash();
                        p.Shield.ReceiveAttack(new EnemyAttack { origin = Center, projectile = false, source = self });
                    }
                }
            }
            if (self.Motor.WallDistance(dir, Layers.GroundMask, 0.3f) < 0.1f) StopDash();
            yield return null;
        }
        yield return new WaitForSeconds(0.7f); // 돌진 뒤 빈틈
    }

    /// <summary>관성 돌진과 정면으로 맞부딪힘: 서로 튕겨 나가고 단장이 휘청인다 (반격 기회).</summary>
    void Clash(int dir)
    {
        StopDash();
        var p = Player;
        Vector2 mid = (Center + (Vector2)p.Col.bounds.center) * 0.5f;
        Effects.CircleWave(mid, 2.4f, new Color(1f, 0.9f, 0.6f, 0.95f), 0.3f, 24);
        Effects.Flash(mid, new Vector2(1.2f, 2.4f), Color.white, 0.1f);
        CameraRig.HitStop(0.14f);
        CameraRig.Shake(0.35f, 0.3f);
        Leap(new Vector2(-dir * clashKnock * 0.6f, 4f));
        PoseHint = "recoil";
        self.Stun(clashStun);
        p.SetState(PlayerState.Move);
        p.Rb.linearVelocity = new Vector2(dir * clashKnock, 3f);
        if (!clashSaid) { clashSaid = true; Say(clashLine, 1.6f); }
    }

    IEnumerator Sentence()
    {
        bool ok = false;
        PoseHint = "command";
        yield return Telegraph(Tele(sentenceTelegraph), r => ok = r);
        if (!ok) yield break;
        PoseHint = "sentence";
        int n = enraged ? 5 : 3;
        for (int i = 0; i < n; i++)
        {
            float offset = (i - (n - 1) * 0.5f) * sentenceSpread;
            Shoot(offset, sentenceSpeed, i == n / 2 ? weightPayload : shacklePayload, sentenceColor, 4, "fx_rune2");
        }
        CameraRig.Shake(0.1f, 0.1f);
        yield return new WaitForSeconds(0.6f);
    }

    IEnumerator Overhead()
    {
        bool ok = false;
        PoseHint = "slam_windup";
        yield return Telegraph(Tele(slamTelegraph), r => ok = r, true);
        if (!ok) yield break;
        PoseHint = "slam";
        Vector2 feet = new(transform.position.x + DirToPlayer * 0.8f, self.Col.bounds.min.y);
        Effects.Dust(feet, 1.4f, new Color(0.5f, 0.47f, 0.4f, 0.8f));
        Effects.CircleWave(feet + Vector2.up * 0.2f, slamRadius, new Color(1f, 0.75f, 0.45f, 0.8f), 0.25f, 20);
        CameraRig.Shake(0.3f, 0.2f);
        var p = Player;
        if (p && p.Motor.Grounded && Mathf.Abs(p.transform.position.x - feet.x) < slamRadius && Mathf.Abs(p.transform.position.y - feet.y) < 1.2f)
            p.Shield.ReceiveAttack(new EnemyAttack { origin = Center, projectile = false, source = self });
        yield return new WaitForSeconds(0.8f);
    }

    protected override void OnDied()
    {
        base.OnDied();
        if (ritual) ritual.Deactivate();
        // 처형인의 대검: 주인공이 예전에 쓰던 검. 가까이 가면 칼날의 글귀가 보인다
        var floor = Physics2D.Raycast(transform.position, Vector2.down, 6f, Layers.GroundMask); // 콜라이더는 이미 꺼져 있다
        Vector2 at = floor.collider ? floor.point : (Vector2)transform.position;
        var blade = Effects.Quad(at + new Vector2(0f, 0.9f), new Vector2(0.22f, 1.8f), new Color(0.78f, 0.8f, 0.85f), -4);
        blade.name = "ExecutionerSword";
        blade.transform.rotation = Quaternion.Euler(0f, 0f, 8f);
        if (PropArt.Apply(blade, "greatsword"))
        {
            // 대검 그림 (17, 자루가 왼쪽): 칼끝을 아래로 땅에 꽂는다
            blade.transform.position = at + new Vector2(0f, 0.75f);
            blade.transform.rotation = Quaternion.Euler(0f, 0f, -82f);
            blade.transform.localScale = Vector3.one * 1.3f;
        }
        else
        {
            var guard = Effects.Quad(at + new Vector2(0.05f, 1.55f), new Vector2(0.7f, 0.12f), new Color(0.45f, 0.38f, 0.3f), -3);
            guard.transform.SetParent(blade.transform, true);
        }
        var relic = blade.gameObject.AddComponent<WantedPoster>();
        relic.title = swordTitle;
        relic.body = swordText;
        relic.stamp = swordStamp;
        relic.showTime = 6f;
    }
}
