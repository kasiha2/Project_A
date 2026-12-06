using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 돌진에 휘말린 적 (관성 돌진 / E 발판 오르기 / Q 도끼 돌진 공통).
/// 1) 처음 휘말릴 때 한 번만 데미지를 받는다. 이 데미지로는 죽지 않는다(체력 1 남김).
/// 2) 날려 보내지 않고 몸 앞의 더미(pile)에 넣어 끝까지 밀고 간다.
///    더미는 몸 앞 pileMaxDepth(2칸) 안에 들쭉날쭉 뭉친다: 적마다 순번(rank)이 있고, 순번대로 몸 앞에서부터 자리를 받는다.
///    순번은 수시로 조금씩 흔들려 앞뒤가 뒤바뀌고(뒤섞임), 적은 제자리로 곧장 순간이동하지 않고 따라붙는다.
///    적이 많을수록 간격이 좁아져 2칸 안에 겹쳐 뭉친다. 더미 안의 적끼리는 부딪히지 않는다. 외형은 EnemyView.Jostle로 기울고 들썩인다.
/// 3) 더미 앞이 벽에 닿으면: 막는 벽이면 더미가 벽과 몸 사이에서 눌려 줄어들고, 다 눌리면 한꺼번에 압사.
///    이번 돌진으로 부술 수 있는 벽(관성 돌진, 충분히 빠를 때)이면 더미째 벽을 부수고 계속 민다.
/// 4) 관성 돌진은 maxCarried(10)명까지만 휘말린다. 넘치는 적은 데미지를 받고 머리 위로 튕겨 넘어간다 (Q, E는 제한 없음).
/// 5) 돌진이 끝나면(부딪힘 / 멈춤 / 끊김) 남은 적을 돌진 방향에서 30도 위로 날린다.
///    날아가다 벽에 부딪히면 죽고, 평지에 착지하면 남은 체력으로 산다(EnemyMotor.LaunchFlying).
/// 수치는 초안.
/// </summary>
public class PlayerPlow : PlayerAbility
{
    [Tooltip("돌진으로 적/벽을 밀기 시작하는 거리 (몸통 앞면 기준)")]
    public float contactMargin = 0.1f;
    [Tooltip("돌진에 처음 휘말릴 때 한 번 주는 데미지 (죽이지는 않는다)")]
    public int plowDamage = 2;
    [Tooltip("돌진이 끝날 때 적을 날리는 각도 (돌진 방향 기준 위쪽)")]
    public float launchAngle = 30f;
    [Tooltip("날리는 속도 = 돌진 속도 × 이 값 (최소/최대 사이로 제한)")]
    public float launchSpeedScale = 1.3f;
    public float launchMinSpeed = 10f;
    public float launchMaxSpeed = 22f;

    [Header("더미 (휘말린 적이 뭉치는 모양)")]
    [Tooltip("몸 앞에서 더미가 차지하는 최대 깊이 (칸)")]
    public float pileMaxDepth = 2f;
    [Tooltip("적이 적을 때의 간격 = 몸 너비 × 이 값 (많아지면 pileMaxDepth 안에 들도록 좁아진다)")]
    [Range(0.3f, 1.2f)] public float pileSpacing = 0.85f;
    [Tooltip("순번이 흔들리는 간격 (초, 최소~최대)")]
    public Vector2 shuffleInterval = new(0.15f, 0.35f);
    [Tooltip("한 번 흔들릴 때 순번이 바뀌는 폭 (1이면 바로 옆 적과 자리를 바꿀 정도)")]
    public float shuffleAmount = 1.2f;
    [Tooltip("제자리를 찾아 따라붙는 속도 = 돌진 속도 + 이 값")]
    public float settleSpeed = 8f;
    [Tooltip("자리에서 앞뒤로 들썩이는 폭 (칸, 최대 속도일 때)")]
    public float wobble = 0.1f;
    [Tooltip("관성 돌진에 한 번에 휘말리는 최대 수. 넘치면 머리 위로 튕겨 넘어간다 (Q, E는 제한 없음)")]
    public int maxCarried = 10;
    [Tooltip("넘친 적이 튕겨 넘어가는 속도 (뒤쪽, 위)")]
    public Vector2 overflowKnock = new(3.5f, 9f);

