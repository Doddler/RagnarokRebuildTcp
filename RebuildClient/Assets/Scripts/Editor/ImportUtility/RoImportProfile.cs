using System;
using System.IO;
using UnityEngine;

namespace Assets.Scripts.ImportUtility
{
    [Serializable]
    public class RoProfileResources
    {
        public string[] audios;
        public string[] icons;
        public string[] sprites;
    }

    [Serializable]
    public class RoImportProfile
    {
        [NonSerialized] public string FileName;
        [NonSerialized] public string AssetPath;
        [NonSerialized] public bool IsFullImport;

        public string name;
        public string description;
        public RoProfileResources resources;

        public static RoImportProfile ReadFromJson(string filePath)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException("The server sound listing is missing.", filePath);

            var json = File.ReadAllText(filePath);

            var profile = JsonUtility.FromJson<RoImportProfile>(json);
            profile.FileName = Path.GetFileName(filePath);
            profile.AssetPath = filePath;

            return profile;
        }
    }
}
