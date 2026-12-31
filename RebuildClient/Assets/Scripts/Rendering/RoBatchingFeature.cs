using UnityEngine;
using UnityEngine.Rendering.Universal;

[DisallowMultipleRendererFeature]
public partial class RoBatchingFeature : ScriptableRendererFeature
{
    public bool BatchSprites = true;
    public bool BatchDamageIndicators = true;
    public bool BatchEffects = true;

    [Header("Sprites and Ground Items")]
    public bool EnableTickGroups = true;
    [Min(1)] public int AtlasInitialSliceCount = 3;
    public Shader AtlasBlitShader;

    [Header("Damage Indicators")]
    public Mesh DamageMesh;
    public Shader DamageShader;
    public GameObject DamageAtlasBaker;

    internal static RoBatchingFeature Instance { get; private set; }
    internal bool SpritesEnabled => isActive && BatchSprites;
    internal bool DamageIndicatorsEnabled => isActive && BatchDamageIndicators;
    internal bool TickGroupsEnabled => isActive && EnableTickGroups;
    internal static bool EffectsEnabled => Instance != null && Instance.isActive && Instance.BatchEffects;

    internal static void Initialize()
    {
        Instance = FindFeature();

        var batchers = new GameObject("RoBatchers");
        if (Instance != null)
            batchers.AddComponent<RoSpriteAndGroundItemBatcher>();
        batchers.AddComponent<DamageIndicatorBatcher>();
    }

    private static RoBatchingFeature FindFeature()
    {
        var pipeline = UniversalRenderPipeline.asset;
        if (pipeline == null)
            return null;

        foreach (var renderer in pipeline.rendererDataList)
        {
            if (renderer != null && renderer.TryGetRendererFeature<RoBatchingFeature>(out var feature))
                return feature;
        }

        return null;
    }
}
