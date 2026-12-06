using System.Collections;
using UnityEngine;

/// <summary>
/// 수장전 아레나: 주인공이 들어오면(triggerX) 뒤의 문이 닫히고, 수장들이 한 마디씩 한 뒤 싸움이 시작된다.
/// 모두 쓰러뜨리면 문이 열리고 스테이지 클리어 (StageFlow).
/// 싸우는 동안 화면 아래에 수장 이름과 체력을 보여 준다.
/// </summary>
public class BossArena : MonoBehaviour
{
    public enum Phase { Waiting, Intro, Fight, Done }

    public BossGroup group;
    public float triggerX;
    [Tooltip("싸움이 시작되면 닫히는 문 (처음에는 꺼 둔다)")]
    public GameObject entryGate;
    public string bannerTitle = "무법자의 수장들";

    public Phase Current { get; private set; } = Phase.Waiting;
    float bannerTime = -10f;
    string[] names; // 쓰러져 사라진 뒤에도 이름을 보여 준다
    string bannerNames;

    void Start()
    {
        if (entryGate) entryGate.SetActive(false);
        names = new string[group ? group.bosses.Length : 0];
        for (int i = 0; i < names.Length; i++) names[i] = group.bosses[i] ? group.bosses[i].FullName : "";
        bannerNames = string.Join("     ", names);
        if (group) group.AllDefeated += OnAllDefeated;
    }

    void OnDestroy()
    {
        if (group) group.AllDefeated -= OnAllDefeated;
    }

    void Update()
    {
        var p = PlayerController.Current;
        if (Current == Phase.Waiting && p && p.transform.position.x > triggerX) StartCoroutine(Intro());
    }

    /// <summary>문이 닫히고 수장들이 차례로 한 마디씩 한다. 대사가 끝나기 전에도 주인공은 움직일 수 있다.</summary>
    IEnumerator Intro()
    {
        Current = Phase.Intro;
        if (entryGate)
        {
            entryGate.SetActive(true);
            var b = entryGate.GetComponent<Collider2D>().bounds;
            Effects.Dust(new Vector2(b.center.x, b.min.y), 1f, new Color(0.45f, 0.43f, 0.38f, 0.8f));
        }
        CameraRig.Shake(0.35f, 0.3f);
        bannerTime = Time.time;
        foreach (var boss in group.bosses)
        {
            if (!boss) continue;
            boss.SayIntro();
            yield return new WaitForSeconds(1f);
        }
        Current = Phase.Fight;
        group.Begin();
    }

    void OnAllDefeated()
    {
        Current = Phase.Done;
        StartCoroutine(Outro());
    }

    IEnumerator Outro()
    {
        yield return new WaitForSeconds(1.2f);
        if (entryGate) entryGate.SetActive(false);
        CameraRig.ScreenFlash(1f);
        CameraRig.Shake(0.3f, 0.4f);
        if (StageFlow.Instance) StageFlow.Instance.StageCleared();
    }

    void OnGUI()
    {
        if (Current != Phase.Intro && Current != Phase.Fight) return;
        var flow = StageFlow.Instance;
        if (flow && flow.Current != StageFlow.Phase.Playing) return;
        UiKit.Begin();
        float w = UiKit.Width;
        // 등장 배너
        float since = Time.time - bannerTime;
        if (since < 3.2f)
        {
            float a = Mathf.Clamp01(since / 0.3f) * Mathf.Clamp01((3.2f - since) / 0.5f);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            UiKit.Fill(new Rect(0f, 170f, w, 150f), new Color(0f, 0f, 0f, 0.55f));
            UiKit.Label(180f, 70f, bannerTitle, UiKit.ItemSelected);
            UiKit.Label(250f, 50f, bannerNames, UiKit.Subtitle);
            GUI.color = old;
        }
        // 체력 막대 (쓰러진 수장은 빈 막대)
        int n = group.bosses.Length;
        float barW = Mathf.Min(420f, (w - 120f) / Mathf.Max(1, n) - 40f);
        float total = n * barW + (n - 1) * 40f;
        float x = (w - total) * 0.5f, y = UiKit.RefHeight - 110f;
        for (int i = 0; i < n; i++)
        {
            var b = group.bosses[i];
            bool alive = b && b.Alive;
            float ratio = alive ? Mathf.Clamp01((float)b.Body.Hp / Mathf.Max(1, b.Body.Health.maxHp)) : 0f;
            string name = names[i];
            GUI.Label(new Rect(x, y - 40f, barW, 36f), alive ? name : name + "  (쓰러짐)", UiKit.Small);
            // 쇠틀 막대 (그림이 없으면 예전 사각형). 그림의 채움은 이미 붉어서 강해지면 밝게만 물들인다
            bool art = UiKit.Art("boss_frame");
            Color fill = alive && b.Enraged
                ? (art ? new Color(1f, 0.75f, 0.55f) : new Color(0.95f, 0.35f, 0.2f))
                : (art ? Color.white : new Color(0.75f, 0.12f, 0.12f));
            UiKit.Bar(art ? new Rect(x, y - 12f, barW, 42f) : new Rect(x, y, barW, 18f), ratio, fill);
            x += barW + 40f;
        }
        UiKit.End();
    }
}