    [Header("Crush (압사)")]
    [Tooltip("적 뒤 벽까지 이 거리 안이면 벽 근처로 본다")]
    public float carryRange = 1.5f;
    [Tooltip("적과 벽 사이가 이 거리 이하로 좁아지면 벽에 끼었다고 본다")]
    public float crushGap = 0.35f;
    [Tooltip("더미가 이 두께(가장 큰 몸 너비 배율)까지 눌리면 압사")]
    [Range(0.2f, 1.2f)] public float crushThickness = 0.6f;

    /// <summary>더미 안 적 하나의 자리 정보.</summary>
    sealed class Slot
    {
        public float rank;
        public float phase;
        public float nextShuffle;
    }

    readonly HashSet<Enemy> carried = new();           // 이번 돌진에 휘말린 적 (끝에 날린다)
    readonly Dictionary<Enemy, Slot> slots = new();     // 그 가운데 몸 앞 더미에 든 적
    readonly List<Enemy> members = new();               // 더미를 순번대로
    readonly List<Enemy> boxBuf = new();
    readonly List<Enemy> crushBuf = new();
    /// <summary>이번 돌진으로 부순 벽 (같은 벽을 두 번 치지 않게).</summary>
    public readonly HashSet<Breakable> BrokenWalls = new();

    int dirX = 1;
    float speed;
    bool canBreak;
    bool wasPlowing;
    float nextRank;

    /// <summary>이번 스텝에 더미 너머 벽을 부쉈다 (관성 돌진 감속용). Step 전에 지운다.</summary>
    public bool BrokeWallThisStep { get; private set; }
    /// <summary>
    /// 지금 몸 앞에서 밀고 있는, 관성 돌진에 버티는 적 (ChargeBlocker, 방패병 등). 있으면 PlayerCharge가 돌진 속도를 점점 줄인다.
    /// 이 적은 휘말린 적(carried)이 아니라서 데미지를 받지 않고, 돌진이 끝나도 날아가지 않고, 압사하지 않는다.
    /// </summary>
    public ChargeBlocker Resisting { get; private set; }
    /// <summary>지금 더미에 든 적 수.</summary>
    public int PileCount => members.Count;
    /// <summary>지금 더미에 든 적 (순번대로).</summary>
    public IReadOnlyList<Enemy> Pile => members;
    /// <summary>지금 몸 앞 더미의 깊이 (칸).</summary>
    public float PileDepth { get; private set; }

    readonly HashSet<Enemy> resisting = new(); // 이번 돌진에 부딪혀 버티고 있는 적 (부딪힘 충격파는 한 번만)
    readonly Dictionary<Enemy, float> knockedUntil = new(); // 충격파에 밀려났거나 넘쳐서 튕긴 적: 잠깐 다시 휘말리지 않는다
    const float KnockedTime = 0.5f;

    bool IsKnocked(Enemy e) => knockedUntil.TryGetValue(e, out float t) && Time.time < t;

    static bool IsPlowState(PlayerState s) => s == PlayerState.Charge || s == PlayerState.Pull || s == PlayerState.AxeDash;
    bool Inertial => State == PlayerState.Charge;

    /// <summary>돌진 시작. canBreakWalls: 부서지는 벽 앞 더미를 압사하지 않고 벽째 부수며 밀고 나간다 (관성 돌진).</summary>
    public void Begin(int dir, bool canBreakWalls)
    {
        ReleaseAll();
        BrokenWalls.Clear();
        resisting.Clear();
        knockedUntil.Clear();
        Resisting = null;
        dirX = dir;
        canBreak = canBreakWalls;
        speed = 0f;
        nextRank = 0f;
        PileDepth = 0f;
        BrokeWallThisStep = false;
    }

