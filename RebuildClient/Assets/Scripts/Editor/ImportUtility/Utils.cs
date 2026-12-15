using System;
using System.IO;
using UnityEngine;

namespace Assets.Scripts.ImportUtility
{
    public class Utils
    {
        public static RoImportStatus Copy(string source, string destination, bool force)
        {
            if (!File.Exists(source))
            {
                Debug.LogError($"[Copy] Source file not found: {source}");
                return RoImportStatus.FAILED;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination));

            try
            {
                if (force || !File.Exists(destination))
                    File.Copy(source, destination, force);
                else
                    return RoImportStatus.SKIPPED;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Copy] Error during copy: {ex.Message}");
                return RoImportStatus.FAILED;
            }

            return RoImportStatus.SUCCESS;
        }
    }
}
