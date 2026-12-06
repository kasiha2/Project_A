using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>봉인 디버프: 효과와 해제 행동, 봉인(게임오버) 조합, 약탈 도둑. 6번 필드(디버프, x 600~650).</summary>
public class DebuffTests : GameplayTestBase
{
    DebuffManager debuffs;

    static T Def<T>() where T : DebuffDef =>
        Object.FindObjectsByType<EnemyAttacker>().Select(a => a.payload).OfType<T>().First();

    /// <summary>시험 위치로 옮기고, 시험장 적들이 끼어들지 않게 공격을 끈다.</summary>
    IEnumerator Begin(Vector2 feet, bool keepThief = false)
    {
        debuffs = player.Debuffs;
        debuffs.autoRestart = false;
        foreach (var a in Object.FindObjectsByType<EnemyAttacker>())
            if (!(keepThief && a.GetComponent<EnemyThief>())) a.enabled = false;
        yield return TeleportAndSettle(feet, 0.3f);
    }

    DebuffContext From(int dirX, Enemy source = null) => new()
    {
        hitPoint = (Vector2)player.Col.bounds.center - new Vector2(dirX, 0f),
        direction = new Vector2(dirX, 0f),
        source = source,
    };

    // ───────── 족쇄 ─────────

    [UnityTest]
    public IEnumerator Shackle_HoldsLikeRubberBand_AndMeleeOnTheChainCutsIt()
    {
        yield return Begin(new Vector2(605f, 0f));
        var def = Def<ShackleDef>();
        var shackle = (ShackleDebuff)debuffs.Apply(def, From(1)); // 오른쪽으로 날아온 구체: 오른쪽 땅에 박힌다
        Assert.Greater(shackle.Anchor.x, player.transform.position.x);

        yield return Hold(3f, Input(-1f)); // 고정점 반대쪽으로 계속 걷는다
        float dist = Vector2.Distance((Vector2)player.transform.position + new Vector2(0f, 0.25f), shackle.Anchor);
        Assert.Less(dist, def.maxLength + 0.35f, "한계 길이에서 더 못 가야 한다");
        Assert.Greater(dist, def.slackLength, "여유 길이까지는 갈 수 있다");

        // 뒤돌아 사슬 쪽으로 평타
        var atk = Input(0f, shackle.Anchor + Vector2.up * 0.5f); atk.attack = true;
        yield return Tap(atk);
        yield return Hold(0.4f, Input());
        Assert.IsFalse(debuffs.Has<ShackleDebuff>(), "사슬을 베면 끊어져야 한다");
    }

    [UnityTest]
    public IEnumerator Shackle_ThrownAxeCutsIt()
    {
        yield return Begin(new Vector2(605f, 0f));
        var shackle = (ShackleDebuff)debuffs.Apply(Def<ShackleDef>(), From(1));
        yield return Hold(2f, Input(-1f));
        Vector2 target = shackle.Anchor + Vector2.up * 0.3f;
        var hold = new PlayerInput.ScriptedInput { aimHeld = true, throwHeld = true, aimPoint = target };
        yield return Hold(0.5f, hold);
        yield return Hold(0.6f, Input());
        Assert.IsFalse(debuffs.Has<ShackleDebuff>(), "던진 도끼가 사슬을 지나가면 끊어져야 한다");
    }

    // ───────── 무장 봉쇄 ─────────

    [UnityTest]
    public IEnumerator Bind_BlocksActions_AndMashingAttackBreaksIt()
    {
        yield return Begin(new Vector2(605f, 0f));
        var def = Def<BindDef>();
        debuffs.Apply(def, From(1));

        var thr = Input(); thr.throwHeld = true;
        yield return Hold(0.3f, thr);
        Assert.AreEqual(AxeState.Held, axe.State, "무장 봉쇄 중에는 도끼를 던질 수 없다");
        yield return Hold(0.1f, Input());

        for (int i = 0; i < def.struggleCount; i++)
        {
            Assert.IsTrue(debuffs.Has<BindDebuff>(), $"{i}번 몸부림으로는 아직 안 풀린다");
            var a = Input(); a.attack = true;
            yield return Tap(a);
            yield return Hold(0.05f, Input());
            Assert.AreNotEqual(PlayerState.Attack, player.State, "몸부림은 공격이 아니다");
        }
        Assert.IsFalse(debuffs.Has<BindDebuff>(), "정해진 횟수만큼 몸부림치면 풀려야 한다");
        yield return Hold(0.3f, Input());
        Assert.AreEqual(PlayerState.Idle, player.State, "풀린 뒤 공격이 저절로 나가지 않는다");
    }

