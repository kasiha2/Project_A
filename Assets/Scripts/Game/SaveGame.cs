using UnityEngine;

/// <summary>
/// 이어하기 기록 (PlayerPrefs): 마지막으로 들어간 스테이지와 그때의 금화·정화 부적·강화.
/// 스테이지에 들어갈 때마다 저장한다 (StageFlow). 이어하기는 그 스테이지의 처음부터 다시 시작한다.
/// 새 게임을 시작하면 지운다.
/// </summary>
public static class SaveGame
{
    const string Prefix = "save.";

    public static bool Exists => PlayerPrefs.HasKey(Prefix + "scene");
    public static string Scene => PlayerPrefs.GetString(Prefix + "scene", GameScenes.Stage1);

    /// <summary>스테이지에 들어왔다: 지금 진행을 기록한다.</summary>
    public static void Save(string scene)
    {
        PlayerPrefs.SetString(Prefix + "scene", scene);
        PlayerPrefs.SetInt(Prefix + "coins", PlayerProgress.Coins);
        PlayerPrefs.SetInt(Prefix + "charms", PlayerProgress.Charms);
        PlayerPrefs.SetInt(Prefix + "weapon", PlayerProgress.WeaponLevel);
        PlayerPrefs.SetInt(Prefix + "body", PlayerProgress.BodyLevel);
        PlayerPrefs.Save();
    }

    /// <summary>기록한 진행을 되살리고 그 스테이지를 연다.</summary>
    public static void Continue()
    {
        PlayerProgress.Restore(PlayerPrefs.GetInt(Prefix + "coins", 0), PlayerPrefs.GetInt(Prefix + "charms", 0),
                               PlayerPrefs.GetInt(Prefix + "weapon", 0), PlayerPrefs.GetInt(Prefix + "body", 0));
        StageFlow.ContinueAt(Scene);
    }

    public static void Clear()
    {
        foreach (var k in new[] { "scene", "coins", "charms", "weapon", "body" }) PlayerPrefs.DeleteKey(Prefix + k);
        PlayerPrefs.Save();
    }

    /// <summary>이어하기 메뉴에 보일 이름.</summary>
    public static string SceneTitle => Scene switch
    {
        GameScenes.Stage1 => "STAGE 1  무법자의 숲",
        GameScenes.Stage2 => "STAGE 2  소굴의 주인들",
        GameScenes.Stage3 => "STAGE 3  왕국 성하",
        GameScenes.Stage4 => "STAGE 4  성좌의 전당",
        _ => Scene,
    };
}
