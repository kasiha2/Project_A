using UnityEngine;

/// <summary>
/// 실명 화면: 한 점(주인공) 주변만 원형으로 뚫린 검은 막. 구멍이 가운데 있는 큰 텍스처 하나를 크기만 바꿔 쓴다.
/// 텍스처의 구멍 반지름이 전체의 HoleFraction이므로, 시야 반지름 r이면 막 크기는 r / HoleFraction × 2.
/// </summary>
public class DarknessOverlay : MonoBehaviour
{
    public const int Order = 100;
    const int TexSize = 512;
    const float HoleFraction = 0.1f, SoftFraction = 0.05f;

    static DarknessOverlay instance;
    static Sprite sprite;
    SpriteRenderer sr;
    int users;

    public static bool Visible => instance && instance.users > 0;

    static DarknessOverlay Get()
    {
        if (instance) return instance;
        var go = new GameObject("Darkness");
        instance = go.AddComponent<DarknessOverlay>();
        instance.sr = go.AddComponent<SpriteRenderer>();
        instance.sr.sprite = Sprite_();
        instance.sr.sortingOrder = Order;
        instance.sr.enabled = false;
        return instance;
    }

    public static void Show()
    {
        var o = Get();
        o.users++;
        o.sr.enabled = true;
    }

    public static void Hide()
    {
        if (!instance) return;
        instance.users = Mathf.Max(0, instance.users - 1);
        instance.sr.enabled = instance.users > 0;
    }

    public static void Set(Vector2 center, float radius)
    {
        if (!instance) return;
        instance.transform.position = center;
        float size = radius / HoleFraction * 2f;
        instance.transform.localScale = new Vector3(size, size, 1f);
    }

    static Sprite Sprite_()
    {
        if (sprite) return sprite;
        var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[TexSize * TexSize];
        float half = TexSize * 0.5f;
        for (int y = 0; y < TexSize; y++)
        for (int x = 0; x < TexSize; x++)
        {
            float d = new Vector2(x + 0.5f - half, y + 0.5f - half).magnitude / half; // 0 ~ 1 (가장자리)
            float a = Mathf.Clamp01((d - HoleFraction) / SoftFraction);
            px[y * TexSize + x] = new Color32(0, 0, 0, (byte)(a * 255));
        }
        tex.SetPixels32(px);
        tex.Apply();
        sprite = Sprite.Create(tex, new Rect(0, 0, TexSize, TexSize), new Vector2(0.5f, 0.5f), TexSize);
        return sprite;
    }
}
