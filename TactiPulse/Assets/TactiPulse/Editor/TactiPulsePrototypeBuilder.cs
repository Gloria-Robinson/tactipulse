using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TactiPulse.Editor
{
    /// <summary>
    /// Creates the first prototype scene once the scripts compile. The command
    /// remains available from Tools > TactiPulse if the scene needs rebuilding.
    /// </summary>
    [InitializeOnLoad]
    public static class TactiPulsePrototypeBuilder
    {
        private const string ScenePath = "Assets/Scenes/TactiPulsePrototype.unity";
        private const string Arena3DScenePath = "Assets/Scenes/TactiPulseArena3D.unity";

        static TactiPulsePrototypeBuilder()
        {
            EditorApplication.delayCall += BuildOnFirstImport;
            EditorApplication.delayCall += OpenArena3DOnceReady;
        }

        private static void OpenArena3DOnceReady()
        {
            const string sessionKey = "TactiPulse.Arena3D.Opened";
            if (SessionState.GetBool(sessionKey, false)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += OpenArena3DOnceReady;
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Arena3DScenePath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/TactiPulse/Resources/Characters/Superhero_Male_FullBody.fbx") == null)
            {
                return;
            }
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += OpenArena3DOnceReady;
                return;
            }

            SessionState.SetBool(sessionKey, true);
            if (SceneManager.GetActiveScene().path != Arena3DScenePath)
                EditorSceneManager.OpenScene(Arena3DScenePath, OpenSceneMode.Single);
            Selection.activeGameObject = Object.FindAnyObjectByType<TactiPulseArena3D>()?.gameObject;
            Debug.Log("Opened TactiPulseArena3D. Press Play to run the 3D combat slice.");
        }

        private static void BuildOnFirstImport()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            EnsureSceneInBuildSettings();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/TactiPulse/Resources/SciFiKit/Platforms/Platform_Squares.fbx") != null &&
                AssetDatabase.LoadAssetAtPath<SceneAsset>(Arena3DScenePath) == null)
            {
                BuildArena3DScene();
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                return;
            }

            BuildPrototypeScene();
        }

        [MenuItem("Tools/TactiPulse/Build 3D Arena Scene")]
        public static void BuildArena3DScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Stop Play Mode before building the TactiPulse 3D arena scene.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera");
            var camera = cameraObject.AddComponent<Camera>();
            cameraObject.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.01f, 0.025f, 0.02f, 1f);
            camera.transform.position = new Vector3(0f, 15.5f, -13.5f);
            camera.transform.LookAt(new Vector3(0f, 0f, 1f));

            var root = new GameObject("TactiPulse 3D Arena");
            root.AddComponent<TactiPulseArena3D>();

            EditorSceneManager.SaveScene(scene, Arena3DScenePath);
            EnsureSceneInBuildSettings();
            Selection.activeGameObject = root;
            Debug.Log("TactiPulse 3D arena created from the Quaternius CC0 kit. Press Play to engage.");
        }

        [MenuItem("Tools/TactiPulse/Rebuild Prototype Scene")]
        public static void BuildPrototypeScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Stop Play Mode before rebuilding the TactiPulse prototype scene.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera");
            var camera = cameraObject.AddComponent<Camera>();
            cameraObject.tag = "MainCamera";
            camera.orthographic = true;
            camera.orthographicSize = 5.625f;
            camera.transform.position = new Vector3(0f, 0f, -10f);

            var root = new GameObject("TactiPulse Prototype");
            root.AddComponent<TactiPulsePrototype>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureSceneInBuildSettings();
            Selection.activeGameObject = root;
            Debug.Log("TactiPulse prototype created. Press Play to begin the vertical slice.");
        }

        private static void EnsureSceneInBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            scenes.RemoveAll(scene => scene.path == ScenePath);
            scenes.RemoveAll(scene => scene.path == Arena3DScenePath);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Arena3DScenePath) != null)
                scenes.Insert(0, new EditorBuildSettingsScene(Arena3DScenePath, true));
            scenes.Insert(AssetDatabase.LoadAssetAtPath<SceneAsset>(Arena3DScenePath) != null ? 1 : 0,
                new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
