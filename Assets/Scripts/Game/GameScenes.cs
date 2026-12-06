using UnityEngine.SceneManagement;

/// <summary>씬 이름 (빌드 설정 순서: Title 0, Stage1 1, Stage2 2, Stage3 3, Stage4 4, Prototype 마지막). 에디터의 GameScenesMenu가 빌드 설정을 맞춘다.</summary>
public static class GameScenes
{
    public const string Title = "Title";
    public const string Stage1 = "Stage1";
    public const string Stage2 = "Stage2";
    public const string Stage3 = "Stage3";
    public const string Stage4 = "Stage4";
    public const string Prototype = "Prototype";

    public static void Load(string name)
    {
        UnityEngine.Time.timeScale = 1f;
        SceneManager.LoadScene(name);
    }

    public static string Active => SceneManager.GetActiveScene().name;
}
