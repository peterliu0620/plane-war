using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Phase 0：一键创建并启用 URP（Universal Renderer，兼容 2D Sprite + 3D）。
/// 幂等：重复执行会覆盖同名资产。
/// 命令行：Tuanjie.exe -batchmode -quit -nographics -projectPath ... -executeMethod StarfallUrpSetup.Setup
/// </summary>
public static class StarfallUrpSetup
{
    [MenuItem("Tools/Starfall/Setup URP")]
    public static void Setup()
    {
        const string dir = "Assets/Settings";
        if (!AssetDatabase.IsValidFolder(dir))
            AssetDatabase.CreateFolder("Assets", "Settings");

        const string rendererPath = dir + "/StarfallRenderer.asset";
        const string pipelinePath = dir + "/StarfallPipeline.asset";

        // 1) 渲染器数据（Universal Renderer：能同时渲染 3D 网格与 2D Sprite）
        var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
        if (rendererData == null)
        {
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, rendererPath);
        }

        // 2) 管线资产
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
        if (pipeline == null)
        {
            pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(pipeline, pipelinePath);
        }
        else
        {
            // 重新绑定渲染器数据
            var so = new SerializedObject(pipeline);
            var rdProp = so.FindProperty("m_RendererDataList");
            rdProp.arraySize = 1;
            rdProp.GetArrayElementAtIndex(0).objectReferenceValue = rendererData;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 3) 指定为默认管线（Graphics + Quality）
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;

        AssetDatabase.SaveAssets();
        Debug.Log("[Starfall] URP_SETUP_OK renderer=" + rendererData.name + " pipeline=" + pipeline.name);
    }
}
