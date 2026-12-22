using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Assets.Scripts.ImportUtility
{
    [Serializable]
    public class MappingEntry
    {
        public string korean;
        public string english;
    }

    [Serializable]
    public class MappingRoot
    {
        public MappingEntry[] entries;
        [NonSerialized] public Dictionary<string, string> entriesMap;
    }

    public sealed class RoImportMapping
    {
        private static RoImportMapping instance;
        public static RoImportMapping Instance => instance ??= new RoImportMapping();

        private MappingRoot mapping;

        public void ReadFromJson(string mappingJsonPath)
        {
            if (!File.Exists(mappingJsonPath))
                throw new FileNotFoundException("Mapping JSON file not found.", mappingJsonPath);

            var json = File.ReadAllText(mappingJsonPath);

            mapping = JsonUtility.FromJson<MappingRoot>(json);

            if (mapping == null)
                throw new FileNotFoundException("[Import Mapping] Mapping file not found.");

            mapping.entriesMap = new Dictionary<string, string>();
            foreach (var entry in mapping.entries)
            {
                mapping.entriesMap[Normalize(entry.korean)] = entry.english;
            }
        }

        public string GetEnglish(string korean)
        {
            return mapping.entriesMap.TryGetValue(Normalize(korean), out var english) ? english : null;
        }

        private static string Normalize(string value) =>
            value?.Normalize(NormalizationForm.FormC);
    }
}
