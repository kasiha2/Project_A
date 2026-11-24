using UnityEngine;

/// <summary>
/// 적 한 종류의 대사 목록 (상황별). 에셋은 Assets/Settings/Data/Barks. EnemyData.barks로 붙인다.
/// 범죄자들은 원래 처벌을 두려워하지 않았지만 주인공 앞에서는 죽음뿐이라는 공포에 질린 말을 한다.
/// 주인공의 정체를 직접 말하지 않는다 (스테이지가 진행되며 조금씩 드러낸다).
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Bark Set", fileName = "Barks")]
public class BarkSet : ScriptableObject
{
    [Tooltip("주인공을 발견했을 때")]
    [TextArea] public string[] notice = new string[0];
    [Tooltip("맞았는데 아직 살아 있을 때")]
    [TextArea] public string[] hurt = new string[0];
    [Tooltip("상황마다 말할 확률 (여럿이 한꺼번에 떠들지 않게)")]
    [Range(0f, 1f)] public float chance = 0.5f;
    public Color color = new(1f, 0.93f, 0.8f);

    public static string Pick(string[] lines) => lines == null || lines.Length == 0 ? null : lines[Random.Range(0, lines.Length)];
}
