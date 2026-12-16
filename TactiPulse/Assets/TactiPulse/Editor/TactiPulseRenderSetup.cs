using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TactiPulse.EditorTools
{
    /// <summary>
    /// Points the project's URP asset at a Universal (3D forward) renderer with
    /// soft shadows, HDR, MSAA and screen-space ambient occlusion. The project was
    /// created from the Universal 2D template, whose 2D renderer ignores 3D lights
    /// and shadows. Idempotent: safe to run again.
    /// Menu: TactiPulse > Configure 3D Renderer. The Web and Linux builds run it first.
    /// </summary>
    public static class TactiPulseRenderSetup
    {
        private const string PipelinePath = "Assets/Settings/UniversalRP.asset";
        private const string RendererPath = "Assets/Settings/UniversalRenderer.asset";
        private const string Renderer2DPath = "Assets/Settings/Renderer2D.asset";
        private const string DefaultPostProcessDataPath =
            "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        [MenuItem("TactiPulse/Configure 3D Renderer")]
        public static void Configure()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(DefaultPostProcessDataPath);
                AssetDatabase.CreateAsset(renderer, RendererPath);
                Debug.Log($"[TactiPulseRenderSetup] Created {RendererPath}.");
            }
            EnsureAmbientOcclusion(renderer);

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            var renderer2D = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(Renderer2DPath);
            var serialized = new SerializedObject(pipeline);
            var list = serialized.FindProperty("m_RendererDataList");
            // Universal renderer first (default); keep the 2D renderer listed so nothing that indexes it breaks.
            list.arraySize = renderer2D != null ? 2 : 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            if (renderer2D != null) list.GetArrayElementAtIndex(1).objectReferenceValue = renderer2D;
            serialized.FindProperty("m_DefaultRendererIndex").intValue = 0;
            serialized.FindProperty("m_SupportsHDR").boolValue = true;
            serialized.FindProperty("m_MSAA").intValue = (int)MsaaQuality._4x;
            serialized.FindProperty("m_MainLightShadowsSupported").boolValue = true;
            serialized.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            serialized.FindProperty("m_SoftShadowsSupported").boolValue = true;
            serialized.FindProperty("m_ShadowDistance").floatValue = 45f;
            serialized.FindProperty("m_ShadowCascadeCount").intValue = 2;
            serialized.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
            serialized.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 8;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(renderer);
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();
            Debug.Log("[TactiPulseRenderSetup] URP now renders through the Universal 3D renderer.");
        }

        private static void EnsureAmbientOcclusion(UniversalRendererData renderer)
        {
            foreach (var feature in renderer.rendererFeatures)
                if (feature is ScreenSpaceAmbientOcclusion) return;

            var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
            ssao.name = "Screen Space Ambient Occlusion";
            AssetDatabase.AddObjectToAsset(ssao, renderer);
            renderer.rendererFeatures.Add(ssao);

            // The renderer keeps a parallel map of feature file ids; keep it in step.
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long localId);
            var serialized = new SerializedObject(renderer);
            var map = serialized.FindProperty("m_RendererFeatureMap");
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