    /// <summary>FixedUpdate 끝: 돌진이 끝나는 순간 남은 적을 처리하고, 돌진 중에는 적과 몸이 부딪히지 않게 한다.</summary>
    public void AfterStep(PlayerState state)
    {
        bool plowing = IsPlowState(state);
        if (wasPlowing && !plowing) End();
        wasPlowing = plowing;
        rb.excludeLayers = plowing ? P.EnemyMask : (LayerMask)0;
    }

    public void ResetAll()
    {
        wasPlowing = false;
        ReleaseAll();
        resisting.Clear();
        Resisting = null;
    }

    /// <summary>
    /// 이 벽이 이번 돌진을 막는가. 관성 돌진은 부서지는 벽을 부수며 나아가지만, 너무 느리면(PlayerCharge.chargeBreakMinSpeed 미만) 막힌다.
    /// </summary>
    bool IsBlockingWall(Collider2D wall)
    {
        if (!wall) return false;
        if (canBreak && speed >= P.Charge.chargeBreakMinSpeed && wall.TryGetComponent(out Breakable br) && br.Accepts(HitType.Charge)) return false;
        return true;
    }

    /// <summary>
    /// 돌진 한 스텝: 앞의 적을 휘말리게 하고 몸 앞 더미로 밀고 간다. 반환값: 지금 밀고 있는 적 수 (가속 저항 계산용).
    /// </summary>
    public int Step(Vector2 dir, float stepSpeed)
    {
        BrokeWallThisStep = false;
        Resisting = null;
        dirX = dir.x >= 0f ? 1 : -1;
        speed = stepSpeed;
        if (Mathf.Abs(dir.x) > 0.5f) DropEnemiesBehind(); // 거의 수직으로 날 때는 좌우 앞뒤를 가리지 않는다
        Bounds b = col.bounds;
        float frontX = b.center.x + dirX * b.extents.x;
        // 위로 튀지 않도록 수평 속도로만 민다
        Vector2 carryVel = new(dirX * Mathf.Max(stepSpeed * Mathf.Abs(dir.x), Motor.walkSpeed) * 1.05f, 0f);

        // 이미 부딪혀 버티고 있는 적은 몸 앞에 붙여 함께 밀고 간다 (조금 떨어졌다고 놓치면 돌진이 다시 가속한다)
        float pileStartX = frontX;
        foreach (var e in resisting)
        {
            if (!e || !e.Alive || !e.TryGetComponent(out ChargeBlocker blocker) || !blocker.Resists(dirX)) continue;
            float back = e.transform.position.x - dirX * e.HalfWidth;
            if ((back - frontX) * dirX > 0.6f) continue; // 멀리 떨어졌다 (돌진 방향을 틀었거나 밀려났다)
            Resisting = blocker;
            var v = new Vector2(dirX * stepSpeed * Mathf.Abs(dir.x), 0f);
            float free = e.Motor.WallDistance(dirX, P.groundMask, carryRange);
            float want = (frontX + dirX * e.HalfWidth - e.transform.position.x) * dirX;
            e.Motor.PushAhead(e.transform.position.x + dirX * Mathf.Min(want, free), v);
            pileStartX = frontX + dirX * e.HalfWidth * 2f; // 버티는 적 앞으로는 더미가 들어가지 않는다
        }

        // 몸 중심부터 더미 앞(+약간)까지 닿은 적: 도끼 끝이 아니라 몸(과 몸 앞 더미)이 닿은 적부터 휘말린다
        float reach = b.extents.x + Mathf.Max(PileDepth, 0f) + contactMargin;
        Vector2 boxCenter = new(b.center.x + dirX * reach * 0.5f, b.center.y);
        Vector2 boxSize = new(reach, b.size.y);
        bool caughtNew = false;
        foreach (var e in EnemiesInBox(boxCenter, boxSize)) caughtNew |= Catch(e);

        LayOutPile(pileStartX, carryVel, Time.fixedDeltaTime);

        if (caughtNew)
        {
            CameraRig.HitStop(0.04f);
            CameraRig.Shake(0.15f, 0.12f);
        }
        return members.Count + (Resisting ? 1 : 0);
    }

