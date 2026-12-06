using UnityEngine;

/// <summary>
/// 적 스프라이트: 상태에 맞는 자세 그림을 이름으로 골라 그린다 (EnemySprites).
/// 도형 몸(Body)은 숨기고, 발에 선 스프라이트를 EnemyView의 몸으로 바꿔 끼운다
/// (맞은 자세의 꺾임, 더미 안 기울기, 히트스톱 떨림, 체력·예고·스턴 색은 EnemyView가 그대로 건다).
/// Enemy가 실행 때 자기 데이터 이름으로 그림 묶음을 찾으면 붙인다 (씬을 다시 만들지 않아도 된다).
///
/// 자세 이름 후보 (그림 묶음마다 있는 것만 쓴다):
/// 서기 idle / 걷기 walk_a·walk_b 또는 walk(+idle 번갈아) / 달리기 run·flee / 놀람 surprised·spot /
/// 예고 windup·cast_windup·draw·aim·mace_windup·slam_windup / 공격 strike·cast·release·shoot·mace_strike·slam·attack·throw /
/// 맞음 hurt / 휘청 stagger / 스턴 stunned / 더미 crushed / 날아감 launched / 공중제비 tumble.
/// 방패가 깨진 뒤에는 이름 뒤에 2가 붙은 그림(아우렐), 없으면 broken(방패병).
/// 수장은 BossBase.PoseHint로 패턴마다 그림을 직접 고른다.
/// </summary>
[DefaultExecutionOrder(100)]
public class EnemySpriteView : MonoBehaviour
{
    EnemySprites set;
    Enemy self;
    EnemyAttacker attacker;
    EnemyBrain brain;
    BossBase boss;
    EnemyThief thief;
    SpriteRenderer sr;
    float walkDistance, strikeHold;
    bool wasStriking;

    static readonly string[] MeleeWindup = { "windup", "mace_windup", "slam_windup", "attack", "cast_windup", "draw", "aim" };
    static readonly string[] MeleeStrike = { "strike", "mace_strike", "slam", "attack", "cast", "release", "shoot", "throw" };
    static readonly string[] RangedWindup = { "draw", "aim", "cast_windup", "windup", "curse", "throw" };
    static readonly string[] RangedStrike = { "release", "shoot", "cast", "throw", "strike" };

    public string CurrentPose { get; private set; } = "";

    public void Init(EnemySprites sprites) => set = sprites;

    void Start()
    {
        self = GetComponent<Enemy>();
        attacker = GetComponent<EnemyAttacker>();
        brain = GetComponent<EnemyBrain>();
        boss = GetComponent<BossBase>();
        thief = GetComponent<EnemyThief>();
        if (!set || !self.View.body) { enabled = false; return; }

        var old = self.View.body;
        old.enabled = false;
        var go = new GameObject("Sprite");
        go.transform.SetParent(transform, false);
        // 발: 콜라이더 아래 끝
        var box = self.Col as BoxCollider2D;
        float feet = box ? box.offset.y - box.size.y * 0.5f : -self.Col.bounds.extents.y;
        go.transform.localPosition = new Vector3(0f, feet, 0f);
        go.transform.localScale = Vector3.one * set.scale;
        sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = old.sortingOrder;
        sr.sprite = set.First("idle", "walk", "taunt");
        Color tint = self.data ? Color.Lerp(Color.white, self.data.color, set.dataTint) : Color.white;
        tint.a = 1f;
        self.View.SetBody(sr, tint);
        if (self.Shield && (set.Get("broken") || set.Get("idle2"))) self.Shield.showPlate = false; // 방패가 그림에 있다
    }

    void Update()
    {
        if (!sr) return;
        float dt = Time.deltaTime;
        var v = self.Motor.Velocity;
        if (self.Motor.Grounded) walkDistance += Mathf.Abs(v.x) * dt;

        bool striking = attacker && attacker.Striking;
        if (wasStriking && !striking) strikeHold = 0.3f; // 판정이 나간 뒤 공격 자세를 잠깐 붙잡는다
        wasStriking = striking;
        if (strikeHold > 0f) strikeHold -= dt;

        var s = Choose(v);
        if (s) sr.sprite = s;
        sr.flipX = self.FacingX < 0;
    }

    Sprite Pick(string name, out string chosen)
    {
        chosen = name;
        // 방패가 깨진 뒤: name2 → broken
        if (self.Shield && !self.Shield.Intact)
        {
            string n2 = Broken(name);
            var s2 = set.Get(n2);
            if (s2) { chosen = n2; return s2; }
            if (name.StartsWith("walk", System.StringComparison.Ordinal) && set.Get("walk2")) { chosen = "walk2"; return set.Get("walk2"); }
            var b = set.Get("broken");
            if (b) { chosen = "broken"; return b; }
            var i2 = set.Get("idle2"); // 방패를 든 그림밖에 없는 자세는 방패 없는 서기로
            if (i2 && set.Get(name)) { chosen = "idle2"; return i2; }
        }
        return set.Get(name);
    }

