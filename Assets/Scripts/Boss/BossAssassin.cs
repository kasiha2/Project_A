using System.Collections;
using UnityEngine;

/// <summary>
/// 청부를 받는 파의 수장: 근접에서 빠르게 몰아붙인다. 벽과 주인공의 머리 위를 타고 다니며 정면에 서지 않는다.
/// - 연속 베기: 바짝 다가가 세 번 빠르게 벤다. 마지막 일격에 맞으면 족쇄.
/// - 그림자 걸음: 주인공 머리 위로 뛰어넘어 등 뒤에서 연속 베기 (뒤를 노린다: 등 방패면 막힌다).
/// - 도약 찌르기: 뒤로 뛰어 물러났다가 일직선으로 파고든다. 맞으면 현상금 표식 (청부업자가 표적을 찍어 둔다).
/// - 벽 차기 찌르기: 뒤쪽 벽으로 뛰어 벽에 붙었다가, 벽을 차고 주인공에게 비스듬히 내리꽂힌다 (현상금 표식).
/// - 강해지면: 찌르기를 한 번 더 잇는다.
/// 근접 예고는 모두 괄호(AttackBrace)로 보이고, 노랗게 번쩍인 뒤에 들어간다. 수치는 초안.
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

    [Header("벽 차기 찌르기")]
    [Tooltip("뒤쪽 벽이 이 거리 안에 있어야 쓴다")]
    public float wallKickRange = 7f;
    public float wallKickTelegraph = 0.4f;
    public float wallKickSpeed = 16f;

    protected override void IdleMove() => KeepDistance(2.2f, 4f, moveSpeed);

    protected override IEnumerator Pattern()
    {
        if (DistToPlayer < 3.5f)
            yield return Random.value < 0.5f ? Combo() : Shadowstep();
        else
            yield return Random.value < 0.5f && WallBehindInRange() ? WallKick() : Lunge();
        if (enraged && Ok) yield return Random.value < 0.5f && WallBehindInRange() ? WallKick() : Lunge();
    }

    bool WallBehindInRange() => Grounded && self.Motor.WallDistance(-DirToPlayer, Layers.GroundMask, wallKickRange) < wallKickRange - 0.5f;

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
            yield return Telegraph(Tele(i == 0 ? comboFirstTelegraph : comboNextTelegraph), r => ok = r, true);
            if (!ok) yield break;
            Dash(DirToPlayer * 5f, 0.08f); // 한 걸음 파고들며 벤다
            PoseHint = i == 2 ? "finisher" : "dash";
            MeleeHit(comboReach, i == 2 ? comboPayload : null);
            yield return new WaitForSeconds(0.12f);
        }
        yield return new WaitForSeconds(0.45f); // 마지막 일격 뒤 빈틈
        PoseHint = null;
    }

    /// <summary>머리 위로 뛰어넘어 등 뒤로 돌아 들어간 뒤 연속 베기.</summary>
    IEnumerator Shadowstep()
    {
        if (!Ok || !Grounded) yield break;
        Effects.Smoke(Center, 0.7f, 2);
        PoseHint = "shadow";
        Vault();
        yield return new WaitForSeconds(0.15f);
        for (float t = 0f; t < 1.4f && Ok && !Grounded; t += Time.deltaTime) yield return null;
        if (!Ok) yield break;
        PoseHint = null;
        Say("…뒤다.", 0.9f);
        yield return Combo();
    }

    IEnumerator Lunge()
    {
        if (!Ok) yield break;
        // 뒤로 뛰어 거리를 벌린다
        if (Grounded) Leap(new Vector2(-DirToPlayer * 6f, 7f));
        yield return new WaitForSeconds(0.35f);
        bool ok = false;
        yield return Telegraph(Tele(lungeTelegraph), r => ok = r, true);
        if (!ok) yield break;
        int dir = DirToPlayer;
        Dash(dir * lungeSpeed, lungeTime);
        PoseHint = "dash";
        Effects.Flash(Center, new Vector2(1.6f, 0.25f), new Color(1f, 0.9f, 0.8f, 0.8f), 0.08f);
        bool landed = false;
        while (Dashing && Ok)
        {
            if (!landed && TouchPlayer()) { landed = true; StopDash(); } // 몸에 막혀 멈춘다
            if (self.Motor.WallDistance(dir, Layers.GroundMask, 0.3f) < 0.1f) StopDash();
            yield return null;
        }
        PoseHint = null;
        yield return new WaitForSeconds(0.6f); // 찌른 뒤 빈틈
    }

    /// <summary>뒤쪽 벽에 붙었다가 벽을 차고 주인공에게 비스듬히 내리꽂힌다.</summary>
    IEnumerator WallKick()
    {
        int away = -DirToPlayer;
        Leap(new Vector2(away * 9f, 11f));
        bool clung = false;
        for (float t = 0f; t < 1.2f && Ok; t += Time.deltaTime)
        {
            if (t > 0.1f && self.Motor.WallDistance(away, Layers.GroundMask, 0.4f) < 0.2f) { clung = true; break; }
            yield return null;
        }
        if (!clung || !Ok) yield break;

        // 벽에 붙어 웅크린다 (예고). 이 동안은 떨어지지 않는다
        PoseHint = "wall";
        float gravity = rb.gravityScale;
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
        Effects.Dust(Center + new Vector2(away * self.HalfWidth, 0f), 0.4f, new Color(0.5f, 0.47f, 0.4f, 0.7f));
        bool ok = false;
        yield return Telegraph(Tele(wallKickTelegraph), r => ok = r, true);
        rb.gravityScale = gravity;
        if (!ok || !Player) yield break;

        Vector2 aim = ((Vector2)Player.Col.bounds.center - Center).normalized;
        if (aim.y > -0.15f) aim = new Vector2(aim.x, -0.15f).normalized; // 늘 아래로 내리꽂는다
        rb.linearVelocity = aim * wallKickSpeed;
        PoseHint = "dive";
        Effects.Flash(Center, new Vector2(1.6f, 0.25f), new Color(1f, 0.9f, 0.8f, 0.8f), 0.08f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
        CameraRig.Shake(0.12f, 0.1f);
        bool landed = false;
        for (float t = 0f; t < 1f && Ok; t += Time.deltaTime)
        {
            if (!landed && TouchPlayer()) { landed = true; rb.linearVelocity = new Vector2(-aim.x * 3f, 4f); }
            if (t > 0.1f && Grounded) break;
            yield return null;
        }
        PoseHint = null;
        yield return new WaitForSeconds(0.5f); // 내리꽂은 뒤 빈틈
    }

    /// <summary>몸이 주인공에 닿았으면 찌르기가 들어간다 (현상금 표식).</summary>
    bool TouchPlayer()
    {
        var p = Player;
        if (!p) return false;
        Vector2 to = (Vector2)p.Col.bounds.center - Center;
        if (Mathf.Abs(to.x) >= 1.1f || Mathf.Abs(to.y) >= 1.5f) return false;
        p.Shield.ReceiveAttack(new EnemyAttack { origin = Center, projectile = false, source = self, payload = lungePayload });
        return true;
    }
}
