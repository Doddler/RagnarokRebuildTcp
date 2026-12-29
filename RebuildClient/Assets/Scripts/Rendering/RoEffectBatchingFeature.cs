using UnityEngine.Rendering.Universal;

[DisallowMultipleRendererFeature]
public class RoEffectBatchingFeature : ScriptableRendererFeature
{
    internal static bool IsEnabled()
    {
        var pipeline = UniversalRenderPipeline.asset;
        if (pipeline == null)
            return false;

        foreach (var renderer in pipeline.rendererDataList)
        {
            if (renderer == null)
                continue;

            var feature = renderer.rendererFeatures.Find(f => f is RoEffectBatchingFeature);
            if (feature != null)
                return feature.isActive;
        }

        return false;
    }

    public override void Create()
    {
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
    }
}