    /// <summary>상자 안의 살아 있는 적을 플레이어에게 가까운 순서로.</summary>
    List<Enemy> EnemiesInBox(Vector2 center, Vector2 size)
    {
        boxBuf.Clear();
        int n = Phys.OverlapBox(center, size, 0f, P.EnemyMask);
        for (int i = 0; i < n; i++)
            if (Phys.Overlaps[i].TryGetComponent(out Enemy e) && e.Alive && !boxBuf.Contains(e)) boxBuf.Add(e);
        byFront.dir = dirX;
        boxBuf.Sort(byFront);
        return boxBuf;
    }

    /// <summary>돌진 방향으로 플레이어에게 가까운 순서 (정렬할 때마다 람다를 만들지 않게).</summary>
    sealed class FrontOrder : IComparer<Enemy>
    {
        public int dir;
        public int Compare(Enemy a, Enemy b) => (a.transform.position.x * dir).CompareTo(b.transform.position.x * dir);
    }
    readonly FrontOrder byFront = new();

    sealed class RankOrder : IComparer<Enemy>
    {
        public Dictionary<Enemy, Slot> slots;
        public int Compare(Enemy a, Enemy b) => slots[a].rank.CompareTo(slots[b].rank);
    }
    readonly RankOrder byRank = new();

    /// <summary>
    /// 처음 휘말린 적: 한 번만 데미지 (죽이지 않는다)하고 더미에 넣는다.
    /// 관성 돌진에 버티는 적(ChargeBlocker)은 휘말리지 않고 Resisting으로 알린다 (PlayerCharge가 속도를 줄인다).
    /// 도끼 돌진(Q)·발판 오르기(E)로 들이받으면 방패병의 방패가 갈라진다.
    /// 관성 돌진으로 maxCarried명을 넘으면 넘친 적은 머리 위로 튕겨 넘어간다.
    /// </summary>
    bool Catch(Enemy e)
    {
        if (carried.Contains(e) || IsKnocked(e) || e.PlowImmune) return false;
        if (P.axe && e == P.axe.StuckEnemy) return false; // 도끼가 박힌 방패병: 그 방패가 벽이다 (Q)
        bool inertial = Inertial;
        if (inertial && e.TryGetComponent(out ChargeBlocker blocker) && (resisting.Contains(e) || blocker.Resists(dirX)))
        {
            // 관성 돌진에 버티는 적: 휘말리지 않고(데미지 없음) 몸 앞에 붙어 밀려간다. 처음 부딪힐 때 충격파로 잡몹을 밀어낸다
            Resisting = blocker;
            if (resisting.Add(e))
            {
                Bounds eb = e.Col.bounds;
                Vector2 contact = new(eb.center.x - dirX * eb.extents.x, eb.center.y);
                blocker.Impact(contact, KnockedAway);
                CameraRig.HitStop(0.06f);
            }
            return false;
        }
        if (resisting.Contains(e)) return false;
        if (inertial && carried.Count >= maxCarried)
        {
            // 넘친다: 데미지를 받고 머리 위로 튕겨 넘어간다 (돌진 중에는 몸과 부딪히지 않는다)
            e.Damage(plowDamage, true);
            e.Motor.Knock(new Vector2(-dirX * overflowKnock.x, overflowKnock.y), 0.6f);
            knockedUntil[e] = Time.time + KnockedTime * 2f;
            return false;
        }
        if (!inertial && e.Shield) e.Shield.SplitBy(dirX);
        carried.Add(e);
        AddToPile(e);
        e.Damage(plowDamage, true);
        return true;
    }

    void AddToPile(Enemy e)
    {
        if (slots.ContainsKey(e)) return;
        // 새로 휘말린 적은 더미 앞쪽에 붙는다 (조금 섞여 들어간다)
        slots[e] = new Slot
        {
            rank = nextRank + Random.Range(-0.4f, 0.4f),
            phase = Random.value * Mathf.PI * 2f,
            nextShuffle = Time.time + Random.Range(shuffleInterval.x, shuffleInterval.y),
        };
        nextRank += 1f;
        members.Add(e);
        e.Motor.SetEnemyCollision(false); // 더미 안에서는 서로 부딪히지 않고 겹쳐 뭉친다
    }

