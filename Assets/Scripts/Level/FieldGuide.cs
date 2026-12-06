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

    /// <summary>스테이지 화면용: 제목 한 줄 + 안내 (StageHud). 안내가 빈 구간은 아무것도 띄우지 않는다.</summary>
    public string ShortHintAt(float x)
    {
        for (int i = 0; i < sections.Length; i++)
            if (x >= sections[i].fromX && x < sections[i].toX)
            {
                if (string.IsNullOrEmpty(sections[i].hint)) return "";
                // 매 프레임 글자를 붙이지 않게 구간마다 한 번만 만든다
                if (shortHints == null || shortHints.Length != sections.Length) shortHints = new string[sections.Length];
                return shortHints[i] ??= "<b>" + sections[i].title + "</b>\n" + sections[i].hint;
            }
        return "";
    }

    string[] shortHints;
}
