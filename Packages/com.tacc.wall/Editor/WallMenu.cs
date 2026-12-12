// Tools > Wall: getting a project ready to run on a display wall.
//
//   Prepare Scene         WallView on the main camera, Run In Background on
//   Build Linux           a Linux x86_64 Mono player in Builds/Linux, for the walls
//   Build This Desktop    a player for this Windows or Mac machine, in Builds/Desktop
//   Write Test wall.json  Builds/wall-test.json: a head node and two tiles side by
//                         side on this machine, to try a wall before going to one
//
// See QUICKSTART.md in the UnityWall repository.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TACC.Wall.Editor
{
    public static class WallMenu
    {
        [MenuItem("Tools/Wall/Prepare Scene")]
        public static void PrepareScene()
        {
            var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                EditorUtility.DisplayDialog("Wall", "This scene has no camera. Add one, then try again.", "OK");
                return;
            }
            var view = cam.GetComponent<WallView>();
            var added = view == null;
            if (added)
            {
                view = Undo.AddComponent<WallView>(cam.gameObject);
            }
            PlayerSettings.runInBackground = true;
            EditorSceneManager.MarkSceneDirty(cam.gameObject.scene);
            Selection.activeGameObject = cam.gameObject;

            var message = (added ? $"Added Wall View to {cam.name}." : $"{cam.name} already has Wall View.") +
                          " Run In Background is on.";
            if (view.content == null)
            {
                message += "\n\nNext: drag the object your app moves (turns, scales) into Wall View's Content " +
                           "field, or leave it empty if only the camera moves. Then save the scene.";
            }
            Debug.Log("[Wall] " + message.Replace("\n\n", " "));
            EditorUtility.DisplayDialog("Wall", message, "OK");
        }

        [MenuItem("Tools/Wall/Build Linux")]
        public static void BuildLinux()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneLinux64))
            {
                Fail("This Unity has no Linux Build Support (Mono). Add it in Unity Hub: Installs > " +
                     "this version's gear > Add modules.");
                return;
            }
            Build(BuildTarget.StandaloneLinux64, $"Builds/Linux/{FileName()}.x86_64");
        }

        [MenuItem("Tools/Wall/Build This Desktop")]
        public static void BuildDesktop()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.WindowsEditor:
                    Build(BuildTarget.StandaloneWindows64, $"Builds/Desktop/{FileName()}.exe");
                    break;
                case RuntimePlatform.OSXEditor:
                    Build(BuildTarget.StandaloneOSX, $"Builds/Desktop/{FileName()}.app");
                    break;
                default:
                    Build(BuildTarget.StandaloneLinux64, $"Builds/Desktop/{FileName()}.x86_64");
                    break;
            }
        }

        [MenuItem("Tools/Wall/Write Test wall.json")]
        public static void WriteTestWall()
        {
            // Two 640 x 360 tiles side by side with a 20-pixel gap, as two
            // processes on this machine (different ports), and a head node.
            const string json = @"{
  ""master"": { ""host"": ""head"", ""aspect"": 1.7778 },
  ""dimensions"": { ""numTilesWidth"": 2, ""numTilesHeight"": 1,
                  ""screenWidth"": 640, ""screenHeight"": 360,
                  ""mullionWidth"": 20, ""mullionHeight"": 0,
                  ""aspect"": 1.7778, ""scaling"": 0 },
  ""processes"": [
    { ""host"": ""left"",  ""ip"": ""127.0.0.1"", ""port"": 1901, ""i"": 0, ""j"": 0 },
    { ""host"": ""right"", ""ip"": ""127.0.0.1"", ""port"": 1902, ""i"": 1, ""j"": 0 }
  ]
}
";
            Directory.CreateDirectory("Builds");
            var path = Path.GetFullPath("Builds/wall-test.json");
            File.WriteAllText(path, json);
            Debug.Log($"[Wall] wrote {path}: a head node and two tiles, left and right, on this machine");
            EditorUtility.RevealInFinder(path);
        }

        private static void Build(BuildTarget target, string path)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                var active = EditorSceneManager.GetActiveScene();
                if (string.IsNullOrEmpty(active.path))
                {
                    Fail("Save the scene first, or add scenes in File > Build Profiles.");
                    return;
                }
                scenes = new[] { active.path };
            }
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.runInBackground = true;   // a wall's tiles are never focused
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = target,
            });
            var ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
            var full = Path.GetFullPath(path);
            if (!ok)
            {
                Fail($"Build failed: {report.summary.result}, {report.summary.totalErrors} errors (see the Console).");
                return;
            }
            Debug.Log($"[Wall] built {full}");
            if (!Application.isBatchMode)
            {
                EditorUtility.RevealInFinder(full);
            }
        }

        private static string FileName()
        {
            var name = string.Concat(PlayerSettings.productName.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_'));
            return name.Length > 0 ? name : "WallApp";
        }

        private static void Fail(string message)
        {
            Debug.LogError("[Wall] " + message);
            if (Application.isBatchMode)
            {
                throw new System.Exception(message);
            }
            EditorUtility.DisplayDialog("Wall", message, "OK");
        }
    }
}
