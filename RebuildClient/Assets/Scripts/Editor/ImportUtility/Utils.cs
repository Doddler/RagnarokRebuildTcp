using System;
using System.IO;
using UnityEngine;

namespace Assets.Scripts.ImportUtility
{
    public class Utils
    {
        private const int FILE_ALREADY_EXISTS = 80; //FIXME not pretty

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
                File.Copy(source, destination, force);
            }
            catch (IOException ex) when ((ex.HResult & 0xFFFF) == FILE_ALREADY_EXISTS)
            {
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
