using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 스테이지 한 곳의 그림: 땅(윗면 + 속), 벽(속 + 윗면), 한쪽 방향 발판, 약한 바닥, 가벽(이름별), 배경 두 층.
/// Resources/StageThemes/&lt;이름&gt;. 메뉴 Anathema > Art > Build Stage Themes가 Assets/Art에서 채운다.
/// StageSkin이 씬을 열 때 도형 지형 위에 입힌다.
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Stage Theme")]
public class StageTheme : ScriptableObject
{
    [System.Serializable]
    public struct BarricadeArt
    {
        [Tooltip("가벽 오브젝트 이름에 이 글자가 들어 있으면 이 그림 (비우면 기본)")]
        public string nameContains;
        public Sprite intact, cracked;
        [Tooltip("그림 가운데에서 잘라 낼 너비 비율의 최대 (문처럼 가운데가 중요한 그림은 작게)")]
        public float maxCrop;
    }

    [Header("땅")]
    public Sprite groundTop;
    public Sprite groundFill;
    [Header("벽 (세로로 긴 블록)")]
    public Sprite wallFill;
    public Sprite wallTop;
    [Header("발판 / 약한 바닥 (위쪽 판자만 잘라 가로로 잇는다)")]
    public Sprite platform;
    [Range(0.1f, 1f)] public float platformSlab = 0.45f;
    public Sprite weakFloor, weakFloorCracked;
    [Range(0.1f, 1f)] public float weakFloorSlab = 0.45f;
    [Header("가벽")]
    public List<BarricadeArt> barricades = new();
    [Header("배경")]
    public Sprite bgFar;
    public Sprite bgMid;
    [Tooltip("배경 가까운 층을 어둡게 눌러 캐릭터와 땅이 먼저 보이게")]
    public Color midTint = new(0.42f, 0.42f, 0.46f);
    public Color farTint = new(0.8f, 0.8f, 0.85f);
    public Color cameraColor = new(0.08f, 0.08f, 0.1f);
    [Tooltip("가까운 층 높이 (화면 높이의 배수). 나무줄기처럼 위가 잘린 그림은 화면보다 크게 해 위끝이 화면 밖으로 나가게")]
    public float midHeight = 1.05f;
    [Tooltip("가까운 층 아래끝 (카메라 가운데에서 화면 반 높이의 배수만큼 아래)")]
    public float midBottom = 1.05f;
    [Header("소품")]
    public Sprite posterCriminal, posterHero, donationBox;

    public enum DecorMode { Hide, Stand, Tile, Fit }

    /// <summary>
    /// 이름이 같은 도형 소품에 입힐 그림. Hide: 숨김 (배경 그림이 대신한다), Stand: 아래끝을 땅에 맞춰 height칸 높이로 세움,
    /// Tile: 도형 크기만큼 반복, Fit: 도형 높이에 맞춤.
    /// </summary>
    [System.Serializable]
    public struct DecorArt
    {
        public string name;
        public DecorMode mode;
        public Sprite sprite;
        public float height;
    }

    public List<DecorArt> decor = new();

    public BarricadeArt BarricadeFor(string objectName)
    {
        BarricadeArt fallback = default;
        foreach (var b in barricades)
        {
            if (string.IsNullOrEmpty(b.nameContains)) { fallback = b; continue; }
            if (objectName.Contains(b.nameContains)) return b;
        }
        return fallback;
    }
}
