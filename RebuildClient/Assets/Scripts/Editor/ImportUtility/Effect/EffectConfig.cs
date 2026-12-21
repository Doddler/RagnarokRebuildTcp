namespace Assets.Scripts.ImportUtility
{
    public sealed class EffectConfig : RoImportConfig
    {
        public override string DisplayName => "Effect";

        public override string CatalogPath =>
            "Assets/StreamingAssets/ClientConfigGenerated/V2/placeholder.json";

        public override string[] BasePaths => new[]
        {
            "effect"
        };

        public override string TargetPath => "Assets/Imported/Effects";

        public override string[] AllowedExtensions => new[] { ".bmp" };
    }
}