    void RemoveFromPile(Enemy e)
    {
        if (!slots.Remove(e)) return;
        members.Remove(e);
        if (e && e.Alive) e.Motor.SetEnemyCollision(true);
        if (e) e.View.Jostle(0f, 0f);
    }

    /// <summary>더미 해제 (휘말린 적 목록도 비운다). 살아 있는 적은 다른 적과의 충돌을 되살린다.</summary>
    void ReleaseAll()
    {
        foreach (var e in members)
            if (e && e.Alive) e.Motor.SetEnemyCollision(true);
        members.Clear();
        slots.Clear();
        carried.Clear();
        PileDepth = 0f;
    }

    /// <summary>
    /// 더미 자리 잡기: 순번대로 몸 앞에서부터 자리를 준다. 적이 많을수록 간격이 좁아져 pileMaxDepth 안에 뭉친다.
    /// 앞에 벽이 있으면 벽까지로 눌린다. 막는 벽에 다 눌리면 압사, 부술 수 있는 벽에 닿으면 벽째 부순다.
    /// </summary>
    void LayOutPile(float startX, Vector2 carryVel, float dt)
    {
        members.RemoveAll(e => !e || !e.Alive || !slots.ContainsKey(e));
        if (members.Count == 0) { PileDepth = 0f; return; }

        float now = Time.time;
        float level = P.Charge.ChargeLevel;
        int n = members.Count;
        float maxW = 0f, sumW = 0f;
        foreach (var e in members)
        {
            float w = e.HalfWidth * 2f;
            maxW = Mathf.Max(maxW, w);
            sumW += w;
            // 순번 흔들기: 앞뒤가 수시로 뒤바뀐다 (셋부터, 속도가 붙었을 때)
            var s = slots[e];
            if (now >= s.nextShuffle)
            {
                s.nextShuffle = now + Random.Range(shuffleInterval.x, shuffleInterval.y);
                if (n >= 3) s.rank += Random.Range(-shuffleAmount, shuffleAmount) * Mathf.Lerp(0.4f, 1f, level);
            }
        }
        byRank.slots = slots;
        members.Sort(byRank);

        // 원래 깊이: 적이 적으면 몸 너비만큼 나란히, 많으면 pileMaxDepth 안으로 겹친다
        float natural = Mathf.Min(pileMaxDepth, Mathf.Max(maxW, sumW * pileSpacing));
        float startOffset = (startX - (col.bounds.center.x + dirX * col.bounds.extents.x)) * dirX;
        float wallD = Motor.WallDistance(dirX, startOffset + natural + 0.5f, out Collider2D wallCol) - startOffset;
        // Q로 방패에 박힌 도끼를 향해 돌진 중: 그 방패가 가벽처럼 더미를 막는다 (부서지지 않는 벽처럼 눌려 압사)
        bool shieldWall = false;
        if (State == PlayerState.AxeDash && P.axe && P.axe.StuckInShield)
        {
            float frontX = col.bounds.center.x + dirX * col.bounds.extents.x;
            float d = (P.axe.StuckEnemy.Shield.FacePoint.x - frontX) * dirX - startOffset;
            if (d >= -0.1f && d < wallD) { wallD = Mathf.Max(0f, d); wallCol = null; shieldWall = true; }
        }
        bool wallAhead = (wallCol || shieldWall) && wallD <= natural + contactMargin;

        if (wallAhead && !shieldWall && !IsBlockingWall(wallCol))
        {
            // 더미 앞이 부술 수 있는 벽에 닿았다: 더미째 벽을 부수고 계속 민다
            BreakWall(wallCol);
            wallAhead = false;
        }

        float depth = wallAhead ? Mathf.Max(0f, wallD) : natural;
        PileDepth = depth + startOffset;
        if (wallAhead && depth <= maxW * crushThickness)
        {
            // 막는 벽과 몸 사이에서 다 눌렸다: 한꺼번에 압사
            CrushMembers();
            return;
        }

        float span = Mathf.Max(0f, depth - maxW);
        for (int k = 0; k < n; k++)
        {
            var e = members[k];
            var s = slots[e];
            float h = e.HalfWidth;
            float t = n > 1 ? k / (float)(n - 1) : 0f;
            float c = h + span * t + (maxW * 0.5f - h);
            if (n > 1) c += Mathf.Sin(now * 11f + s.phase) * wobble * level;
            c = Mathf.Clamp(c, Mathf.Min(h, depth - h), Mathf.Max(h, depth - h));
            float target = startX + dirX * c;

            float x = e.transform.position.x;
            float minX = startX + dirX * Mathf.Min(h, Mathf.Max(0f, depth - h)); // 몸 뒤로는 밀려나지 않는다
            if ((x - minX) * dirX < 0f) x = minX;
            x = Mathf.MoveTowards(x, target, (Mathf.Abs(carryVel.x) + settleSpeed) * dt);
            x = startX + dirX * Mathf.Min((x - startX) * dirX, Mathf.Max(0f, depth - h)); // 더미 앞 끝(벽이 있으면 벽)을 넘지 않는다
            e.Motor.PushAhead(x, carryVel);

            // 외형: 뭉칠수록 기울고, 셋째마다 한 단 들썩여 위로 얹힌 것처럼 보인다
            float crowd = Mathf.Clamp01((n - 2) / 4f);
            float tilt = Mathf.Sin(now * 9f + s.phase) * 14f * Mathf.Lerp(0.4f, 1f, level) * (n > 1 ? 1f : 0.3f);
            float lift = (k % 3 == 1 ? 0.14f : k % 3 == 2 ? 0.3f : 0f) * crowd;
            e.View.Jostle(tilt, lift);
        }
    }

