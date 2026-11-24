using System.Collections;
using UnityEngine;

/// <summary>
/// 청부를 받는 파의 수장: 근접에서 빠르게 몰아붙인다.
/// - 연속 베기: 바짝 다가가 세 번 빠르게 벤다. 마지막 일격에 맞으면 족쇄.
/// - 도약 찌르기: 뒤로 뛰어 물러났다가 일직선으로 파고든다. 맞으면 현상금 표식 (청부업자가 표적을 찍어 둔다).
/// - 강해지면: 도약 찌르기를 두 번 잇는다.
/// 수치는 초안.
/// </summary>
public class BossAssassin : BossBase
{
    [Header("연속 베기")]
    public float comboReach = 1.8f;
    public float comboFirstTelegraph = 0.45f;
    public float comboNextTelegraph = 0.22f;
    public DebuffDef comboPayload;

    [Header("도약 찌르기")]
    public float lungeTelegraph = 0.55f;
    public float lungeSpeed = 14f;
    public float lungeTime = 0.45f;
    public DebuffDef lungePayload;

    protected override void IdleMove() => KeepDistance(2.2f, 4f, moveSpeed);

    protected override IEnumerator Pattern()
    {
        if (DistToPlayer < 3.5f) yield return Combo();
        else yield return Lunge();
        if (enraged && Ok) yield return Lunge();
    }

    IEnumerator Combo()
    {
        // 바짝 다가간다 (1초까지)
        for (float t = 0f; t < 1f && DistToPlayer > comboReach * 0.75f && Ok; t += Time.deltaTime)
        {
            self.Motor.Walk(DirToPlayer * moveSpeed * 1.8f, 60f);
            yield return null;
        }
        for (int i = 0; i < 3; i++)
        {
            bool ok = false;
            yield return Telegraph(Tele(i == 0 ? comboFirstTelegraph : comboNextTelegraph), r => ok = r);
            if (!ok) yield break;
            Dash(DirToPlayer * 5f, 0.08f); // 한 걸음 파고들며 벤다
            MeleeHit(comboReach, i == 2 ? comboPayload : null);
            yield return new WaitForSeconds(0.12f);
        }
        yield return new WaitForSeconds(0.45f); // 마지막 일격 뒤 빈틈
    }

    IEnumerator Lunge()
    {
        if (!Ok) yield break;
        // 뒤로 뛰어 거리를 벌린다
        if (Grounded) Leap(new Vector2(-DirToPlayer * 6f, 7f));
        yield return new WaitForSeconds(0.35f);
        bool ok = false;
        yield return Telegraph(Tele(lungeTelegraph), r => ok = r);
        if (!ok) yield break;
        int dir = DirToPlayer;
        Dash(dir * lungeSpeed, lungeTime);
        Effects.Flash(Center, new Vector2(1.6f, 0.25f), new Color(1f, 0.9f, 0.8f, 0.8f), 0.08f);
        bool landed = false;
        while (Dashing && Ok)
        {
            var p = Player;
            if (!landed && p)
            {
                Vector2 to = (Vector2)p.Col.bounds.center - Center;
                if (Mathf.Abs(to.x) < 1.1f && Mathf.Abs(to.y) < 1.5f)
                {
                    landed = true;
                    p.Shield.ReceiveAttack(new EnemyAttack { origin = Center, projectile = false, source = self, payload = lungePayload });
                    StopDash(); // 몸에 막혀 멈춘다
                }
            }
            if (self.Motor.WallDistance(dir, Layers.GroundMask, 0.3f) < 0.1f) StopDash();
            yield return null;
        }
        yield return new WaitForSeconds(0.6f); // 찌른 뒤 빈틈
    }
}
