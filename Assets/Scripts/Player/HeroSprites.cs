using UnityEngine;

/// <summary>주인공 몸통 자세 (스프라이트 한 장씩).</summary>
public enum HeroPose
{
    Idle, WalkA, WalkB, Charge, JumpCrouch, JumpUp, Dive, Land,
    Attack1, Attack2, Attack3, ChargeHold, Throw, Pull, Ledge, Sealed,
    // 걷기 4장 = WalkA, WalkPassA, WalkB, WalkPassB / 관성 돌진 4장 = Charge, ChargeB, ChargeC, ChargeD
    WalkPassA, WalkPassB, ChargeB, ChargeC, ChargeD
}

/// <summary>
/// 주인공 스프라이트 묶음: 몸통 자세마다 한 장 + 손 위치, 그리고 도끼·방패·사슬 부품.
/// 에셋은 Resources/HeroSprites (메뉴 Anathema > Art > Build Hero Sprites가 Assets/Art/Hero에서 채운다).
/// 손 위치는 발(Visual 원점) 기준, 오른쪽을 볼 때의 칸 단위. 도끼가 이 손에 붙는다.
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Hero Sprites")]
public class HeroSprites : ScriptableObject
{
    [System.Serializable]
    public struct Pose
    {
        public Sprite sprite;
        [Tooltip("도끼를 쥔 손 (발 기준, 오른쪽을 볼 때, 칸)")]
        public Vector2 hand;
    }

    [Tooltip("HeroPose 순서대로")]
    public Pose[] poses = new Pose[System.Enum.GetValues(typeof(HeroPose)).Length];
    public Sprite axe, axeFrost, shield, chain;

    [Tooltip("걷기 한 장을 넘기는 이동 거리 (칸). 4장이 한 걸음 주기: 내딛기 A → 사이 → 내딛기 B → 사이")]
    public float walkStride = 0.42f;
    [Tooltip("관성 돌진 한 장을 넘기는 이동 거리 (칸, 4장 주기)")]
    public float chargeStride = 0.65f;
    [Tooltip("발을 내딛는 장에서 몸이 내려앉는 깊이 (칸). 무거운 발걸음")]
    public float stepDip = 1f / 32f;

    const string ResourcePath = "HeroSprites";
    static HeroSprites cached;
    static bool loaded;

    /// <summary>Resources에서 읽는다. 없으면 null (예전 도형 외형을 쓴다).</summary>
    public static HeroSprites Load()
    {
        if (!loaded)
        {
            cached = Resources.Load<HeroSprites>(ResourcePath);
            loaded = true;
        }
        return cached;
    }

    [System.NonSerialized] Sprite link;

    /// <summary>사슬 띠 그림(chain)의 가운데 고리 하나. 도끼 사슬과 족쇄 사슬이 함께 쓴다. 띠가 없으면 null.</summary>
    public Sprite ChainLink
    {
        get
        {
            if (link || !chain) return link;
            var rc = chain.rect;
            float w = Mathf.Round(rc.width / 6f);
            link = Sprite.Create(chain.texture, new Rect(rc.x + Mathf.Round((rc.width - w) * 0.5f), rc.y, w, rc.height),
                                 new Vector2(0.5f, 0.5f), chain.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            link.name = "ChainLink";
            return link;
        }
    }

    public Pose Get(HeroPose p)
    {
        int i = (int)p;
        return poses != null && i < poses.Length ? poses[i] : default;
    }
}
