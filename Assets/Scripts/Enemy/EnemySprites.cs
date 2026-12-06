using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 적 한 종류의 그림 묶음: 이름 붙은 자세 그림들 (Assets/Art/&lt;폴더&gt;의 파일 이름 그대로).
/// 어떤 자세를 쓸지는 EnemySpriteView가 상태에 맞춰 이름으로 찾는다 (없는 이름은 다음 후보로).
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Enemy Sprites")]
public class EnemySprites : ScriptableObject
{
    [System.Serializable]
    public struct Named
    {
        public string name;
        public Sprite sprite;
    }

    public List<Named> poses = new();
    [Tooltip("그림 크기 배율 (같은 그림을 다른 등급에 크게 쓸 때)")]
    public float scale = 1f;
    [Tooltip("EnemyData의 색을 이만큼 섞는다 (같은 원본을 디버프마다 색으로 구분하는 엘리트)")]
    [Range(0f, 1f)] public float dataTint;
    [Tooltip("걷기 한 장을 넘기는 이동 거리 (칸)")]
    public float walkStride = 0.28f;

    Dictionary<string, Sprite> map;

    public Sprite Get(string name)
    {
        if (map == null)
        {
            map = new Dictionary<string, Sprite>();
            foreach (var p in poses) if (p.sprite) map[p.name] = p.sprite;
        }
        return map.TryGetValue(name, out var s) ? s : null;
    }

    /// <summary>후보 이름을 차례로 찾아 처음 있는 그림.</summary>
    public Sprite First(params string[] names)
    {
        foreach (var n in names)
        {
            var s = Get(n);
            if (s) return s;
        }
        return null;
    }

    void OnValidate() => map = null;
}
