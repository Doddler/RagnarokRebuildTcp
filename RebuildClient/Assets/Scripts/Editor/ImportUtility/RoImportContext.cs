using System;
using Unity.Properties;

namespace Assets.Scripts.ImportUtility
{
    [Serializable]
    public sealed class RoImportContext
    {
        public string DataDirectory { get; }
        public RoImportProfile Profile { get; set; }
        [CreateProperty] public bool Force { get; set; }

        public RoImportContext(string dataDirectory, RoImportProfile profile, bool force)
        {
            DataDirectory = dataDirectory;
            Profile = profile;
            Force = force;
        }
    }
}