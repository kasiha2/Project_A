using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 돌진에 휘말린 적 (관성 돌진 / E 발판 오르기 / Q 도끼 돌진 공통).
/// 1) 처음 휘말릴 때 한 번만 데미지를 받는다. 이 데미지로는 죽지 않는다(체력 1 남김).
/// 2) 날려 보내지 않고 몸 앞에 붙여 끝까지 밀고 간다. 맞닿은 적들은 앞 적에 바짝 붙어 줄로 밀린다.
/// 3) 밀리던 적이 벽에 닿으면 다른 적과의 충돌이 사라지며 벽 앞에 겹겹이 쌓인다(더미).
///    플레이어가 더미에 닿는 순간: 막는 벽이면 한꺼번에 압사, 이번 돌진으로 부술 수 있는 벽이면 더미째 벽을 부수고 계속 민다.
/// 4) 돌진이 끝나면(부딪힘 / 멈춤 / 끊김) 남은 적을 돌진 방향에서 30도 위로 날린다.
///    날아가다 벽에 부딪히면 죽고, 평지에 착지하면 남은 체력으로 산다(EnemyMotor.LaunchFlying).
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

    [Header("Crush (압사)")]
    [Tooltip("적 뒤 벽까지 이 거리 안이면 벽 근처로 본다")]
    public float carryRange = 1.5f;
    [Tooltip("적과 벽 사이가 이 거리 이하로 좁아지면 벽에 끼었다고 본다")]
    public float crushGap = 0.35f;

    readonly HashSet<Enemy> carried = new();     // 이번 돌진에 휘말린 적
    readonly HashSet<Enemy> compressing = new(); // 벽 앞 더미 (다른 적과 충돌 꺼짐)
    readonly List<Enemy> chainBuf = new();
    readonly List<Enemy> boxBuf = new();
    readonly List<Enemy> crushBuf = new();
    /// <summary>이번 돌진으로 부순 벽 (같은 벽을 두 번 치지 않게).</summary>
    public readonly HashSet<Breakable> BrokenWalls = new();

    int dirX = 1;
    float speed;
    bool canBreak;
    Collider2D pileWall;  // 더미가 쌓인 벽
    bool wasPlowing;

    /// <summary>이번 스텝에 더미 너머 벽을 부쉈다 (관성 돌진 감속용). Step 전에 지운다.</summary>
    public bool BrokeWallThisStep { get; private set; }

    static bool IsPlowState(PlayerState s) => s == PlayerState.Charge || s == PlayerState.Pull || s == PlayerState.AxeDash;

    /// <summary>돌진 시작. canBreakWalls: 부서지는 벽 앞 더미를 압사하지 않고 벽째 부수며 밀고 나간다 (관성 돌진).</summary>
    public void Begin(int dir, bool canBreakWalls)
    {
        carried.Clear();
        ClearCompress();
        BrokenWalls.Clear();
        dirX = dir;
        canBreak = canBreakWalls;
        speed = 0f;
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
        carried.Clear();
        ClearCompress();
    }

    /// <summary>이 벽이 이번 돌진을 막는가 (부술 수 있는 벽이면 막지 않는다).</summary>
    bool IsBlockingWall(Collider2D wall)
    {
        if (!wall) return false;
        if (canBreak && wall.TryGetComponent(out Breakable br) && br.Accepts(HitType.Charge)) return false;
        return true;
    }

    /// <summary>
    /// 돌진 한 스텝: 앞의 적을 휘말리게 하고 몸 앞에서 밀고 간다. 반환값: 지금 밀고 있는 적 수 (가속 저항 계산용).
    /// </summary>
    public int Step(Vector2 dir, float stepSpeed)
    {
        BrokeWallThisStep = false;
        dirX = dir.x >= 0f ? 1 : -1;
        speed = stepSpeed;
        if (Mathf.Abs(dir.x) > 0.5f) DropEnemiesBehind(); // 거의 수직으로 날 때는 좌우 앞뒤를 가리지 않는다
        Bounds b = col.bounds;
        float frontX = b.center.x + dirX * b.extents.x;
        // 몸 중심부터 몸통 앞면(+약간)까지 덮는 상자: 도끼 끝이 아니라 몸이 닿은 적부터 밀린다
        Vector2 boxCenter = new(b.center.x + dirX * (b.extents.x + contactMargin) * 0.5f, b.center.y);
        Vector2 boxSize = new(b.extents.x + contactMargin, b.size.y);
        // 위로 튀지 않도록 수평 속도로만 민다
        Vector2 carryVel = new(dirX * Mathf.Max(stepSpeed * Mathf.Abs(dir.x), Motor.walkSpeed) * 1.05f, 0f);

        var list = EnemiesInBox(boxCenter, boxSize);
        if (list.Count == 0)
        {
            PinCarriedAtWall();
            UpdateCompress();
            return 0;
        }

        bool caughtNew = false;
        foreach (var e in list) caughtNew |= Catch(e);

        // 몸 앞에서부터 맞닿은 적들의 줄
        var chain = BuildChain(list[0]);
        foreach (var e in chain) if (e.Alive) caughtNew |= Catch(e);

        // 벽에 닿은 적은 다른 적과의 충돌이 사라지며 벽 앞에 쌓인다
        PinCarriedAtWall();

        int pushing = chain.Count;
        foreach (var e in list)
        {
            if (!chain.Contains(e)) pushing++;
            if (compressing.Contains(e)) continue;
            if (!PullInFront(e, frontX, carryVel)) e.Motor.Carry(carryVel);
        }

        // 줄째로 밀기: 앞 적에 바짝 붙여 쌓는다 (벽 앞 더미에 들어간 적은 건너뛴다 → 뒤 적이 지나쳐 간다)
        Enemy prev = null;
        foreach (var e in chain)
        {
            if (!e.Alive) continue;
            if (compressing.Contains(e)) { prev = null; continue; }
            if (prev != null)
            {
                float want = prev.transform.position.x + dirX * (prev.HalfWidth + e.HalfWidth);
                float delta = (want - e.transform.position.x) * dirX; // >0: 겹침(밀어냄), <0: 틈(당겨 붙임)
                if (Mathf.Abs(delta) > 0.01f)
                {
                    float wallFree = e.Motor.WallDistance(dirX, P.groundMask, carryRange * 2f);
                    e.Motor.PushAhead(e.transform.position.x + dirX * Mathf.Min(delta, wallFree), carryVel);
                }
                else e.Motor.Carry(carryVel);
            }
            else if (!list.Contains(e)) e.Motor.Carry(carryVel);
            prev = e;
        }

        UpdateCompress();

        if (caughtNew)
        {
            CameraRig.HitStop(0.04f);
            CameraRig.Shake(0.15f, 0.12f);
        }
        return pushing;
    }

    /// <summary>first부터 앞쪽으로 맞닿은 적을 따라간다. 막는 벽에 끼어 있는 적에서 멈춘다.</summary>
    List<Enemy> BuildChain(Enemy first)
    {
        chainBuf.Clear();
        var cur = first;
        for (int i = 0; i < 16 && cur; i++)
        {
            chainBuf.Add(cur);
            float wall = cur.Motor.WallDistance(dirX, P.groundMask, carryRange, out Collider2D wallCol);
            if (wall <= crushGap && IsBlockingWall(wallCol)) break;
            var next = cur.Motor.NextEnemyAhead(dirX, P.EnemyMask, crushGap, out _);
            if (!next || chainBuf.Contains(next)) break;
            cur = next;
        }
        return chainBuf;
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

    /// <summary>몸 앞쪽 가장자리보다 뒤에 있으면 앞으로 끌어다 붙인다. 벽/앞 적과 겹치지 않는 만큼만.</summary>
    bool PullInFront(Enemy e, float frontX, Vector2 velocity)
    {
        float wantX = frontX + dirX * e.HalfWidth;
        float behind = (wantX - e.transform.position.x) * dirX;
        if (behind <= 0f) return false;
        float free = e.Motor.FreeDistance(dirX, P.groundMask, P.EnemyMask, carryRange);
        e.Motor.PushAhead(e.transform.position.x + dirX * Mathf.Min(behind, free), velocity);
        return true;
    }

    /// <summary>처음 휘말린 적: 한 번만 데미지 (죽이지 않는다).</summary>
    bool Catch(Enemy e)
    {
        if (!carried.Add(e)) return false;
        e.Damage(plowDamage, true);
        return true;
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
            if (e && compressing.Remove(e) && e.Alive) e.Motor.SetEnemyCollision(true);
        }
    }

    // ── 벽 앞 더미 ──

    /// <summary>휘말린 적 가운데 벽에 닿은 적을 더미에 넣는다 (부서지는 벽 앞도 포함: 몸 뒤로 밀려나지 않게).</summary>
    void PinCarriedAtWall()
    {
        foreach (var e in carried)
        {
            if (!e || !e.Alive || compressing.Contains(e)) continue;
            float wall = e.Motor.WallDistance(dirX, P.groundMask, carryRange, out Collider2D wallCol);
            if (wall <= crushGap && wallCol) AddToCompress(e, wallCol);
        }
    }

    void AddToCompress(Enemy e, Collider2D wall)
    {
        if (!e || !e.Alive || !compressing.Add(e)) return;
        if (!pileWall || !pileWall.gameObject.activeInHierarchy) pileWall = wall;
        e.Motor.SetEnemyCollision(false);
    }

    float PileWidth()
    {
        float w = 0f;
        foreach (var e in compressing) if (e) w = Mathf.Max(w, e.HalfWidth * 2f);
        return w;
    }

    /// <summary>더미의 적들을 벽에 붙여 둔다. 플레이어 → 더미 → 벽으로 끼는 순간 압사(막는 벽) 또는 벽째 부수기(부술 수 있는 벽).</summary>
    void UpdateCompress()
    {
        if (compressing.Count == 0) return;
        compressing.RemoveWhere(e => !e || !e.Alive);
        if (compressing.Count == 0) { ClearCompress(); return; }

        foreach (var e in compressing)
        {
            float w = e.Motor.WallDistance(dirX, P.groundMask, carryRange * 2f);
            if (w > 0.01f && !float.IsInfinity(w)) e.Motor.PushAhead(e.transform.position.x + dirX * w, Vector2.zero);
            else e.Motor.Carry(Vector2.zero);
        }

        float pile = PileWidth();
        if (Motor.WallDistance(dirX, pile + carryRange) > pile + crushGap) return;
        if (pileWall && pileWall.gameObject.activeInHierarchy && !IsBlockingWall(pileWall)) BreakPileWall();
        else CrushPile();
    }

    void BreakPileWall()
    {
        if (pileWall.TryGetComponent(out Breakable br) && BrokenWalls.Add(br))
            br.TakeHit(new HitInfo { damage = 99, type = HitType.Charge, point = pileWall.bounds.center, power = P.Charge.ChargeLevel });
        BrokeWallThisStep = true;
        ClearCompress();
    }

    void CrushPile()
    {
        crushBuf.Clear();
        foreach (var e in compressing) if (e && e.Alive) crushBuf.Add(e);
        CrushAll(crushBuf, dirX);
        ClearCompress();
    }

    /// <summary>더미 해제: 살아 있는 적은 다른 적과의 충돌을 되살린다.</summary>
    void ClearCompress()
    {
        foreach (var e in compressing)
            if (e && e.Alive) e.Motor.SetEnemyCollision(true);
        compressing.Clear();
        pileWall = null;
    }

    /// <summary>줄 전체를 동시에 압사. 히트스톱/흔들림은 한 번만.</summary>
    static void CrushAll(List<Enemy> list, int dir)
    {
        int count = 0;
        foreach (var e in list)
        {
            if (!e || !e.Alive) continue;
            e.Crush(dir, false);
            count++;
        }
        if (count == 0) return;
        CameraRig.HitStop(0.12f + 0.02f * Mathf.Min(count, 4));
        CameraRig.Shake(0.5f + 0.05f * Mathf.Min(count, 4), 0.35f);
    }

    // ── 벽에 부딪힌 순간 (관성 돌진 / 도끼 돌진) ──

    /// <summary>몸 앞/몸과 겹친 적과 벽 앞 더미도 휘말린 것으로 본다.</summary>
    public void GatherAtImpact(int dir)
    {
        Bounds b = col.bounds;
        int n = Phys.OverlapBox((Vector2)b.center + new Vector2(dir * b.extents.x * 0.5f, 0f), new Vector2(b.size.x + 1.2f, b.size.y), 0f, P.EnemyMask);
        for (int i = 0; i < n; i++)
            if (Phys.Overlaps[i].TryGetComponent(out Enemy e) && e.Alive) carried.Add(e);
        foreach (var e in compressing) if (e && e.Alive) carried.Add(e);
    }

    /// <summary>
    /// 휘말린 적을 한꺼번에 압사한다. nearWallOnly면 벽 앞(더미, 또는 벽까지 carryRange×2 안)의 적만.
    /// 압사한 적은 휘말린 적에서 빠진다. 더미는 해제된다.
    /// </summary>
    public void CrushCarried(int dir, bool nearWallOnly)
    {
        crushBuf.Clear();
        foreach (var e in carried)
        {
            if (!e || !e.Alive) continue;
            if (nearWallOnly && !compressing.Contains(e) && e.Motor.WallDistance(dir, P.groundMask, carryRange * 2f) > carryRange * 2f) continue;
            crushBuf.Add(e);
        }
        CrushAll(crushBuf, dir);
        foreach (var e in crushBuf) carried.Remove(e);
        ClearCompress();
    }

    /// <summary>돌진이 끝났다: 벽 앞 더미는 플레이어가 가까이 있으면 압사(막는 벽일 때), 나머지 휘말린 적은 날린다.</summary>
    void End()
    {
        if (compressing.Count > 0)
        {
            compressing.RemoveWhere(e => !e || !e.Alive);
            float pile = PileWidth();
            bool blocking = !pileWall || !pileWall.gameObject.activeInHierarchy || IsBlockingWall(pileWall);
            if (compressing.Count > 0 && blocking && Motor.WallDistance(dirX, pile + carryRange) <= pile + carryRange)
                CrushPile();
            else
                ClearCompress();
        }
        Launch(dirX, speed);
    }

    /// <summary>휘말린 적을 돌진 방향에서 launchAngle도 위로 날린다. 함께 날려진 적들은 날아가는 동안 서로 부딪히지 않는다.</summary>
    public void Launch(int dir, float launchFrom)
    {
        float s = Mathf.Clamp(launchFrom * launchSpeedScale, launchMinSpeed, launchMaxSpeed);
        float rad = launchAngle * Mathf.Deg2Rad;
        Vector2 v = new Vector2(dir * Mathf.Cos(rad), Mathf.Sin(rad)) * s;
        foreach (var e in carried)
            if (e && e.Alive) e.Motor.LaunchFlying(v, P.groundMask, carried);
        carried.Clear();
    }
}
