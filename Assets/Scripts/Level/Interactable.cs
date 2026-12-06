using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// F(회수 / 상호작용 키)로 다루는 물건 (헌금함 등). 주인공이 range 안에 있으면 머리 위에 "F" 안내가 뜬다.
/// F는 도끼가 밖에 있으면 회수에도 쓰이는데, 상호작용할 물건이 가까이 있으면 그쪽이 먼저다.
/// </summary>
public abstract class Interactable : MonoBehaviour
{
    public float range = 1.8f;
    public string prompt = "살펴보기";

    static readonly List<Interactable> all = new();

    protected virtual void OnEnable() => all.Add(this);
    protected virtual void OnDisable() => all.Remove(this);

    /// <summary>F를 눌렀다.</summary>
    protected abstract void Interact(PlayerController player);

    public bool InRange(PlayerController p) => p && Mathf.Abs(p.transform.position.x - transform.position.x) <= range
                                               && Mathf.Abs(p.transform.position.y - transform.position.y) <= range + 1f;

    /// <summary>가장 가까운 물건과 상호작용한다. 있으면 true.</summary>
    public static bool TryInteractNear(PlayerController p)
    {
        Interactable best = null;
        float bestD = float.PositiveInfinity;
        foreach (var i in all)
        {
            if (!i || !i.InRange(p)) continue;
            float d = Mathf.Abs(p.transform.position.x - i.transform.position.x);
            if (d < bestD) { bestD = d; best = i; }
        }
        if (!best) return false;
        best.Interact(p);
        return true;
    }

    protected virtual void OnGUI()
    {
        var p = PlayerController.Current;
        if (!InRange(p) || Camera.main == null) return;
        var flow = StageFlow.Instance;
        if (flow && flow.Current != StageFlow.Phase.Playing) return;
        UiKit.Begin();
        Vector3 sp = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 2.2f);
        float x = sp.x / UiKit.Scale, y = (Screen.height - sp.y) / UiKit.Scale;
        GUI.Label(new Rect(x - 200f, y - 20f, 400f, 40f), KeyBindings.Label(GameAction.Recall) + "  " + prompt, UiKit.Small);
        UiKit.End();
    }
}
