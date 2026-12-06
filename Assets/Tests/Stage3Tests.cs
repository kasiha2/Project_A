using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// 스테이지 3 (왕국 성하, 일반 필드): 씬 구성, 높이 규칙, 돌진 구간 배치(적 3 + 벽),
/// 기사(잡몹)와 성기사(디버프 엘리트)의 배치, 성문 앞 헌금함과 클리어.
/// </summary>
public class Stage3Tests : GameplayTestBase
{
    protected override string SceneName => "Stage3";

    static float Height(string name) => FindInScene(name).transform.lossyScale.y;

    [UnityTest]
    public IEnumerator Stage3_Loads_AsAKingdomField()
    {
        yield return null;
        Assert.IsNotNull(StageFlow.Instance);
        Assert.IsNull(Object.FindAnyObjectByType<BossArena>(), "일반 필드다");
        Assert.IsNotNull(Object.FindAnyObjectByType<StageExit>());
        Assert.IsNotNull(Object.FindAnyObjectByType<DonationBox>(), "성문 앞에 쉬어 가는 헌금함");
        Assert.IsTrue(Object.FindObjectsByType<WantedPoster>().Any(p => p.title.Contains("파문자")), "주인공의 수배서");
    }

    [UnityTest]
    public IEnumerator Stage3_Heights_FollowSuperJumpRules()
    {
        yield return null;
        Assert.AreEqual(2.2f, Height("S3_LowWall"), 0.01f);
        Assert.AreEqual(2.2f, Height("S3_CourtLowWall"), 0.01f);
        Assert.Less(Height("S3_Roof"), 4.5f, "지붕은 슈퍼 점프로 오른다");
        Assert.Less(Height("S3_Watchtower"), 4.5f, "망루는 슈퍼 점프로 오른다");
        Assert.GreaterOrEqual(Height("S3_InnerWall"), 5f, "약한 바닥을 깨야 안뜰로 내려간다");
        var tower = FindInScene("S3_Watchtower").GetComponent<Collider2D>().bounds;
        var weak = FindInScene("S3_WeakFloor (Slam 3+)").GetComponent<Collider2D>().bounds;
        Assert.GreaterOrEqual(tower.max.y - weak.max.y, 3f, "망루에서 떨어지면 약한 바닥이 부서지는 높이");
    }

    [UnityTest]
    public IEnumerator Stage3_DashSpots_ShowThreeEnemiesBeforeAWall()
    {
        yield return null;
        foreach (var name in new[] { "S3_LowWall", "S3_CartBarricade", "S3_CourtBarricade", "S3_ShieldBarricade", "S3_CourtLowWall" })
        {
            var wall = FindInScene(name).GetComponent<Collider2D>().bounds;
            var es = EnemiesBetween(wall.min.x - 6f, wall.min.x).Where(e => Mathf.Abs(e.Col.bounds.min.y - wall.min.y) < 0.5f).ToArray();
            Assert.AreEqual(3, es.Length, name + " 앞에 적 3명");
            Assert.IsTrue(es.All(e => e.GetComponent<EnemyBrain>().holdGround), name + " 앞의 적은 자리를 지킨다");
        }
    }

    [UnityTest]
    public IEnumerator Stage3_KnightsFirst_PaladinsNearTheCastle()
    {
        // 처음에는 기사(잡몹)만, 성에 가까워질수록 성기사. 컨셉과 상관없는 디버프(족쇄, 연막)는 하나씩
        yield return null;
        var all = Object.FindObjectsByType<Enemy>();
        var elites = all.Where(e => e.data.payload).ToArray();
        Assert.IsTrue(elites.Where(e => e.data.name.StartsWith("S3_Paladin")).All(e => e.transform.position.x > 85f), "성기사는 성벽부터");
        Assert.AreEqual(1, elites.Count(e => e.data.payload is ShackleDef), "족쇄는 하나만");
        Assert.AreEqual(1, elites.Count(e => e.data.payload is BlindDef), "연막은 하나만");
        Assert.IsTrue(elites.Any(e => e.data.payload is FrostDef), "성기사가 서리를 건다");
        var grunts = all.Where(e => e.Grade == EnemyGrade.Grunt).ToArray();
        Assert.IsTrue(grunts.Any(e => e.GetComponent<EnemyAttacker>().kind == EnemyAttacker.Kind.Ranged), "원거리 일반 기사(석궁)도 잡몹");
    }

    [UnityTest]
    public IEnumerator GateEnd_ClearsStage()
    {
        // 성 정문은 부수고 들어간다 (2026-12-06): 걸어서는 막히고, 부순 뒤 들어가면 돌파
        player.Debuffs.autoRestart = false;
        var gate = FindInScene("S3_CastleGate");
        Assert.IsNotNull(gate, "성 정문 가벽");
        yield return TeleportAndSettle(new Vector2(192.5f, -0.8f), 0.1f);
        yield return Hold(1f, Input(1f));
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.AreNotEqual(StageFlow.Phase.Clear, StageFlow.Instance.Current, "성문이 막고 있으면 들어가지 못한다");
        gate.GetComponent<Breakable>().TakeHit(new HitInfo { damage = 99, type = HitType.Charge, point = gate.transform.position, power = 1f });
        yield return Hold(1.5f, Input(1f));
        yield return new WaitForSecondsRealtime(1.2f);
        Assert.AreEqual(StageFlow.Phase.Clear, StageFlow.Instance.Current, "성문을 부수고 들어가면 돌파");
    }
}
