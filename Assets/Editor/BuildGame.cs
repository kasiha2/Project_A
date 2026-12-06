using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// 제출용 Windows 빌드: Builds/Anathema/Anathema.exe (Builds 폴더는 git에서 뺀다).
/// 메뉴 Anathema > Build Windows Player, 또는 명령줄
/// Unity.exe -batchmode -quit -projectPath . -executeMethod BuildGame.Windows -logFile build.log
/// 씬은 빌드 설정 목록(GameScenesMenu가 채우는 Title → Stage1~4 → Prototype)을 그대로 쓴다.
/// </summary>
public static class BuildGame
{
    public const string OutputPath = "Builds/Anathema/Anathema.exe";

    [MenuItem("Anathema/Build Windows Player")]
    public static void Windows()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = OutputPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        var s = report.summary;
        Debug.Log($"[Anathema] Build {s.result}: {OutputPath}, {s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors, {s.totalTime.TotalSeconds:0}s");
        if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
