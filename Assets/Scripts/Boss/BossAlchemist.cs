using System.Collections;
using UnityEngine;

/// <summary>
/// 약물을 다루는 파의 수장: 거리를 두고 약병을 던진다.
/// - 연막 약병: 맞으면 실명. / 속박 약병: 맞으면 무장 봉쇄. 둘을 번갈아 던진다.
/// - 가까이 오면 뒤로 뛰어 물러난다 (벽에 몰리면 못 물러난다: 몰아붙여 잡는다).
/// - 강해지면: 약병 세 개를 부채꼴로 던진다 (가운데만 디버프).
/// 약병은 가드로 지우고, 패링하면 던진 수장에게 되돌아간다. 수치는 초안.
/// </summary>
public class BossAlchemist : BossBase
{
    public DebuffDef smokePayload;
    public DebuffDef bindPayload;
    public float throwTelegraph = 0.7f;
    public float vialSpeed = 8.5f;
    [Tooltip("주인공이 이보다 가까우면 뒤로 뛴다")]
    public float retreatDistance = 3.8f;
    public float retreatCooldown = 1.6f;

    static readonly Color SmokeColor = new(0.25f, 0.25f, 0.28f);
    static readonly Color BindColor = new(0.7f, 0.35f, 1f);
    static readonly Color PoisonColor = new(0.45f, 0.75f, 0.3f);

    bool nextIsSmoke = true;
    float retreatTimer;

    protected override void IdleMove()
    {
        retreatTimer -= Time.fixedDeltaTime;
        if (DistToPlayer < retreatDistance && retreatTimer <= 0f && Grounded && FreeBehind())
        {
            retreatTimer = retreatCooldown;
            Leap(new Vector2(-DirToPlayer * 7f, 9f));
            Effects.Smoke(Center, 0.8f, 2);
            return;
        }
        KeepDistance(6f, 9f, moveSpeed);
    }

    /// <summary>뒤쪽 벽까지 뛸 자리가 있는가.</summary>
    bool FreeBehind() => self.Motor.WallDistance(-DirToPlayer, Layers.GroundMask, 2.5f) > 2f;

    protected override IEnumerator Pattern()
    {
        bool ok = false;
        yield return Telegraph(Tele(throwTelegraph), r => ok = r);
        if (!ok) yield break;
        var payload = nextIsSmoke ? smokePayload : bindPayload;
        var color = nextIsSmoke ? SmokeColor : BindColor;
        nextIsSmoke = !nextIsSmoke;
        if (enraged)
        {
            Shoot(-14f, vialSpeed, null, PoisonColor);
            Shoot(0f, vialSpeed, payload, color);
            Shoot(14f, vialSpeed, null, PoisonColor);
        }
        else
        {
            Shoot(0f, vialSpeed, payload, color);
        }
        yield return new WaitForSeconds(0.4f);
    }
}
