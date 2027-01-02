namespace Assets.Scripts.ImportUtility
{
    public abstract class RoImportConfig
    {
        public abstract string DisplayName { get; }
        public abstract string CatalogPath { get; }
        public abstract string[] BasePaths { get; }
        public abstract string TargetPath { get; }
        public abstract string[] AllowedExtensions { get; }
    }
}

//TODO refactor base / target into path mapping
// covers translation as well
// data/texture/icons ß-> Assets/Imported/Icons