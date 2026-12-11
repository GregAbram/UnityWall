// Tools > Wall Demo: makes the scene and the materials the demo loads, and
// builds the player. The scene holds only a camera, a light and WallDemo,
// which builds everything else at startup.
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class WallDemoSetup
{
    private const string ScenePath = "Assets/Scenes/WallDemo.unity";
    private const string ProductName = "WallDemo";

    [MenuItem("Tools/Wall Demo/Create Scene")]
    public static void CreateScene()
    {
        CreateMaterials();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camera = new GameObject("Main Camera") { tag = "MainCamera" };
        camera.AddComponent<Camera>();
        camera.AddComponent<AudioListener>();

        var light = new GameObject("Light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(40, -30, 0);

        new GameObject("WallDemo").AddComponent<WallDemo>();

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    // In Resources, so the demo can load them, and so their shaders are built in.
    private static void CreateMaterials()
    {
        Directory.CreateDirectory("Assets/Resources");
        Make("Assets/Resources/WallDemoLit.mat", "Standard");
        Make("Assets/Resources/WallDemoLines.mat", "Sprites/Default");   // unlit, vertex colours
        AssetDatabase.SaveAssets();
    }

    private static void Make(string path, string shader)
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
        AssetDatabase.CreateAsset(new Material(Shader.Find(shader)), path);
    }

    [MenuItem("Tools/Wall Demo/Build Linux")]
    public static void BuildLinux() =>
        Build(NamedBuildTarget.Standalone, BuildTarget.StandaloneLinux64, $"Builds/Linux/{ProductName}.x86_64");

    [MenuItem("Tools/Wall Demo/Build Windows")]
    public static void BuildWindows() =>
        Build(NamedBuildTarget.Standalone, BuildTarget.StandaloneWindows64, $"Builds/Windows/{ProductName}.exe");

    private static void Build(NamedBuildTarget group, BuildTarget target, string path)
    {
        if (!File.Exists(ScenePath)) CreateScene();
        else CreateMaterials();
        PlayerSettings.productName = ProductName;
        PlayerSettings.SetScriptingBackend(group, ScriptingImplementation.Mono2x);
        PlayerSettings.runInBackground = true;   // a wall's tiles are never focused
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = path,
            target = target,
        });
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            throw new System.Exception($"Build failed: {report.summary.result}, {report.summary.totalErrors} errors");
        }
    }
}
