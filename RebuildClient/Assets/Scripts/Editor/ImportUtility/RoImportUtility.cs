using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Properties;
using UnityEditor;
using UnityEngine;

namespace Assets.Scripts.ImportUtility
{
    public class RoImportUtility
    {
        public string DataPath
        {
            get => EditorPrefs.GetString("RagnarokDataPath", "");
            set => EditorPrefs.SetString("RagnarokDataPath", value);
        }
        public string ProfilesPath
        {
            get => EditorPrefs.GetString("RagnarokProfilesPath", "");
            set => EditorPrefs.SetString("RagnarokProfilesPath", value);
        }
        public int SelectedProfileIndex
        {
            get => Context == null ? -1 : profiles.IndexOf(Context.Profile);
            set
            {
                if (value < 0 || value >= profiles.Count) return;

                Context.Profile = profiles[value];
            }
        }
        [CreateProperty] public string SelectedProfileDescription => Context?.Profile?.description ?? string.Empty;

        public IReadOnlyList<RoImport> Importers;
        public readonly List<RoImportProfile> profiles = new();
        public List<string> ProfilesNames => profiles.Select(profile => profile.name).ToList();
        public IReadOnlyList<int> ActiveImporters => Importers
            .Select((importer, index) => index)
            .Where(index => Importers[index].Active)
            .ToList();

        public RoImportContext Context { get; private set; }
        [CreateProperty] public bool Force = false;

        public void Setup()
        {
            RoImportMapping.Instance.ReadFromJson("Assets/ImportMapping.json");
            RegisterImporters();
            LoadProfiles();

            Context = new RoImportContext(
                DataPath,
                profiles[0],
                false
            );
        }

        public void LoadProfiles()
        {
            profiles.Clear();

            if (!Directory.Exists(ProfilesPath)) return;

            // default Full profile
            profiles.Add(new RoImportProfile
            {
                name = "Full",
                description = "Full import profile",
                IsFullImport = true,
            });

            var files = Directory.GetFiles(
                ProfilesPath,
                "*.json",
                SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);

            foreach (var path in files)
            {
                var profile = RoImportProfile.ReadFromJson(path);

                if (profile == null)
                {
                    Debug.LogError($"[Ragnarok Import Utility] Could not load profile: '{path}'");
                    continue;
                }

                profiles.Add(profile);
            }
        }

        private void RegisterImporters()
        {
            Importers = new List<RoImport>
            {
                new AudioImport(
                    "Audio",
                    "Assets/StreamingAssets/ClientConfigGenerated/V2/audios.json",
                    new[] { "wav" },
                    "Assets/Imported/Sounds",
                    new[] { ".wav", ".ogg" }),
                new IconImport(
                    "Icon",
                    "Assets/StreamingAssets/ClientConfigGenerated/V2/icons2.json",
                    new[] { "texture/유저인터페이스/item", "texture/유저인터페이스/collection" },
                    "Assets/Imported/Icons",
                    new[] { ".bmp" }),
            };
        }

        public void StartImport()
        {
            foreach (var importer in Importers)
            {
                if (importer.Active) importer.Import(Context);
            }
        }
    }
}