    // 자세 후보 목록 (앞에서부터 있는 그림을 쓴다). 매 프레임 배열을 새로 만들지 않게 미리 만들어 둔다.
    static readonly string[] P_beg_taunt = { "beg", "taunt" };
    static readonly string[] P_crushed_hurt_stagger = { "crushed", "hurt", "stagger" };
    static readonly string[] P_hop_launched_idle = { "hop", "launched", "idle" };
    static readonly string[] P_hurt_stagger = { "hurt", "stagger" };
    static readonly string[] P_idle = { "idle" };
    static readonly string[] P_idle_taunt_walk = { "idle", "taunt", "walk" };
    static readonly string[] P_idle_walk = { "idle", "walk" };
    static readonly string[] P_launched_tumble_hurt = { "launched", "tumble", "hurt" };
    static readonly string[] P_run_flee_walk_a_walk = { "run", "flee", "walk_a", "walk" };
    static readonly string[] P_run_taunt = { "run", "taunt" };
    static readonly string[] P_stagger_hurt_stunned = { "stagger", "hurt", "stunned" };
    static readonly string[] P_stunned_stagger_hurt = { "stunned", "stagger", "hurt" };
    static readonly string[] P_surprised_spot = { "surprised", "spot" };
    static readonly string[] P_taunt_idle = { "taunt", "idle" };
    static readonly string[] P_throw_beg = { "throw", "beg" };
    static readonly string[] P_tumble_launched_hurt = { "tumble", "launched", "hurt" };
    static readonly string[] P_walk_a_walk = { "walk_a", "walk" };
    static readonly string[] P_walk_b_walk_a_walk = { "walk_b", "walk_a", "walk" };
    static readonly string[] P_walk_run_idle = { "walk", "run", "idle" };

    static readonly System.Collections.Generic.Dictionary<string, string> brokenNames = new();
    /// <summary>방패가 깨진 뒤의 그림 이름 (name + "2"), 매 프레임 글자를 붙이지 않게 한 번만 만든다.</summary>
    static string Broken(string name)
    {
        if (!brokenNames.TryGetValue(name, out var n2)) brokenNames[name] = n2 = name + "2";
        return n2;
    }

    Sprite FirstOf(string[] names)
    {
        foreach (var n in names)
        {
            var s = Pick(n, out var c);
            if (s) { CurrentPose = c; return s; }
        }
        return null;
    }


    Sprite Choose(Vector2 v)
    {
        if (!self.Alive) return null;
        var m = self.Motor;
        if (m.Flying) return v.y > 0f ? FirstOf(P_launched_tumble_hurt) : FirstOf(P_tumble_launched_hurt);
        if (self.View.Jostling) return FirstOf(P_crushed_hurt_stagger);
        if (m.Staggered && self.Shield && !self.Shield.Intact && self.View.SinceHit < 0.9f && set.Get("shield_break"))
        { CurrentPose = "shield_break"; return set.Get("shield_break"); }
        if (m.Staggered) return self.View.SinceHit < 0.22f ? FirstOf(P_hurt_stagger) : FirstOf(P_stagger_hurt_stunned);
        if (self.Stunned) return FirstOf(P_stunned_stagger_hurt);

        if (boss && !string.IsNullOrEmpty(boss.PoseHint))
        {
            var h = Pick(boss.PoseHint, out var c);
            if (h) { CurrentPose = c; return h; }
        }

        if (thief)
        {
            // 도둑: 궁지에 몰리면 무릎 꿇고 빌다가 연막을 던진다, 놀릴 때는 혀를 내민다, 그 밖에는 달린다
            if (thief.Current == EnemyThief.Mode.Cornered) return self.telegraph > 0.05f ? FirstOf(P_throw_beg) : FirstOf(P_beg_taunt);
            if (thief.Current == EnemyThief.Mode.Taunting || Mathf.Abs(v.x) < 0.3f) return FirstOf(P_taunt_idle);
            return FirstOf(P_run_taunt);
        }

        bool ranged = attacker && attacker.kind == EnemyAttacker.Kind.Ranged;
        if (attacker && attacker.Striking || strikeHold > 0f) { var s = FirstOf(ranged ? RangedStrike : MeleeStrike); if (s) return s; }
        if (attacker && attacker.Winding || self.telegraph > 0.05f) { var s = FirstOf(ranged ? RangedWindup : MeleeWindup); if (s) return s; }
        if (brain && brain.Current == EnemyBrain.Mode.Notice) { var s = FirstOf(P_surprised_spot); if (s) return s; }

        if (m.Grounded && Mathf.Abs(v.x) > 0.3f)
        {
            int f = Mathf.FloorToInt(walkDistance / Mathf.Max(0.05f, set.walkStride)) % 2;
            if (Mathf.Abs(v.x) > 4.5f) { var r = FirstOf(P_run_flee_walk_a_walk); if (r) return r; }
            if (set.Get("walk_a") || set.Get("walk_a2")) return f == 0 ? FirstOf(P_walk_a_walk) : FirstOf(P_walk_b_walk_a_walk);
            // 걷기 그림이 하나뿐이면 서기와 번갈아 다리가 움직이게
            return f == 0 ? FirstOf(P_walk_run_idle) : FirstOf(P_idle_walk);
        }
        if (!m.Grounded) return v.y > 0f ? FirstOf(P_hop_launched_idle) : FirstOf(P_idle);
        return FirstOf(P_idle_taunt_walk);
    }
}