    void BreakWall(Collider2D wall)
    {
        if (wall.TryGetComponent(out Breakable br) && BrokenWalls.Add(br))
            br.TakeHit(new HitInfo { damage = 99, type = HitType.Charge, point = wall.bounds.center, power = P.Charge.ChargeLevel });
        BrokeWallThisStep = true;
    }

    void CrushMembers()
    {
        crushBuf.Clear();
        crushBuf.AddRange(members);
        foreach (var e in crushBuf) RemoveFromPile(e);
        CrushAll(crushBuf, dirX);
        foreach (var e in crushBuf) carried.Remove(e);
        PileDepth = 0f;
    }

    /// <summary>충격파에 밀려난 잡몹: 더 이상 휘말린 적이 아니다 (돌진이 끝나도 날리지 않는다).</summary>
    void KnockedAway(Enemy e)
    {
        knockedUntil[e] = Time.time + KnockedTime;
        carried.Remove(e);
        RemoveFromPile(e);
    }

    /// <summary>몸보다 뒤로 빠진 적은 더 이상 휘말린 적이 아니다 (돌진이 끝날 때 날리지 않는다).</summary>
    void DropEnemiesBehind()
    {
        if (carried.Count == 0) return;
        float centerX = col.bounds.center.x;
        crushBuf.Clear();
        foreach (var e in carried)
            if (!e || !e.Alive || (e.transform.position.x - centerX) * dirX < 0f) crushBuf.Add(e);
        foreach (var e in crushBuf)
        {
            carried.Remove(e);
            RemoveFromPile(e);
        }
    }

