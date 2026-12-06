using UnityEngine;

/// <summary>도둑이 떨어뜨린 보따리. 주인공이 닿으면 빼앗긴 장비가 돌아온다.</summary>
public class LootBundle : MonoBehaviour
{
    LootDebuff loot;
    SpriteRenderer sr;
    float t;
    bool art;

    public static LootBundle Drop(Vector2 at, LootDebuff loot, LayerMask groundMask)
    {
        var hit = Physics2D.Raycast(at + Vector2.up * 0.5f, Vector2.down, 6f, groundMask);
        Vector2 pos = hit.collider ? hit.point + Vector2.up * 0.3f : at;
        var sr = PropArt.Spawn("bundle", pos, new Vector2(0.55f, 0.5f), new Color(0.6f, 0.45f, 0.25f), 9);
        sr.name = "LootBundle";
        var b = sr.gameObject.AddComponent<LootBundle>();
        b.loot = loot;
        b.sr = sr;
        b.art = PropArt.Get("bundle");
        Effects.Flash(pos, new Vector2(0.9f, 0.9f), new Color(1f, 0.85f, 0.3f), 0.2f, 45f);
        return b;
    }

    void Update()
    {
        t += Time.deltaTime;
        // 반짝이며 주워 가라고 알린다
        float k = 0.5f + 0.5f * Mathf.Sin(t * 6f);
        sr.color = art ? Color.Lerp(Color.white, new Color(1f, 0.92f, 0.55f), k) // 보따리 그림 (17)
                       : Color.Lerp(new Color(0.6f, 0.45f, 0.25f), new Color(1f, 0.85f, 0.4f), k);
        var p = PlayerController.Current;
        if (loot == null || loot.Removed) { Destroy(gameObject); return; }
        if (!p) return;
        Vector2 d = (Vector2)transform.position - (Vector2)p.Col.bounds.center;
        if (Mathf.Abs(d.x) < p.Col.bounds.extents.x + 0.3f && Mathf.Abs(d.y) < p.Col.bounds.extents.y + 0.3f)
        {
            loot.Return();
            WorldText.Say("되찾았다", (Vector2)transform.position + Vector2.up * 1.2f, new Color(1f, 0.9f, 0.5f), 1f);
            Destroy(gameObject);
        }
    }
}
