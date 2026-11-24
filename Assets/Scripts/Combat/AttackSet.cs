using UnityEngine;

/// <summary>
/// 주인공의 근접 공격 수치 (밸런스 조정용 데이터). Assets/Settings/Data/PlayerAttacks.asset.
/// 주의: 여기 기본값을 바꿔도 이미 만들어진 에셋에는 반영되지 않는다. 에셋 값을 직접 고친다.
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Attack Set", fileName = "PlayerAttacks")]
public class AttackSet : ScriptableObject
{
    public AttackData[] axeCombo =
    {
        new() { name = "Axe 1", windup = 0.14f, active = 0.08f, recovery = 0.22f, damage = 1, knockback = new(1f, 1.5f), boxOffset = new(1.1f, 1f), boxSize = new(1.6f, 1.2f), lunge = 3.5f, hitStop = 0.05f, shake = 0.08f },
        new() { name = "Axe 2", windup = 0.14f, active = 0.08f, recovery = 0.24f, damage = 1, knockback = new(1.2f, 1.5f), boxOffset = new(1.1f, 1f), boxSize = new(1.6f, 1.2f), lunge = 3.5f, hitStop = 0.05f, shake = 0.1f },
        new() { name = "Axe 3", windup = 0.26f, active = 0.10f, recovery = 0.40f, damage = 3, knockback = new(12f, 6f), boxOffset = new(1.3f, 1f), boxSize = new(2.0f, 1.6f), lunge = 5.5f, hitStop = 0.1f, shake = 0.25f, style = AttackStyle.Overhead },
    };

    [Tooltip("도끼가 손에 없을 때")]
    public AttackData[] shieldCombo =
    {
        new() { name = "Shield Bash", windup = 0.10f, active = 0.08f, recovery = 0.20f, damage = 1, knockback = new(1.5f, 1.5f), boxOffset = new(0.9f, 1f), boxSize = new(1.0f, 1.4f), lunge = 4.5f, hitStop = 0.04f, shake = 0.1f },
        new() { name = "Shield Slam", windup = 0.18f, active = 0.10f, recovery = 0.35f, damage = 2, knockback = new(14f, 5f), boxOffset = new(1.0f, 1f), boxSize = new(1.2f, 1.6f), lunge = 6f, hitStop = 0.08f, shake = 0.2f, style = AttackStyle.Overhead },
    };

    [Tooltip("도끼를 빼앗겼을 때 (약탈)")]
    public AttackData[] fistCombo =
    {
        new() { name = "Fist 1", windup = 0.10f, active = 0.06f, recovery = 0.20f, damage = 1, knockback = new(1f, 1.5f), boxOffset = new(0.85f, 1f), boxSize = new(0.9f, 1.0f), lunge = 3f, hitStop = 0.04f, shake = 0.08f },
        new() { name = "Fist 2", windup = 0.16f, active = 0.08f, recovery = 0.32f, damage = 1, knockback = new(10f, 4f), boxOffset = new(0.9f, 1f), boxSize = new(1.0f, 1.2f), lunge = 4.5f, hitStop = 0.07f, shake = 0.15f, style = AttackStyle.Overhead },
    };

    [Tooltip("근접 패링 직후의 다음 공격: 가늘고 길게, 순식간에, 잡몹은 한 방")]
    public AttackData parrySlash = new()
    {
        name = "Parry Slash", windup = 0.03f, active = 0.05f, recovery = 0.32f, damage = 99,
        knockback = new(16f, 4f), boxOffset = new(2.6f, 1.05f), boxSize = new(5.2f, 0.45f),
        lunge = 10f, hitStop = 0.18f, shake = 0.45f,
    };

    [Tooltip("차지 공격: 서서, 또는 3타 중에 평타 키를 누르고 있다가 떼면 도끼를 강하게 내리찍는다. 방패병의 방패를 반으로 가른다.\n" +
             "이미 도끼를 치켜든 채 모았으므로 준비 시간이 짧다. 데미지와 히트스톱은 모은 정도만큼 더해진다 (PlayerMelee)")]
    public AttackData chargedSlam = new()
    {
        name = "Axe Charged", windup = 0.08f, active = 0.10f, recovery = 0.50f, damage = 4,
        knockback = new(14f, 7f), boxOffset = new(1.4f, 1f), boxSize = new(2.2f, 1.8f),
        lunge = 6f, hitStop = 0.14f, shake = 0.35f, style = AttackStyle.Overhead, splitsShield = true,
    };
}
