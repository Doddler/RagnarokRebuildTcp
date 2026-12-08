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
                resources = null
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
                new AudioImport(),
            };
        }

        public void StartImport()
        {
            var profile = Context.Profile.name == "Full" ? null : Context.Profile;
            foreach (var importer in Importers)
            {
                if (importer.Active) importer.Import(Context);
            }
        }
    }
}
