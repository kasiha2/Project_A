using UnityEngine;

/// <summary>
/// 적의 대사 (Enemy.data.barks): 발견했을 때, 맞고 버텼을 때 머리 위에 말풍선을 띄운다.
/// 화면이 대사로 뒤덮이지 않게 모든 적이 함께 쓰는 간격(globalGap)을 둔다.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class EnemyBarks : MonoBehaviour
{
    [Tooltip("어떤 적이든 대사 사이에 두는 최소 간격 (실제 시간)")]
    public static float globalGap = 1.1f;
    static float nextAllowed;

    Enemy self;
    EnemyBrain brain;
    BarkSet set;

    void Awake()
    {
        self = GetComponent<Enemy>();
        brain = GetComponent<EnemyBrain>();
        set = self.data ? self.data.barks : null;
        if (!set) enabled = false;
    }

    void Start()
    {
        if (!set) return;
        if (brain) brain.Noticed += OnNoticed;
        self.Hit += OnHit;
    }

    void OnDestroy()
    {
        if (brain) brain.Noticed -= OnNoticed;
        if (self) self.Hit -= OnHit;
    }

    void OnNoticed() => TrySay(set.notice);

    void OnHit(HitInfo hit)
    {
        // 맞은 뒤에도 살아 있을 때만 (한 방에 죽는 잡몹은 비명을 지를 틈이 없다)
        if (self.Hp - hit.damage > 0) TrySay(set.hurt);
    }

    void TrySay(string[] lines)
    {
        if (Time.unscaledTime < nextAllowed || Random.value > set.chance) return;
        string line = BarkSet.Pick(lines);
        if (string.IsNullOrEmpty(line)) return;
        nextAllowed = Time.unscaledTime + globalGap;
        Say(self, line, set.color);
    }

    /// <summary>적의 머리 위에 붙어 다니는 말풍선 (수장 대사도 쓴다).</summary>
    public static void Say(Enemy e, string line, Color color, float life = 1.8f, float size = 0.24f) =>
        WorldText.Say(line, Vector2.zero, color, life, size, e.transform, new Vector2(0f, e.Col.bounds.extents.y + 0.55f));
}