    // ───────── 중압 ─────────

    [UnityTest]
    public IEnumerator Weight_LowersJumpAndBlocksCharge_AxeDashIntoWallBreaksIt()
    {
        yield return Begin(new Vector2(604f, 0f));
        debuffs.Apply(Def<WeightDef>(), From(1));

        var charge = Input(1f); charge.charge = true;
        yield return Hold(1f, charge);
        Assert.AreNotEqual(PlayerState.Charge, player.State, "중압 중에는 관성 돌진을 못 한다");
        yield return Hold(1.2f, Input()); // 멈춰 서기

        float y0 = player.transform.position.y, apex = y0;
        var jump = Input(); jump.jumpHeld = true;
        yield return Hold(0.6f, jump, () => apex = Mathf.Max(apex, player.transform.position.y));
        Assert.AreNotEqual(PlayerState.SuperJumpCharge, player.State, "슈퍼 점프를 모을 수 없다");
        yield return Hold(1f, Input(), () => apex = Mathf.Max(apex, player.transform.position.y));
        Assert.Less(apex - y0, 0.8f, "점프가 낮아져야 한다 (보통 약 1칸)");

        // 왼쪽 벽(x 600)에 도끼를 박고 Q
        float handY = player.hand.position.y;
        yield return ThrowUntilStuck(() => new Vector2(595f, handY));
        var q = Input(); q.axeDash = true;
        yield return Tap(q);
        yield return Hold(0.8f, Input());
        Assert.IsFalse(debuffs.Has<WeightDebuff>(), "도끼 돌진으로 벽을 들이받으면 돌판이 깨져야 한다");

        // 돌판이 깨진 뒤에도 벽에서 빠져나올 수 있어야 한다
        // (박힐 때 모아 둔 그림 목록에 깨진 돌판이 남아 있어, 빠져나오다 예외가 나며 WallExit에 갇히던 버그)
        Assert.AreEqual(PlayerState.WallStick, player.State, "도끼 돌진으로 벽에 박혀 있어야 한다");
        yield return Hold(0.5f, Input(1f)); // 벽(왼쪽) 반대쪽으로
        Assert.AreNotEqual(PlayerState.WallStick, player.State);
        Assert.AreNotEqual(PlayerState.WallExit, player.State, "벽에서 빠져나와야 한다");
        Assert.AreEqual(RigidbodyType2D.Dynamic, player.Rb.bodyType);
    }

    // ───────── 현상금 표식 ─────────

    [UnityTest]
    public IEnumerator Bounty_SpawnsRushingGrunts_AndParryShockwaveClearsIt()
    {
        // 5번 필드 오른쪽 빈 평지 (x 560~580): 스폰된 잡몹이 달려오는 길을 다른 적이 막지 않는다
        yield return Begin(new Vector2(570f, 0f));
        var bounty = (BountyDebuff)debuffs.Apply(Def<BountyDef>(), From(1));
        Assert.Greater(EnemyAttacker.RangedTempo, 1f, "원거리 적 공격이 빨라져야 한다");
        yield return Hold(3f, Input(0f, new Vector2(550f, 1f)));
        Assert.Greater(bounty.SpawnedAlive, 0, "잡몹이 추가로 스폰되어야 한다");

        // 방패를 손에 들고, 달려든 잡몹의 내려치기를 패링
        var r = Input(); r.shieldSwitch = true;
        yield return Tap(r);
        yield return Hold(0.6f, Input());
        // 괄호가 노랗게 번쩍이는 것(패링 타이밍)을 보고 0.1초 뒤에 우클릭 (사람이 보고 누르는 시간)
        float t = 0f, cueAt = -1f;
        while (t < 10f && debuffs.Has<BountyDebuff>())
        {
            var grunts = Object.FindObjectsByType<EnemyBrain>();
            var near = grunts.Select(g => g.GetComponent<Enemy>()).Where(e => e && e.Alive && e.TryGetComponent(out EnemyAttacker at) && at.Striking).FirstOrDefault();
            if (near && cueAt < 0f) cueAt = t;
            if (!near) cueAt = -1f;
            Vector2 aim = near ? (Vector2)near.transform.position + Vector2.up : new Vector2(player.transform.position.x + player.Facing * 5f, 1f);
            player.Input.Scripted = new PlayerInput.ScriptedInput { aimPoint = aim, shieldHeld = near && t - cueAt >= 0.1f };
            t += Time.deltaTime;
            yield return null;
        }
        Assert.IsFalse(debuffs.Has<BountyDebuff>(), "패링 충격파로 표식이 날아가야 한다");
        Assert.AreEqual(1f, EnemyAttacker.RangedTempo, 1e-4f);
    }

