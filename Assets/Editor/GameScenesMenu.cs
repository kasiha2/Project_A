using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 씬 빌드 메뉴와 빌드 설정. 빌드 순서: Title(0) → Stage1(1) → Prototype(2, 시험 필드).
/// 메뉴 Anathema > Build All Scenes 로 세 씬을 모두 다시 만든다.
/// </summary>
public static class GameScenesMenu
{
    public const string TitlePath = "Assets/Scenes/Title.unity";
    public const string Stage1Path = "Assets/Scenes/Stage1.unity";
    public const string PrototypePath = "Assets/Scenes/Prototype.unity";

    /// <summary>있는 씬만 순서대로 빌드 설정에 넣는다.</summary>
    public static void RegisterBuildScenes()
    {
        var list = new List<EditorBuildSettingsScene>();
        foreach (var p in new[] { TitlePath, Stage1Path, PrototypePath })
            if (File.Exists(p)) list.Add(new EditorBuildSettingsScene(p, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    [MenuItem("Anathema/Build All Scenes")]
    public static void BuildAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        PrototypeSceneBuilder.Build();
        TitleSceneBuilder.Build();
        Stage1Builder.Build();
        RegisterBuildScenes();
        Debug.Log("[Anathema] All scenes built (Title, Stage1, Prototype)");
    }
}

/// <summary>메뉴 Anathema > Build Title Scene : 타이틀 화면 (TitleScreen이 그린다).</summary>
public static class TitleSceneBuilder
{
    [MenuItem("Anathema/Build Title Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.04f, 0.05f);
        new GameObject("TitleScreen").AddComponent<TitleScreen>();
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, GameScenesMenu.TitlePath);
        GameScenesMenu.RegisterBuildScenes();
        Debug.Log("[Anathema] Title scene built: " + GameScenesMenu.TitlePath);
    }
}
