using UnityEngine;

/// <summary>
/// 시험 필드 구간 안내: 주인공이 있는 x 구간의 이름과 써 볼 기술을 도움말 창(DebugHud)에 보여 준다.
/// 구간은 PrototypeSceneBuilder가 필드를 만들 때 채운다.
/// </summary>
public class FieldGuide : MonoBehaviour
{
    [System.Serializable]
    public struct Section
    {
        public float fromX, toX;
        public string title;
        [TextArea] public string hint;
    }

    public Section[] sections = new Section[0];

    string[] formatted;

    /// <summary>x가 속한 구간의 안내 (문장마다 줄을 바꾼 형태). 없으면 빈 문자열.</summary>
    public string HintAt(float x)
    {
        if (formatted == null || formatted.Length != sections.Length)
        {
            formatted = new string[sections.Length];
            for (int i = 0; i < sections.Length; i++)
                formatted[i] = "\n\n[" + sections[i].title + "]\n   " + sections[i].hint.Replace(". ", ".\n   ");
        }
        for (int i = 0; i < sections.Length; i++)
            if (x >= sections[i].fromX && x < sections[i].toX) return formatted[i];
        return "";
    }
}