    // ───────── 실명 ─────────

    [UnityTest]
    public IEnumerator Blind_DarkensView_AndHighSlamClearsIt()
    {
        yield return Begin(new Vector2(605f, 0f));
        debuffs.Apply(Def<BlindDef>(), From(1));
        Assert.IsTrue(DarknessOverlay.Visible);

        var charge = Input(); charge.jumpHeld = true;
        yield return Hold(1f, charge);
        yield return Hold(0.35f, Input());
        var slam = Input(); slam.slam = true;
        yield return Tap(slam);
        yield return Hold(1f, Input());
        Assert.IsFalse(debuffs.Has<BlindDebuff>(), "슈퍼 점프 후 내려찍으면 연기가 한 번에 걷혀야 한다");
        Assert.IsFalse(DarknessOverlay.Visible);
    }

    [UnityTest]
    public IEnumerator Blind_KillingTheSmokerClearsIt()
    {
        yield return Begin(new Vector2(605f, 0f));
        var smoker = EnemiesBetween(632f, 634f).Single();
        debuffs.Apply(Def<BlindDef>(), From(1, smoker));
        yield return Hold(0.3f, Input());
        smoker.Crush(1);
        yield return Hold(0.3f, Input());
        Assert.IsFalse(debuffs.Has<BlindDebuff>(), "연막을 던진 적을 처치하면 풀려야 한다");
    }

    // ───────── 봉인 (게임오버) ─────────

    [UnityTest]
    public IEnumerator Seal_WholeBodyBound()
    {
        yield return Begin(new Vector2(605f, 0f));
        debuffs.Apply(Def<ShackleDef>(), From(1));
        debuffs.Apply(Def<BindDef>(), From(1));
        Assert.AreEqual(1, debuffs.StepsToSeal);
        Assert.AreNotEqual(PlayerState.Sealed, player.State);
        debuffs.Apply(Def<WeightDef>(), From(1));
        yield return null;
        Assert.AreEqual(PlayerState.Sealed, player.State, "발 + 팔·몸통 + 등이 모두 묶이면 봉인");
        Assert.AreEqual("전신 결박", debuffs.SealReason);
    }

    [UnityTest]
    public IEnumerator Seal_ThreeMovementRestrictions()
    {
        yield return Begin(new Vector2(605f, 0f));
        // 같은 종류는 두 번째부터 0.5개로 센다: 족쇄 3개 = 2. 중압(다른 종류)을 더하면 3이 되어 이동 봉인
        var shackle = Def<ShackleDef>();
        debuffs.Apply(shackle, From(1));
        debuffs.Apply(shackle, From(-1));
        debuffs.Apply(shackle, From(1));
        yield return null;
        Assert.AreNotEqual(PlayerState.Sealed, player.State, "족쇄 3개만으로는 봉인되지 않는다");
        debuffs.Apply(Def<WeightDef>(), From(1));
        yield return null;
        Assert.AreEqual(PlayerState.Sealed, player.State, "족쇄 3 + 중압 = 이동 제약 3이면 봉인");
        Assert.AreEqual("이동 봉인", debuffs.SealReason);
    }

    [UnityTest]
    public IEnumerator Seal_FiveShacklesAlone()
    {
        // 같은 종류만으로 봉인되려면 1.5배: 족쇄 4개는 버티고 5개에서 봉인 (서로 다른 5개와 같은 지점)
        yield return Begin(new Vector2(605f, 0f));
        var shackle = Def<ShackleDef>();
        for (int i = 0; i < 4; i++) debuffs.Apply(shackle, From(i % 2 == 0 ? 1 : -1));
        yield return null;
        Assert.AreEqual(4, debuffs.Count, "족쇄는 5개까지 붙는다");
        Assert.AreNotEqual(PlayerState.Sealed, player.State, "족쇄 4개로는 봉인되지 않는다");
        debuffs.Apply(shackle, From(1));
        yield return null;
        Assert.AreEqual(PlayerState.Sealed, player.State, "족쇄 5개면 봉인");
    }