    /// <summary>
    /// 여럿을 동시에 압사. 히트스톱/흔들림은 한 번만, 많이 터뜨릴수록 크게 (뭉친 적을 한 번에 박살 내는 쾌감).
    /// 버틴 적(네임드)은 휘청이며 남는다.
    /// </summary>
    static void CrushAll(List<Enemy> list, int dir)
    {
        int count = 0;
        Vector2 sum = Vector2.zero;
        foreach (var e in list)
        {
            if (!e || !e.Alive) continue;
            sum += (Vector2)e.Col.bounds.center;
            e.Crush(dir, false);
            count++;
        }
        if (count == 0) return;
        int k = Mathf.Min(count, 10);
        CameraRig.HitStop(0.12f + 0.01f * k);
        CameraRig.Shake(0.5f + 0.05f * k, 0.35f + 0.015f * k);
        CameraRig.ScreenFlash(Mathf.Min(1f, 0.7f + 0.04f * k)); // 압사: 가장 큰 쾌감이므로 화면도 번쩍인다
        if (count >= 5)
        {
            // 한 무더기를 한 번에: 벽에서 피보라처럼 터진다
            Vector2 c = sum / count;
            Effects.CircleWave(c, 1.5f + 0.15f * k, new Color(1f, 0.85f, 0.7f, 0.9f), 0.3f);
            Effects.Debris(new Bounds(c, new Vector3(1.2f, 1.6f, 0f)), new Color(0.55f, 0.08f, 0.06f), 8 + 3 * k, new Vector2(-dir * 7f, 5f), 1.6f);
        }
    }

    // ── 벽에 부딪힌 순간 (관성 돌진 / 도끼 돌진) ──

    /// <summary>몸 앞/몸과 겹친 적과 더미도 휘말린 것으로 본다.</summary>
    public void GatherAtImpact(int dir)
    {
        Bounds b = col.bounds;
        int n = Phys.OverlapBox((Vector2)b.center + new Vector2(dir * b.extents.x * 0.5f, 0f), new Vector2(b.size.x + 1.2f, b.size.y), 0f, P.EnemyMask);
        for (int i = 0; i < n; i++)
            if (Phys.Overlaps[i].TryGetComponent(out Enemy e) && e.Alive && !resisting.Contains(e) && !e.PlowImmune) carried.Add(e); // 버티는 적은 압사하지 않는다
        foreach (var e in members) if (e && e.Alive) carried.Add(e);
    }

    /// <summary>
    /// 휘말린 적을 한꺼번에 압사한다. nearWallOnly면 벽 앞(벽까지 carryRange×2 안)의 적만.
    /// 압사한 적은 휘말린 적에서 빠진다.
    /// </summary>
    public void CrushCarried(int dir, bool nearWallOnly)
    {
        crushBuf.Clear();
        foreach (var e in carried)
        {
            if (!e || !e.Alive) continue;
            if (nearWallOnly && e.Motor.WallDistance(dir, P.groundMask, carryRange * 2f) > carryRange * 2f) continue;
            crushBuf.Add(e);
        }
        foreach (var e in crushBuf) RemoveFromPile(e);
        CrushAll(crushBuf, dir);
        foreach (var e in crushBuf) carried.Remove(e);
    }

    /// <summary>돌진이 끝났다: 더미가 막는 벽에 몸으로 눌려 있으면 압사, 나머지 휘말린 적은 날린다.</summary>
    void End()
    {
        if (members.Count > 0)
        {
            float maxW = 0f;
            foreach (var e in members) if (e) maxW = Mathf.Max(maxW, e.HalfWidth * 2f);
            float wallD = Motor.WallDistance(dirX, maxW + carryRange, out Collider2D wallCol);
            if (wallCol && IsBlockingWall(wallCol) && wallD <= maxW + crushGap) CrushMembers();
        }
        Launch(dirX, speed);
        resisting.Clear(); // 버티던 적은 날리지 않는다 (그 자리에 남는다)
        Resisting = null;
    }

    /// <summary>휘말린 적을 돌진 방향에서 launchAngle도 위로 날린다. 함께 날려진 적들은 날아가는 동안 서로 부딪히지 않는다.</summary>
    public void Launch(int dir, float launchFrom)
    {
        float s = Mathf.Clamp(launchFrom * launchSpeedScale, launchMinSpeed, launchMaxSpeed);
        float rad = launchAngle * Mathf.Deg2Rad;
        Vector2 v = new Vector2(dir * Mathf.Cos(rad), Mathf.Sin(rad)) * s;
        crushBuf.Clear();
        crushBuf.AddRange(members);
        foreach (var e in crushBuf) RemoveFromPile(e);
        foreach (var e in carried)
            if (e && e.Alive) e.Motor.LaunchFlying(v, P.groundMask, carried);
        carried.Clear();
        PileDepth = 0f;
    }
}
