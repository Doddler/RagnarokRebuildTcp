using System;
using Unity.Properties;

namespace Assets.Scripts.ImportUtility
{
    [Serializable]
    public sealed class RoImportContext
    {
        public string DataDirectory { get; }
        public string CatalogPath { get; }
        public string ProfilePath { get; }
        public RoImportProfile Profile { get; set; }
        [CreateProperty] public bool Force { get; set; }

        public RoImportContext(string dataDirectory, string catalogPath, string profilePath, RoImportProfile profile, bool force)
        {
            DataDirectory = dataDirectory;
            CatalogPath = catalogPath;
            ProfilePath = profilePath;
            Profile = profile;
            Force = force;
        }
    }
}