using UnityEditor;
using UnityEngine;

/// <summary>
/// Assets/Art 아래 그림의 가져오기 설정을 맞춘다: 스프라이트, 1칸 = 32px, Point, 압축 없음, 밉맵 없음.
/// 캐릭터 한 동작(128x128 캔버스)은 발 기준 피벗(아래 가운데에서 8px 위, Tools/sprite_pipeline.py의 BASELINE).
/// 부품은 이름으로 피벗을 정한다 (도끼는 자루를 쥐는 곳).
/// </summary>
public class ArtImporter : AssetPostprocessor
{
    public const float PixelsPerUnit = 32f;
    const int Canvas = 128, Baseline = 8;

    void OnPreprocessTexture()
    {
        // 실행 중에 이름으로 불러 쓰는 그림: 소품(Resources/Props)과 화면 UI(Resources/UI)
        bool props = assetPath.StartsWith("Assets/Resources/Props/");
        bool ui = assetPath.StartsWith("Assets/Resources/UI/");
        if (!assetPath.StartsWith("Assets/Art/") && !props && !ui) return;
        if (assetPath.StartsWith("Assets/Art/Placeholder/")) return; // 예전 도형용 흰 사각형 (16px = 1칸, 가운데 피벗)은 그대로
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = PixelsPerUnit;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        if (ui)
        {
            // IMGUI가 텍스처로 그린다 (9-slice는 코드의 GUIStyle.border). 가장자리를 반복하지 않게 Clamp
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            return;
        }

        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = Pivot(assetPath, System.IO.Path.GetFileNameWithoutExtension(assetPath));
        s.spriteMeshType = SpriteMeshType.FullRect;
        ti.SetTextureSettings(s);
    }

    static Vector2 Pivot(string path, string name)
    {
        // 날아다니거나 몸에 붙는 소품은 가운데 (돌며 날아가는 투사체, 금화, 등의 돌판 등)
        if (path.StartsWith("Assets/Resources/Props/"))
            return (name.StartsWith("fx_") && !name.StartsWith("fx_stake")) || (name.EndsWith("_sil") && !name.StartsWith("fx_stake")) || name is "coin" or "arrow" or "harpoon" or "poison_vial" or "smoke_bomb" or "charm" or "seal_slab" or "greatsword" or "bundle"
                ? new Vector2(0.5f, 0.5f) : new Vector2(0.5f, 0f);
        // 배경, 지형: 아래 가운데 (바닥에 세운다). 캐릭터 동작만 128 캔버스의 발 기준선
        if (path.StartsWith("Assets/Art/BG/") || path.StartsWith("Assets/Art/Terrain/"))
            return new Vector2(0.5f, 0f);
        switch (name)
        {
            case "axe": return new Vector2(0.2f, 0.4f);        // 자루를 쥐는 곳
            case "axe_frost": return new Vector2(0.28f, 0.4f);
            case "shield":
            case "chain": return new Vector2(0.5f, 0.5f);
            default: return new Vector2(0.5f, Baseline / (float)Canvas); // 캐릭터: 발
        }
    }
}
