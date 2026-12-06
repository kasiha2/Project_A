using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 씬을 열 때 도형 지형(흰 사각형 블록) 위에 스테이지 그림을 입힌다. 판정(콜라이더)은 그대로이고 그림만 바뀐다.
/// - 땅: 속 무늬를 채우고 윗면 무늬를 위에 깐다. 세로로 긴 블록은 벽 무늬.
/// - 한쪽 방향 발판, 약한 바닥: 그림 위쪽 판자만 잘라 가로로 잇는다.
/// - 가벽: 이름에 맞는 그림을 높이에 맞춰 키우고 가운데를 잘라 쓴다. 부수기에 모자란 충격을 받으면 금 간 그림으로.
/// - 배경: 먼 층과 가까운 층을 카메라 뒤에 깔고 느리게 따라오게 한다 (시차).
/// 스테이지마다 그림은 StageTheme (Resources/StageThemes). 씬 이름으로 고른다.
/// </summary>
public class StageSkin : MonoBehaviour
{
    public StageTheme theme;

    const float PPU = 32f;
    [Tooltip("땅 블록 아래로 더 그리는 깊이 (칸)")]
    public float groundDepth = 24f;
    Camera cam;
    SpriteRenderer far, mid;
    float farTileW, midTileW;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    /// <summary>씬 이름 → 그림 묶음 이름.</summary>
    public static string ThemeFor(string scene) => scene switch
    {
        "Stage1" => "Forest",
        "Stage2" => "Cave",
        "Stage3" => "Kingdom",
        "Stage4" => "Hall",
        "Prototype" => "Forest",
        _ => null,
    };