    [UnityTest]
    public IEnumerator Seal_FiveOfAnyKind()
    {
        yield return Begin(new Vector2(605f, 0f));
        var smoker = EnemiesBetween(632f, 634f).Single();
        debuffs.Apply(Def<ShackleDef>(), From(1));
        debuffs.Apply(Def<BindDef>(), From(1));
        debuffs.Apply(Def<BountyDef>(), From(1));
        debuffs.Apply(Def<BlindDef>(), From(1, smoker));
        Assert.AreNotEqual(PlayerState.Sealed, player.State, "4개는 아직 봉인되지 않는다");
        debuffs.Apply(Def<ShackleDef>(), From(-1));
        yield return null;
        Assert.AreEqual(PlayerState.Sealed, player.State, "종류와 상관없이 5개면 봉인");
        Assert.AreEqual("봉인", debuffs.SealReason);
    }

    // ───────── 약탈 ─────────

    [UnityTest]
    public IEnumerator Loot_ThiefStealsAxe_FistsUntilTheBundleIsRecovered()
    {
        yield return Begin(new Vector2(638f, 0f));
        var thiefEnemy = EnemiesBetween(641f, 643f).Single();
        var thief = thiefEnemy.GetComponent<EnemyThief>();
        var loot = (LootDebuff)debuffs.Apply(Def<LootDef>(), From(1, thiefEnemy));
        Assert.AreEqual(Gear.Axe, loot.Stolen);
        Assert.IsTrue(player.Equipment.AxeStolen);
        Assert.IsTrue(thief.Carrying);

        var atk = Input(); atk.attack = true;
        yield return Tap(atk);
        Assert.AreEqual("Fist 1", player.Melee.CurrentAttackName, "도끼를 빼앗기면 주먹으로 싸운다");
        yield return Hold(0.5f, Input());

        thiefEnemy.Crush(1);
        yield return Hold(0.2f, Input());
        Assert.IsNotNull(Object.FindAnyObjectByType<LootBundle>(), "도둑을 처치하면 보따리를 떨어뜨린다");
        Assert.IsTrue(player.Equipment.AxeStolen, "보따리를 줍기 전까지는 돌아오지 않는다");
    }

    [UnityTest]
    public IEnumerator Loot_BundlePickupReturnsGear()
    {
        yield return Begin(new Vector2(638f, 0f));
        var thiefEnemy = EnemiesBetween(641f, 643f).Single();
        debuffs.Apply(Def<LootDef>(), From(1, thiefEnemy));
        thiefEnemy.Crush(1);
        yield return Hold(0.2f, Input());
        var bundle = Object.FindAnyObjectByType<LootBundle>();
        Assert.IsNotNull(bundle);
        // 보따리 쪽으로 걸어가서 줍는다
        float dir = Mathf.Sign(bundle.transform.position.x - player.transform.position.x);
        float t = 0f;
        while (t < 4f && player.Equipment.AxeStolen)
        {
            player.Input.Scripted = Input(dir);
            t += Time.deltaTime;
            yield return null;
        }
        Assert.IsFalse(player.Equipment.AxeStolen, "보따리를 주우면 도끼가 돌아온다");
        Assert.IsFalse(debuffs.Has<LootDebuff>());
    }

    [UnityTest]
    public IEnumerator Thief_FleesThenCowersAtTheDeadEnd()
    {
        yield return Begin(new Vector2(636f, 0f));
        // 도둑은 642에 놓이지만 시작을 기다리는 동안 벌써 움직일 수 있다: 6번 필드 안(막다른 벽 650 앞)에서 찾는다
        var thiefEnemy = EnemiesBetween(637f, 650f).Single(e => e.GetComponent<EnemyThief>());
        var thief = thiefEnemy.GetComponent<EnemyThief>();
        debuffs.Apply(Def<LootDef>(), From(1, thiefEnemy));

        bool fled = false;
        float t = 0f;
        // 도둑 쪽으로 걸어가며 몰아붙인다 (오른쪽 끝 x 650은 넘을 수 없는 벽)
        while (t < 4f && thief.Current != EnemyThief.Mode.Cornered) // 도망 속도(5.2)면 2초 남짓에 벽까지 간다
        {
            fled |= thief.Current == EnemyThief.Mode.Fleeing;
            player.Input.Scripted = Input(1f);
            t += Time.deltaTime;
            yield return null;
        }
        Assert.IsTrue(fled, "가까이 가면 도망쳐야 한다");
        Assert.AreEqual(EnemyThief.Mode.Cornered, thief.Current, "넘을 수 없는 벽 앞에서는 궁지에 몰려야 한다");
        Assert.Less(thiefEnemy.transform.position.x, 650f, "벽을 넘어가면 안 된다");
    }

