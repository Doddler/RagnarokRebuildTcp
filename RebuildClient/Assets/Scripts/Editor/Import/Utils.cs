using System;
using System.IO;
using UnityEngine;

namespace Assets.Scripts.Editor.Import
{
    public class Utils
    {
        public static bool Copy(string source, string destination, bool force, out RoImportStatus status)
        {
            if (!File.Exists(source))
            {
                Debug.LogError($"Source file not found: {source}");
                status = RoImportStatus.FAILED;
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination));

            try
            {
                File.Copy(source, destination, force);
            }
            catch (IOException ex) when ((ex.HResult & 0xFFFF) == 80)
            {
                Debug.LogWarning($"[SKIP] File already exists: {Path.GetFileName(source)}");
                status = RoImportStatus.SKIPPED;
                return false;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[FAIL] Failed to copy {source} to {destination}: {ex.Message}");
                status = RoImportStatus.FAILED;
                return false;
            }

            status = RoImportStatus.SUCCESS;
            return true;
        }
    }
}
