using UnityEngine;

/// <summary>
/// 한 판 동안 남는 진행: 금화, 정화 부적, 강화. 씬을 다시 불러와도(다시 도전, 다음 구간) 유지되고, 타이틀에서 새로 시작하면 지운다.
/// 상품은 세 계열로 고정한다 (2026-11-24 사용자 결정): 정화(소모품, 회복 물약 계열), 무기 강화, 신체 강화. 이름과 수치는 초안.
/// 설정(초안): 전장에서 얻은 금화를 헌금함에 넣으면 무언가가 돌아온다. 신에게 바치는지, 단체에 기부하는지는 나중에 정한다.
/// </summary>
public static class PlayerProgress
{
    public enum Family { Purify, Weapon, Body }

    public static int Coins { get; private set; }
    public static int Charms { get; private set; }
    public static int WeaponLevel { get; private set; }
    public static int BodyLevel { get; private set; }

    /// <summary>금화가 바뀌었다 (HUD).</summary>
    public static event System.Action Changed;

    // ── 상품 (계열마다 하나씩, 수치 초안) ──
    public const int MaxCharms = 2;
    public const int MaxWeaponLevel = 1;
    public const int MaxBodyLevel = 1;
    [Tooltip("무기 강화: 사슬이 이만큼 길어진다")]
    public const float WeaponChainBonus = 4f;
    [Tooltip("신체 강화: 관성 돌진 가속 배율")]
    public const float BodyChargeAccelScale = 1.25f;

    public static string ItemName(Family f) => f switch
    {
        Family.Purify => "정화 부적",
        Family.Weapon => "긴 사슬",
        _ => "강철 심장",
    };

    public static string ItemText(Family f) => f switch
    {
        Family.Purify => "몸에 걸린 봉인을 한꺼번에 푼다 (G로 쓴다, 2개까지 지닌다)",
        Family.Weapon => "도끼 사슬이 " + WeaponChainBonus + "칸 길어진다",
        _ => "관성 돌진이 더 빨리 붙는다 (가속 +" + Mathf.RoundToInt((BodyChargeAccelScale - 1f) * 100f) + "%)",
    };

    public static int Price(Family f) => f switch
    {
        Family.Purify => 12,
        Family.Weapon => 25,
        _ => 25,
    };

    /// <summary>더 살 수 있는가 (지닐 수 있는 수, 강화 단계).</summary>
    public static bool CanStock(Family f) => f switch
    {
        Family.Purify => Charms < MaxCharms,
        Family.Weapon => WeaponLevel < MaxWeaponLevel,
        _ => BodyLevel < MaxBodyLevel,
    };

    public static string Owned(Family f) => f switch
    {
        Family.Purify => "지님 " + Charms + "/" + MaxCharms,
        Family.Weapon => WeaponLevel >= MaxWeaponLevel ? "받음" : "",
        _ => BodyLevel >= MaxBodyLevel ? "받음" : "",
    };

    public static void Reset()
    {
        Coins = Charms = WeaponLevel = BodyLevel = 0;
        Changed?.Invoke();
    }

    /// <summary>이어하기: 기록한 진행을 되살린다.</summary>
    public static void Restore(int coins, int charms, int weapon, int body)
    {
        Coins = Mathf.Max(0, coins);
        Charms = Mathf.Clamp(charms, 0, MaxCharms);
        WeaponLevel = Mathf.Clamp(weapon, 0, MaxWeaponLevel);
        BodyLevel = Mathf.Clamp(body, 0, MaxBodyLevel);
        Changed?.Invoke();
    }

    public static void AddCoins(int n)
    {
        if (n <= 0) return;
        Coins += n;
        Changed?.Invoke();
    }

    /// <summary>금화를 넣고 상품을 받는다. 강화는 바로 주인공에게 건다.</summary>
    public static bool Buy(Family f, PlayerController player)
    {
        int price = Price(f);
        if (Coins < price || !CanStock(f)) return false;
        Coins -= price;
        switch (f)
        {
            case Family.Purify: Charms++; break;
            case Family.Weapon: WeaponLevel++; break;
            case Family.Body: BodyLevel++; break;
        }
        if (player) ApplyUpgrades(player);
        Changed?.Invoke();
        return true;
    }

    /// <summary>정화 부적을 쓴다: 몸에 걸린 디버프를 모두 푼다.</summary>
    public static bool UseCharm(PlayerController player)
    {
        if (Charms <= 0 || !player || player.Debuffs.Sealed || player.Debuffs.Count == 0) return false;
        Charms--;
        player.Debuffs.ClearAll();
        Vector2 c = player.Col.bounds.center;
        Effects.CircleWave(c, 2.4f, new Color(0.85f, 0.95f, 1f, 0.9f), 0.35f);
        Effects.Flash(c, new Vector2(1.6f, 2.6f), new Color(1f, 1f, 0.9f, 0.6f), 0.15f);
        CameraRig.Shake(0.15f, 0.12f);
        Changed?.Invoke();
        return true;
    }

    // 강화 전 기본값 (주인공마다 처음 한 번 기억한다)
    static float baseChain = -1f, baseAccel = -1f;

    /// <summary>받은 강화를 주인공에게 건다 (씬을 불러올 때마다, 살 때마다).</summary>
    public static void ApplyUpgrades(PlayerController player)
    {
        if (!player) return;
        if (player.axe)
        {
            if (baseChain < 0f) baseChain = player.axe.chainLength;
            player.axe.chainLength = baseChain + WeaponLevel * WeaponChainBonus;
        }
        if (baseAccel < 0f) baseAccel = player.Charge.chargeAccel;
        player.Charge.chargeAccel = baseAccel * (BodyLevel > 0 ? BodyChargeAccelScale : 1f);
    }
}
