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
        [CreateProperty]
        public string DataPath
        {
            get => EditorPrefs.GetString("RagnarokDataPath", "");
            set => EditorPrefs.SetString("RagnarokDataPath", value);
        }
        [CreateProperty]
        public string CatalogsPath
        {
            get => EditorPrefs.GetString("RagnarokCatalogsPath", "");
            set => EditorPrefs.SetString("RagnarokCatalogsPath", value);
        }

        [CreateProperty]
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
            RoImportMapping.Instance.ReadFromJson("Assets/ImportMapping.json"); //FIXME use const

            LoadProfiles();
            RegisterImporters();

            Context = new RoImportContext(
                DataPath,
                CatalogsPath,
                ProfilesPath,
                profiles[0],
                Force
            );
        }

        public void LoadCatalogs()
        {
            foreach (var importer in Importers)
            {
                importer.RefreshCatalog(CatalogsPath);
            }
        }

        public void LoadProfiles()
        {
            profiles.Clear();

            // default Full profile
            profiles.Add(new RoImportProfile
            {
                name = "Full",
                description = "Full import profile",
                IsFullImport = true,
            });

            if (!Directory.Exists(ProfilesPath))
            {
                Debug.LogWarning($"[Ragnarok Import Utility] Profiles path does not exist: '{ProfilesPath}'");
                return;
            }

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
                // TODO finish importers
                new AudioImport(),
                new EffectImport(),
                new IconImport(),
                new MapImport(),
                new MiscImport(),
                new SpriteImport(),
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