    static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        string name = ThemeFor(scene.name);
        if (name == null) return;
        var t = Resources.Load<StageTheme>("StageThemes/" + name);
        if (!t) return;
        var go = new GameObject("StageSkin");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<StageSkin>().theme = t;
    }

    void Start()
    {
        if (!theme) return;
        foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (IsTerrainBlock(sr)) Dress(sr);
        foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            DressDecor(sr);
        cam = Camera.main;
        if (cam) BuildBackground();
    }

    static bool IsTerrainBlock(SpriteRenderer sr)
    {
        if (sr.gameObject.layer != Layers.Ground || !sr.sprite || sr.sprite.name != "Square") return false;
        return sr.GetComponent<BoxCollider2D>();
    }

    void Dress(SpriteRenderer sr)
    {
        var t = sr.transform;
        Vector2 size = t.lossyScale;
        Vector2 center = t.position;
        float x0 = center.x - size.x * 0.5f, y0 = center.y - size.y * 0.5f, top = center.y + size.y * 0.5f;
        int order = sr.sortingOrder;

        if (sr.TryGetComponent(out Breakable br))
        {
            if ((br.breakBy & BreakFlags.Slam) != 0) DressSlab(sr, theme.weakFloor, theme.weakFloorSlab, theme.weakFloorCracked, br);
            else DressBarricade(sr, br);
            return;
        }
        if (sr.GetComponent<PlatformEffector2D>())
        {
            DressSlab(sr, theme.platform, theme.platformSlab, null, null);
            return;
        }

        // 숲 스테이지 안의 동굴(이름에 _Cave)은 동굴 무늬, 왕국의 성벽·망루는 길이 아니라 성벽 무늬 (2026-12-06 초안)
        var th = theme;
        if (sr.name.Contains("_Cave") && CaveTheme(out var cave)) th = cave;
        bool wall = size.y > size.x * 1.2f && size.x <= 4f || sr.name.Contains("OuterWall") || sr.name.Contains("Watchtower");
        Sprite fill = wall ? th.wallFill : th.groundFill;
        Sprite cap = wall ? th.wallTop : th.groundTop;
        if (!fill) return;
        sr.enabled = false;
        // 땅은 아래로 길게 이어 그려 공중에 뜬 판처럼 보이지 않게 한다 (판정은 그대로)
        float extra = wall || HasFloorBelow(x0, x0 + size.x, y0) ? 0f : groundDepth;
        Tiled(t, fill, new Vector2(center.x, y0 - extra), new Vector2(size.x, size.y + extra), order);
        if (cap)
        {
            float capH = cap.rect.height / PPU;
            Tiled(t, cap, new Vector2(center.x, top - capH), new Vector2(size.x, capH), order + 1);
        }
    }

    StageTheme caveTheme;
    bool caveLoaded;
    bool CaveTheme(out StageTheme t)
    {
        if (!caveLoaded) { caveTheme = theme.name == "Cave" ? theme : Resources.Load<StageTheme>("StageThemes/Cave"); caveLoaded = true; }
        t = caveTheme;
        return t;
    }

    /// <summary>블록 아래(양 끝과 가운데)에 다른 땅이 있는가: 있으면 그 사이는 방이나 굴이라 메우지 않는다.</summary>
    bool HasFloorBelow(float x0, float x1, float bottom)
    {
        foreach (float x in new[] { x0 + 0.2f, (x0 + x1) * 0.5f, x1 - 0.2f })
        {
            var hit = Physics2D.Raycast(new Vector2(x, bottom - 0.05f), Vector2.down, groundDepth, Layers.GroundMask);
            if (hit.collider) return true;
        }
        return false;
    }

    /// <summary>얇은 판(발판, 약한 바닥): 그림의 위쪽 slab 비율만 잘라 블록 높이에 맞춰 가로로 잇는다.</summary>
    void DressSlab(SpriteRenderer sr, Sprite art, float slab, Sprite cracked, Breakable br)
    {
        if (!art) return;
        var t = sr.transform;
        Vector2 size = t.lossyScale;
        Vector2 c = t.position;
        sr.enabled = false;
        var slabSprite = CropTop(art, slab);
        var r = Tiled(t, slabSprite, new Vector2(c.x, c.y - size.y * 0.5f), size, sr.sortingOrder, uniformHeight: true);
        if (br && cracked)
        {
            var crackedSlab = CropTop(cracked, slab);
            br.Bumped += () => { if (r) r.sprite = crackedSlab; };
        }
    }

    void DressBarricade(SpriteRenderer sr, Breakable br)
    {
        var art = theme.BarricadeFor(sr.name);
        if (!art.intact) return;
        var t = sr.transform;
        Vector2 size = t.lossyScale;
        Vector2 c = t.position;
        sr.enabled = false;
        // 높이에 맞춰 키운 그림의 너비 중 콜라이더만큼(최소 maxCrop 비율)을 가운데에서 잘라 쓴다
        float artH = art.intact.rect.height / PPU, artW = art.intact.rect.width / PPU;
        float s = size.y / artH;
        float frac = Mathf.Clamp(size.x / (artW * s), Mathf.Max(0.05f, art.maxCrop), 1f);
        var spr = CropCenter(art.intact, frac);
        var go = new GameObject("Skin");
        go.transform.SetParent(t, true);
        go.transform.position = new Vector3(c.x, c.y - size.y * 0.5f, 0f);
        go.transform.localScale = new Vector3(s / Mathf.Max(0.001f, t.lossyScale.x), s / Mathf.Max(0.001f, t.lossyScale.y), 1f);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = spr;
        r.sortingOrder = sr.sortingOrder;
        if (art.cracked)
        {
            var crackedSpr = CropCenter(art.cracked, frac);
            br.Bumped += () => { if (r) r.sprite = crackedSpr; };
        }
    }

    /// <summary>블록의 자식으로 반복 그림을 깐다 (블록이 꺼지면 함께 꺼진다). pos는 아래 가운데, size는 월드 크기.</summary>
    static SpriteRenderer Tiled(Transform block, Sprite sprite, Vector2 pos, Vector2 size, int order, bool uniformHeight = false)
    {
        var go = new GameObject("Skin");
        go.transform.SetParent(block, true);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        Vector3 inv = new(1f / Mathf.Max(0.001f, block.lossyScale.x), 1f / Mathf.Max(0.001f, block.lossyScale.y), 1f);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sortingOrder = order;
        r.drawMode = SpriteDrawMode.Tiled;
        r.tileMode = SpriteTileMode.Continuous;
        if (uniformHeight)
        {
            // 그림 높이를 블록 높이에 맞춘 배율로 키우고 가로로만 잇는다
            float h = sprite.rect.height / PPU;
            float s = size.y / h;
            go.transform.localScale = new Vector3(inv.x * s, inv.y * s, 1f);
            r.size = new Vector2(size.x / s, h);
        }
        else
        {
            go.transform.localScale = inv;
            r.size = size;
        }
        return r;
    }

    static Sprite CropTop(Sprite s, float frac)
    {
        var rc = s.rect;
        float h = Mathf.Max(1f, Mathf.Round(rc.height * frac));
        var r = new Rect(rc.x, rc.yMax - h, rc.width, h);
        var sp = Sprite.Create(s.texture, r, new Vector2(0.5f, 0f), PPU, 0, SpriteMeshType.FullRect);
        sp.name = s.name + "_slab";
        return sp;
    }

    static Sprite CropCenter(Sprite s, float frac)
    {
        var rc = s.rect;
        float w = Mathf.Max(1f, Mathf.Round(rc.width * frac));
        var r = new Rect(rc.x + Mathf.Floor((rc.width - w) * 0.5f), rc.y, w, rc.height);
        var sp = Sprite.Create(s.texture, r, new Vector2(0.5f, 0f), PPU, 0, SpriteMeshType.FullRect);
        sp.name = s.name + "_crop";
        return sp;
    }

    // ── 소품 ──

    /// <summary>도형 소품: 나무·천막은 배경 그림이 대신하니 숨기고, 수배서와 헌금함은 그림으로.</summary>
    void DressDecor(SpriteRenderer sr)
    {
        if (!sr.sprite || sr.sprite.name != "Square" || sr.gameObject.layer == Layers.Ground) return;
        foreach (var d in theme.decor)
        {
            if (d.name != sr.name) continue;
            DressDecor(sr, d);
            return;
        }
        switch (sr.name)
        {
            case "Tree":
            case "Tent":
                sr.enabled = false;
                break;
            case "RitualCircle":
                DrawSealCircle(sr);
                break;
            case "WantedPoster":
            {
                var wp = sr.GetComponentInParent<WantedPoster>();
                bool hero = wp && (wp.title + wp.body).Contains("파문");
                Replace(sr, hero && theme.posterHero ? theme.posterHero : theme.posterCriminal, false);
                foreach (var child in sr.GetComponentsInChildren<SpriteRenderer>()) if (child.name == "Portrait") child.enabled = false;
                if (sr.transform.parent)
                    foreach (var sib in sr.transform.parent.GetComponentsInChildren<SpriteRenderer>()) if (sib.name == "Portrait") sib.enabled = false;
                break;
            }
            case "DonationBox":
                Replace(sr, theme.donationBox, true);
                if (sr.transform.parent)
                    foreach (var sib in sr.transform.parent.GetComponentsInChildren<SpriteRenderer>()) if (sib.name == "DonationSlot") sib.enabled = false;
                break;
        }
    }

    void DressDecor(SpriteRenderer sr, StageTheme.DecorArt d)
    {
        if (d.mode == StageTheme.DecorMode.Hide || !d.sprite) { sr.enabled = false; return; }
        Bounds b = sr.bounds;
        switch (d.mode)
        {
            case StageTheme.DecorMode.Tile:
            {
                // 아래끝을 바로 아래 땅에 붙인다 (띄워 둔 도형이라도 틈이 보이지 않게)
                var hit = Physics2D.Raycast(new Vector2(b.center.x, b.min.y + 0.05f), Vector2.down, 3f, Layers.GroundMask);
                float bottom = hit.collider ? hit.point.y : b.min.y;
                sr.enabled = false;
                Tiled(sr.transform, d.sprite, new Vector2(b.center.x, bottom), new Vector2(b.size.x, b.max.y - bottom), sr.sortingOrder);
                break;
            }
            case StageTheme.DecorMode.Fit:
                Replace(sr, d.sprite, false);
                break;
            case StageTheme.DecorMode.Stand:
            {
                // 아래의 땅을 찾아 그 위에 height칸 높이로 세운다
                var hit = Physics2D.Raycast(new Vector2(b.center.x, b.max.y + 0.1f), Vector2.down, 30f, Layers.GroundMask);
                float ground = hit.collider ? hit.point.y : b.min.y;
                sr.enabled = false;
                var go = new GameObject("Skin");
                go.transform.SetParent(sr.transform, true);
                float s = d.height / (d.sprite.rect.height / PPU);
                Vector3 ls = sr.transform.lossyScale;
                go.transform.localScale = new Vector3(s / Mathf.Max(0.001f, ls.x), s / Mathf.Max(0.001f, ls.y), 1f);
                go.transform.position = new Vector3(b.center.x, ground, 0f);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = d.sprite;
                r.sortingOrder = sr.sortingOrder;
                break;
            }
        }
    }

    /// <summary>
    /// 봉인 의식 준비 흔적: 바닥에 그린 봉인진 (납작한 타원 두 겹 + 별자리 일곱 별을 이은 선, 은은하게 빛남).
    /// 그림 없이 코드로 픽셀을 찍어 만든다 (도형 자리 크기에 맞춤).
    /// </summary>
    static void DrawSealCircle(SpriteRenderer sr)
    {
        Bounds b = sr.bounds;
        int w = Mathf.Max(32, Mathf.RoundToInt(b.size.x * PPU)), h = Mathf.Max(8, w / 5);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        Color32 line = new(200, 120, 255, 230), faint = new(150, 80, 220, 120);
        void Put(int x, int y, Color32 c) { if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = c; }
        float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
        for (int i = 0; i < w * 4; i++)
        {
            float a = i / (w * 4f) * Mathf.PI * 2f;
            Put(Mathf.RoundToInt(cx + Mathf.Cos(a) * (w * 0.5f - 1)), Mathf.RoundToInt(cy + Mathf.Sin(a) * (h * 0.5f - 1)), line);
            Put(Mathf.RoundToInt(cx + Mathf.Cos(a) * (w * 0.38f)), Mathf.RoundToInt(cy + Mathf.Sin(a) * (h * 0.36f)), faint);
        }
        // 별자리: 일곱 별을 지그재그로 잇는다 (선이 서로 교차하지 않는다)
        var stars = new Vector2[7];
        for (int i = 0; i < 7; i++) stars[i] = new Vector2(cx + (i - 3) * w * 0.1f, cy + ((i % 2 == 0) ? -1 : 1) * h * 0.18f);
        for (int i = 0; i < 6; i++)
            for (float t = 0f; t <= 1f; t += 0.5f / w)
            {
                var p = Vector2.Lerp(stars[i], stars[i + 1], t);
                Put(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), faint);
            }
        foreach (var s in stars)
        {
            int x = Mathf.RoundToInt(s.x), y = Mathf.RoundToInt(s.y);
            Put(x, y, line); Put(x + 1, y, line); Put(x - 1, y, line); Put(x, y + 1, line); Put(x, y - 1, line);
        }
        tex.SetPixels32(px);
        tex.Apply();
        sr.enabled = false;
        var go = new GameObject("Skin");
        go.transform.SetParent(sr.transform, true);
        Vector3 ls = sr.transform.lossyScale;
        go.transform.localScale = new Vector3(1f / Mathf.Max(0.001f, ls.x), 1f / Mathf.Max(0.001f, ls.y), 1f);
        go.transform.position = new Vector3(b.center.x, b.min.y - h / PPU * 0.35f, 0f);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), PPU);
        r.sortingOrder = sr.sortingOrder;
    }

    /// <summary>도형 자리에 그림을 놓는다: 높이를 도형에 맞추고(onGround면 아래끝을 맞춰 세운다) 도형은 숨긴다.</summary>
    static void Replace(SpriteRenderer sr, Sprite art, bool onGround)
    {
        if (!art) return;
        Bounds b = sr.bounds;
        sr.enabled = false;
        var go = new GameObject("Skin");
        go.transform.SetParent(sr.transform, true);
        float h = art.rect.height / PPU;
        float s = (onGround ? b.size.y * 1.15f : b.size.y) / h;
        Vector3 ls = sr.transform.lossyScale;
        go.transform.localScale = new Vector3(s / Mathf.Max(0.001f, ls.x), s / Mathf.Max(0.001f, ls.y), 1f);
        go.transform.position = new Vector3(b.center.x, b.min.y, 0f);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = art;
        r.sortingOrder = sr.sortingOrder;
    }

    // ── 배경 ──

    void BuildBackground()
    {
        cam.backgroundColor = theme.cameraColor;
        if (theme.bgFar) far = Layer("BG_Far", theme.bgFar, -100, theme.farTint, out farTileW);
        if (theme.bgMid) mid = Layer("BG_Mid", theme.bgMid, -90, theme.midTint, out midTileW);
        LateUpdate();
    }

    SpriteRenderer Layer(string name, Sprite sprite, int order, Color tint, out float tileW)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sortingOrder = order;
        r.color = tint;
        r.drawMode = SpriteDrawMode.Tiled;
        r.tileMode = SpriteTileMode.Continuous;
        tileW = sprite.rect.width / PPU;
        r.size = new Vector2(tileW * 4f, sprite.rect.height / PPU);
        return r;
    }

    [Tooltip("먼 층이 카메라를 따라오는 비율 (1이면 화면에 붙어 있다)")]
    public float farFollow = 0.92f;
    [Tooltip("가까운 층이 카메라를 따라오는 비율")]
    public float midFollow = 0.7f;

    void LateUpdate()
    {
        if (!cam) return;
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        Vector2 cp = cam.transform.position;
        if (far) Place(far, farTileW, farFollow, halfH * 2.3f, cp, cp.y - halfH * 1.15f, halfW);
        if (mid) Place(mid, midTileW, midFollow, halfH * 2f * theme.midHeight * 0.5f, cp, cp.y - halfH * theme.midBottom, halfW);
    }

    /// <summary>층을 화면 높이에 맞춰 키우고, 카메라를 follow 비율로 따라오며 가로로 끝없이 이어지게 놓는다.</summary>
    static void Place(SpriteRenderer r, float tileW, float follow, float height, Vector2 cp, float bottom, float halfW)
    {
        float h = r.sprite.rect.height / PPU;
        float s = height / h;
        var scale = new Vector3(s, s, 1f);
        if (r.transform.localScale != scale) r.transform.localScale = scale;
        float worldTile = tileW * s;
        float need = halfW * 2f + worldTile * 2f;
        var size = new Vector2(Mathf.Ceil(need / worldTile) * tileW, h);
        if (r.size != size) r.size = size; // 바뀔 때만 (타일 그림은 크기를 쓰면 메시를 다시 만든다)
        // 층이 카메라보다 덜 움직인 만큼 밀리고, 타일 하나 넘게 밀리면 되감는다
        float offset = Mathf.Repeat(cp.x * (1f - follow), worldTile);
        r.transform.position = new Vector3(cp.x - offset, bottom, 0f);
    }
}
