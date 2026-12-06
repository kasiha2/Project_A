using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// EnemyData 이름 → 그림 묶음 (Resources/EnemySpriteLibrary). 메뉴 Anathema > Art > Build Enemy Sprites가 채운다.
/// 씬을 다시 만들지 않아도 실행할 때 적마다 자기 데이터 이름으로 그림을 찾는다.
/// </summary>
public class EnemySpriteLibrary : ScriptableObject
{
    [System.Serializable]
    public struct Entry
    {
        public string dataName;
        public EnemySprites sprites;
    }

    public List<Entry> entries = new();

    static EnemySpriteLibrary cached;
    static bool loaded;
    Dictionary<string, EnemySprites> map;

    public static EnemySprites Find(EnemyData data)
    {
        if (!data) return null;
        if (!loaded)
        {
            cached = Resources.Load<EnemySpriteLibrary>("EnemySpriteLibrary");
            loaded = true;
        }
        if (!cached) return null;
        if (cached.map == null)
        {
            cached.map = new Dictionary<string, EnemySprites>();
            foreach (var e in cached.entries) if (e.sprites) cached.map[e.dataName] = e.sprites;
        }
        return cached.map.TryGetValue(data.name, out var s) ? s : null;
    }
}
