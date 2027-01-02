namespace Assets.Scripts.ImportUtility
{
    public sealed class SpriteConfig : RoImportConfig
    {
        public override string DisplayName => "Sprite";

        public override string CatalogPath =>
            "sprites.json";

        public override string[] BasePaths => new[]
        {
            "sprite/몬스터"
        };

        public override string TargetPath => "Assets/Imported/Sprites";

        public override string[] AllowedExtensions => new[] { ".spr", ".act" };
    }
}