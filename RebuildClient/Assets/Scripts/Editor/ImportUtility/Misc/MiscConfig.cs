namespace Assets.Scripts.ImportUtility
{
    public sealed class MiscConfig : RoImportConfig
    {
        public override string DisplayName => "Misc";

        public override string CatalogPath =>
            "Assets/StreamingAssets/ClientConfigGenerated/V2/placeholder.json";

        public override string[] BasePaths => new[]
        {
            "texture/유저인터페이스/item",
            "texture/유저인터페이스/collection"
        };

        public override string TargetPath => "Assets/Imported/Icons";

        public override string[] AllowedExtensions => new[] { ".bmp" };

        public string ItemFolder => TargetPath + "/texture/UI/item";
        public string CollectionFolder => TargetPath + "/texture/UI/collection";

        public string IconAtlas => TargetPath + "/IconAtlas.spriteatlasv2";
        public string CollectionAtlas => TargetPath + "/Collection.spriteatlasv2";
    }
}