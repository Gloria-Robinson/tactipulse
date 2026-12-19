using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace TactiPulse.EditorTools
{
    /// <summary>
    /// One-click and headless Web build for the booth.
    /// Menu: TactiPulse > Build Web.
    /// CLI:  Unity -batchmode -quit -projectPath TactiPulse -executeMethod TactiPulse.EditorTools.TactiPulseWebBuild.Build
    /// Output: Builds/WebGL (ignored by git).
    /// </summary>
    public static class TactiPulseWebBuild
    {
        private const string OutputPath = "Builds/WebGL";
        private const string BoothScene = "Assets/Scenes/TactiPulseArena3D.unity";

        // Materials are created at runtime with Shader.Find, so nothing in the scene
        // references these shaders; without this they are stripped from the build.
        private static readonly string[] RuntimeShaders =
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Unlit",
            "Sprites/Default"
        };

        [MenuItem("TactiPulse/Build Web")]
        public static void Build()
        {
            EnsureRuntimeShadersIncluded();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);

            // Gzip with a JavaScript fallback runs on any static host (itch.io, GitHub Pages)
            // without special Content-Encoding server headers.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.runInBackground = true;
            // IMGUI menus look washed out in Linear, see the README.
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            // Full-page game with our own loading screen (Assets/WebGLTemplates/TactiPulse).
            PlayerSettings.WebGL.template = "PROJECT:TactiPulse";
            PlayerSettings.SplashScreen.show = false;

            // Start clean: leftovers, above all read-only files, make the build fail at its last step.
            FileUtil.DeleteFileOrDirectory(OutputPath);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { BoothScene },
                locationPathName = OutputPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });

            var summary = report.summary;
            Debug.Log($"[TactiPulseWebBuild] {summary.result}: {summary.totalSize / (1024 * 1024)} MB, " +
                      $"{summary.totalErrors} errors, {summary.totalTime.TotalSeconds:0}s -> {OutputPath}");
            if (Application.isBatchMode) EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>
        /// Desktop build used for store screenshots and local play:
        /// Builds/Linux/TactiPulse.x86_64 -tactipulse-screenshots &lt;folder&gt;
        /// </summary>
        [MenuItem("TactiPulse/Build Linux Desktop")]
        public static void BuildLinux()
        {
            EnsureRuntimeShadersIncluded();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { BoothScene },
                locationPathName = "Builds/Linux/TactiPulse.x86_64",
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None
            });
            Debug.Log($"[TactiPulseWebBuild] Linux {report.summary.result}");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        private static void EnsureRuntimeShadersIncluded()
        {
            var settings = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
            var serialized = new SerializedObject(settings);
            var list = serialized.FindProperty("m_AlwaysIncludedShaders");
            var existing = Enumerable.Range(0, list.arraySize)
                .Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue)
                .ToList();
            foreach (var name in RuntimeShaders)
            {
                var shader = Shader.Find(name);
                if (shader == null || existing.Contains(shader)) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
                existing.Add(shader);
                Debug.Log($"[TactiPulseWebBuild] Always including shader '{name}'.");
            }
            serialized.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }
    }
}
