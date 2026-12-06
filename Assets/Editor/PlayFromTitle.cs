using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// 에디터의 플레이 버튼을 누르면 지금 열린 씬과 상관없이 타이틀(메인 메뉴)부터 시작한다 (실제 게임처럼).
/// 메뉴 Anathema > Play From Title로 끄고 켠다 (끄면 예전처럼 지금 열린 씬에서 바로 시작, 스테이지 시험용).
/// 자동 테스트: 테스트 실행기는 임시 씬(InitTestScene…)에서 플레이에 들어가는데, 시작 씬을 타이틀로 덮으면
/// 테스트가 시작되지 않는다 (2026-12-01). 플레이에 들어가기 직전 열린 씬이 테스트 씬이면 덮지 않는다.
/// </summary>
[InitializeOnLoad]
public static class PlayFromTitle
{
    const string Key = "Anathema.PlayFromTitle";
    const string MenuPath = "Anathema/Play From Title";
    const string TitlePath = "Assets/Scenes/Title.unity";

    static PlayFromTitle()
    {
        EditorApplication.delayCall += Apply;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.ExitingEditMode) return;
        var scene = EditorSceneManager.GetActiveScene();
        bool testRun = scene.name.StartsWith("InitTestScene") || string.IsNullOrEmpty(scene.path);
        if (testRun) EditorSceneManager.playModeStartScene = null;
        else Apply();
    }

    static bool Enabled
    {
        get => EditorPrefs.GetBool(Key, true);
        set => EditorPrefs.SetBool(Key, value);
    }

    [MenuItem(MenuPath)]
    static void Toggle()
    {
        Enabled = !Enabled;
        Apply();
    }

    [MenuItem(MenuPath, true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    static void Apply()
    {
        EditorSceneManager.playModeStartScene = Enabled ? AssetDatabase.LoadAssetAtPath<SceneAsset>(TitlePath) : null;
    }
}
