using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 함께 싸우는 수장들의 공격 차례: 한 번에 maxActing명만 패턴을 쓴다 (나머지는 자리를 잡으며 기다린다).
/// 한 명이 패턴을 끝내면 turnGap 동안은 아무도 새로 시작하지 않아 숨 돌릴 틈이 생긴다.
/// 한 명이 쓰러지면 남은 수장이 강해지고(Enrage), 동시에 공격하는 수가 늘어난다. 수치는 초안.
/// </summary>
public class BossGroup : MonoBehaviour
{
    public BossBase[] bosses = new BossBase[0];

    /// <summary>아레나의 발판: 수장들이 뛰어올라 위아래로 흩어진다 (가운데 x, 윗면 y, 반너비).</summary>
    [System.Serializable]
    public struct Platform
    {
        public float x, top, halfWidth;
        public Platform(float x, float top, float halfWidth) { this.x = x; this.top = top; this.halfWidth = halfWidth; }
    }
    public Platform[] platforms = new Platform[0];
    [Tooltip("셋이 모두 살아 있을 때 동시에 패턴을 쓰는 수")]
    public int maxActingFull = 1;
    [Tooltip("한 명이라도 쓰러진 뒤 동시에 패턴을 쓰는 수")]
    public int maxActingAfterLoss = 2;
    [Tooltip("한 명이 패턴을 끝낸 뒤 다음 패턴이 시작되기까지 쉬는 시간")]
    public float turnGap = 0.45f;

    public bool Fighting { get; private set; }
    public bool Defeated { get; private set; }
    public int AliveCount
    {
        get
        {
            int n = 0;
            foreach (var b in bosses) if (b && b.Alive) n++;
            return n;
        }
    }
    public int MaxActing => AliveCount >= bosses.Length ? maxActingFull : maxActingAfterLoss;
    public int ActingCount => acting.Count;

    public event System.Action<BossBase> BossDefeated;
    public event System.Action AllDefeated;

    readonly List<BossBase> acting = new();
    float gapTimer;

    public void Begin()
    {
        if (Fighting || Defeated) return;
        Fighting = true;
        for (int i = 0; i < bosses.Length; i++)
            if (bosses[i]) bosses[i].BeginFight(this, 0.6f + i * 0.9f); // 첫 공격도 차례대로
    }

    void Update()
    {
        if (gapTimer > 0f) gapTimer -= Time.deltaTime;
    }

    /// <summary>패턴을 시작해도 되는가. 되면 차례를 잡는다.</summary>
    public bool TryAcquire(BossBase b)
    {
        if (!Fighting) return false;
        if (acting.Contains(b)) return true;
        acting.RemoveAll(x => !x || !x.Alive);
        if (gapTimer > 0f || acting.Count >= MaxActing) return false;
        acting.Add(b);
        return true;
    }

    public void Release(BossBase b)
    {
        if (acting.Remove(b)) gapTimer = turnGap;
    }

    /// <summary>수장 하나가 쓰러졌다 (BossBase가 부른다).</summary>
    public void OnBossDied(BossBase b)
    {
        acting.Remove(b);
        BossDefeated?.Invoke(b);
        if (AliveCount == 0)
        {
            Fighting = false;
            Defeated = true;
            AllDefeated?.Invoke();
            return;
        }
        foreach (var o in bosses)
            if (o && o != b && o.Alive) o.Enrage();
    }
}
