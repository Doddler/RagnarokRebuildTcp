namespace Assets.Scripts.ImportUtility
{
    public sealed class AudioConfig : RoImportConfig
    {
        public override string DisplayName => "Audio";

        public override string CatalogPath =>
            "Assets/StreamingAssets/ClientConfigGenerated/V2/audios.json";

        public override string[] BasePaths => new[] { "wav" };

        public override string TargetPath => "Assets/Imported/Sounds";

        public override string[] AllowedExtensions => new[] { ".wav", ".ogg" };
    }
}