    // ───────── 작살, 서리 (바이킹 디버프, 6번 필드 막다른 벽 너머) ─────────

    [UnityTest]
    public IEnumerator Harpoon_PullsTowardThrower_ChargeAwayTearsIt()
    {
        yield return Begin(new Vector2(653f, 0f));
        var hunter = EnemiesBetween(657f, 659f).Single();
        debuffs.Apply(Def<HarpoonDef>(), From(-1, hunter));
        Assert.IsTrue(debuffs.Has<HarpoonDebuff>());
        float x0 = player.transform.position.x;
        yield return Hold(1.5f, Input());
        Assert.Greater(player.transform.position.x, x0 + 1f, "던진 적 쪽으로 끌려간다");

        // 걸어서 멀어지려 하면 버틸 뿐 벗어나지 못한다
        float x1 = player.transform.position.x;
        yield return Hold(1f, Input(-1f));
        Assert.Greater(player.transform.position.x, x1 - 0.5f, "걸어서는 벗어나지 못한다");

        // 반대쪽으로 관성 돌진하면 밧줄이 뜯어진다
        var c = Input(-1f); c.charge = true;
        bool torn = false;
        float maxV = 0f; var st = PlayerState.Idle;
        yield return Hold(1.5f, c, () => { torn |= !debuffs.Has<HarpoonDebuff>(); maxV = Mathf.Max(maxV, -player.Rb.linearVelocity.x); if (player.State == PlayerState.Charge) st = PlayerState.Charge; });
        Assert.IsTrue(torn, $"반대쪽으로 관성 돌진하면 풀린다 (최고 속도 {maxV:0.0}, 상태 {st}, x {player.transform.position.x:0.0})");
        yield return Hold(0.5f, Input());

        // 던진 적을 처치해도 풀린다
        debuffs.Apply(Def<HarpoonDef>(), From(-1, hunter));
        hunter.Health.Kill(false, 1);
        yield return null;
        yield return null;
        Assert.IsFalse(debuffs.Has<HarpoonDebuff>(), "던진 적을 처치하면 풀린다");
    }

    [UnityTest]
    public IEnumerator Frost_SlowsAxe_AxeBounces_FullChargedSlamBreaksIt()
    {
        yield return Begin(new Vector2(655f, 0f));
        debuffs.Apply(Def<FrostDef>(), From(1));
        Assert.IsTrue(axe.Frozen, "도끼가 언다");
        Assert.Less(player.Modifiers.AttackSpeedScale, 1f, "평타가 느려진다");
        Assert.IsTrue(player.Modifiers.Blocks(PlayerAction.AxeSkill), "E, Q를 못 쓴다");

        // 오른쪽 끝 벽(670)으로 던진 도끼는 박히지 않고 튕겨 돌아온다
        bool stuck = false;
        float handY = player.hand.position.y;
        float t = 0f;
        while (t < 2.5f)
        {
            player.Input.Scripted = new PlayerInput.ScriptedInput { aimHeld = true, throwHeld = true, aimPoint = new Vector2(675f, handY) };
            stuck |= axe.State == AxeState.Stuck;
            t += Time.deltaTime;
            yield return null;
        }
        yield return Hold(1.5f, Input());
        Assert.IsFalse(stuck, "언 도끼는 벽에 박히지 않는다");
        Assert.AreEqual(AxeState.Held, axe.State);

        // 덜 모은 차지 공격으로는 깨지지 않는다
        var press = Input(); press.attack = true; press.attackHeld = true;
        var held = Input(); held.attackHeld = true;
        yield return Tap(press);
        yield return Hold(0.6f, held);
        yield return Hold(1.2f, Input());
        Assert.IsTrue(debuffs.Has<FrostDebuff>(), "덜 모으면 얼음이 깨지지 않는다");

        // 가득 모아 내리찍으면 깨진다
        yield return Tap(press);
        yield return Hold(2f, held);
        Assert.IsTrue(player.Melee.Charging);
        yield return Hold(1.2f, Input());
        Assert.IsFalse(debuffs.Has<FrostDebuff>(), "가득 모은 차지 공격이 얼음을 깬다");
        Assert.IsFalse(axe.Frozen);
    }
}
