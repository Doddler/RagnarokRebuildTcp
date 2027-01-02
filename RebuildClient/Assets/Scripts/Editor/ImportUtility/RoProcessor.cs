using System;
using System.Linq;
using System.IO;
using UnityEditor;

namespace Assets.Scripts.ImportUtility
{
    public abstract class RoProcessor<TConfig> : AssetPostprocessor
        where TConfig : RoImportConfig, new()
    {
        protected static TConfig Config = new();

        protected static bool IsSupportedAsset(string path)
        {
            return path.StartsWith(
                Config.TargetPath + "/", StringComparison.OrdinalIgnoreCase)
                && Config.AllowedExtensions.Contains(
                    Path.GetExtension(path),
                    StringComparer.OrdinalIgnoreCase);
        }

        protected static bool HasChanges(params string[][] groups)
        {
            return groups.Any(group => group.Any(IsSupportedAsset));
        }
    }
}

//TODO check ActImporter for ScriptImporter base class