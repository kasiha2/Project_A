using UnityEngine;

/// <summary>
/// 벽이나 게시판에 붙은 수배서 (환경 단서). 주인공이 가까이 지나가면 수배서 내용을 잠깐 띄운다.
/// 아무 설명 없이, 수배서와 적의 말로 세계와 주인공의 처지를 플레이어가 스스로 눈치채게 한다.
/// - 스테이지 1: 범죄자 수배서만. 석방 도장(증거 불충분 등)으로 법이 악인을 풀어 준다는 것을 보여 준다.
/// - 나중 스테이지: 찢어진 수배서 사이로 주인공의 수배서 (stamp, torn으로 표현).
/// 외형은 임시 도형 (종이, 초상 자리, 도장). 그래픽이 나오면 스프라이트로 바꾼다.
/// </summary>
public class WantedPoster : MonoBehaviour
{
    [Tooltip("수배서 제목 (이름)")]
    public string title = "현상수배";
    [TextArea] public string body = "";
    [Tooltip("붉은 도장 글자 (예: 석방 — 증거 불충분). 비우면 도장 없음")]
    public string stamp = "";
    [Tooltip("이 거리 안으로 오면 내용을 띄운다")]
    public float showRange = 2.2f;
    public float showTime = 4f;

    bool shown;
    SpriteRenderer stampMark;

    void Start()
    {
        if (string.IsNullOrEmpty(stamp)) return;
        stampMark = Effects.Quad(Vector2.zero, new Vector2(0.55f, 0.22f), new Color(0.75f, 0.12f, 0.1f, 0.9f), -3);
        stampMark.name = "Stamp";
        stampMark.transform.SetParent(transform, true);
        stampMark.transform.localPosition = new Vector3(0.12f, -0.28f, 0f);
        stampMark.transform.localRotation = Quaternion.Euler(0f, 0f, 14f);
    }

    void Update()
    {
        var p = PlayerController.Current;
        if (!p) return;
        bool near = Mathf.Abs(p.transform.position.x - transform.position.x) < showRange
                    && Mathf.Abs(p.Col.bounds.center.y - transform.position.y) < 3f;
        if (near && !shown)
        {
            shown = true;
            string text = "<b>" + title + "</b>\n" + body + (string.IsNullOrEmpty(stamp) ? "" : "\n[" + stamp + "]");
            WorldText.Say(text, (Vector2)transform.position + new Vector2(0f, 1f), new Color(0.95f, 0.9f, 0.78f), showTime, 0.22f);
        }
        else if (!near && Mathf.Abs(p.transform.position.x - transform.position.x) > showRange * 3f)
        {
            shown = false; // 멀리 갔다 돌아오면 다시 보여 준다
        }
    }
}
