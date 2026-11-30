using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Assets.Scripts.Editor.Import
{
    public sealed class RoImportUtilityWindow : EditorWindow
    {
        private const string PROFILES_DIR = "Assets/StreamingAssets/ProjectConfig/V2";

        private readonly List<RoImportProfile> profiles = new();
        private readonly List<string> validationErrors = new();
        private readonly HashSet<string> selectedImporterIds = new(StringComparer.Ordinal);
        private string[] profileNames;
        private readonly List<RoImport> importers = new();
        private int selectedProfile;
        private bool force;

        [MenuItem("Ragnarok/Import Utility", priority = 2)]
        public static void OpenMinimum()
        {
            var window = GetWindow<RoImportUtilityWindow>("Ragnarok Import Utility");
            window.RegisterImporters();
            window.LoadProfiles(null);
            window.Show();
        }

        private void OnEnable()
        {
            RegisterImporters();
            LoadProfiles(null);
        }

        private void LoadProfiles(string preferredFile)
        {
            profiles.Clear();

            if (!Directory.Exists(PROFILES_DIR)) return;

            profiles.Add(new RoImportProfile { name = "Full", description = "Full import profile" });

            var files = Directory.GetFiles(PROFILES_DIR, "*.json", SearchOption.TopDirectoryOnly).OrderBy(path => path, StringComparer.OrdinalIgnoreCase);
            foreach (var path in files)
            {
                try
                {
                    var profile = RoImportProfile.ReadFromJson(path);
                    if (profile == null)
                        continue;

                    profiles.Add(profile);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[Ragnarok Import Utility] Could not load profile '{path}': {e.Message}");
                }
            }

            profileNames = profiles.Select(profile => profile.name).ToArray();

            selectedProfile = Mathf.Clamp(
                selectedProfile, 0, Math.Max(0, profiles.Count - 1)
            );

            if (!string.IsNullOrWhiteSpace(preferredFile))
            {
                var index = profiles.FindIndex(
                    profile => string.Equals(
                        profile.FileName,
                        preferredFile,
                        StringComparison.OrdinalIgnoreCase)
                    );
                if (index >= 0)
                    selectedProfile = index;
            }
        }

        private void OpenFilePicker()
        {
            var oldPath = EditorPrefs.GetString("RagnarokDataPath", null);

            var startPath = string.IsNullOrWhiteSpace(oldPath) || !Directory.Exists(oldPath)
                ? Environment.GetFolderPath(Environment.SpecialFolder.Personal)
                : oldPath;

            var path = EditorUtility.OpenFolderPanel("Locate Ragnarok Data Folder", startPath, "");

            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
                return;

            EditorPrefs.SetString("RagnarokDataPath", path);
        }

        private void RegisterImporters()
        {
            importers.Clear();

            importers.Add(new AudioImport());
            // var dataFolder = EditorPrefs.GetString("RagnarokDataPath", null);
            // importers[0].Import(
            //     EditorPrefs.GetString("RagnarokDataPath", null),
            //     profiles[selectedProfile],
            //     force
            // );
        }

        private void StartImport()
        {
            //FIXME handle multiple importers and errors
            var context = new RoImportContext(
                EditorPrefs.GetString("RagnarokDataPath", null),
                profiles[selectedProfile].name == "Full" ? null : profiles[selectedProfile],
                force
            );

            foreach (var importer in importers)
            {
                if (selectedImporterIds.Contains(importer.Id))
                    importer.Import(context);
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Choose a resource profile and the registered importers to run. Profile imports include the dependencies resolved from the server listings.",
                MessageType.Info);

            if (profiles.Count == 0)
            {
                EditorGUILayout.HelpBox($"No JSON profiles were found in {PROFILES_DIR}.", MessageType.Error);
                if (GUILayout.Button("Refresh Profiles"))
                    LoadProfiles(null);
                return;
            }

            if (GUILayout.Button("Locate Data Folder"))
                OpenFilePicker();

            EditorGUILayout.LabelField("Data folder", EditorPrefs.GetString("RagnarokDataPath", "Not set"));

            int profileIndex;
            profileIndex = EditorGUILayout.Popup("Profile", selectedProfile, profileNames);
            if (profileIndex != selectedProfile)
            {
                selectedProfile = profileIndex;
                // RefreshSelectedProfile();
            }

            var profile = profiles[selectedProfile];
            EditorGUILayout.LabelField("Description", profile.description, EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();

            EditorGUI.BeginChangeCheck();
            var nextForce = EditorGUILayout.Toggle("Force Import", force);
            if (EditorGUI.EndChangeCheck() && nextForce != force)
            {
                force = nextForce;
                // RefreshSelectedProfile(preserveImporterSelection: true);
            }

            EditorGUILayout.LabelField("Importers", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(22);
            EditorGUILayout.LabelField("Importer", EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField("Resources", EditorStyles.miniBoldLabel);
            EditorGUILayout.EndHorizontal();

            foreach (var importer in importers)
            {
                var selected = selectedImporterIds.Contains(importer.Id);
                EditorGUILayout.BeginHorizontal();
                var next = EditorGUILayout.Toggle(selected, GUILayout.Width(18));
                EditorGUILayout.LabelField(importer.DisplayName);

                // FIXME temporary
                if (profile.name != "Full")
                {
                    var pcount = profile.resources.audios.Length;
                    EditorGUILayout.LabelField($"{pcount} / {importer.Count}");
                }
                else
                {
                    EditorGUILayout.LabelField($"{importer.Count}");
                }

                EditorGUILayout.EndHorizontal();
                if (next)
                    selectedImporterIds.Add(importer.Id);
                else
                    selectedImporterIds.Remove(importer.Id);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Unselect All"))
                UnselectAll();
            if (GUILayout.Button("Select All"))
                SelectAll();

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh Profiles"))
                LoadProfiles(Path.GetFileName(profile.AssetPath));
            if (GUILayout.Button("Import"))
                EditorApplication.delayCall += StartImport;

            EditorGUILayout.EndHorizontal();

            foreach (var importer in importers)
            {
                if (importer.Finished)
                    EditorGUILayout.HelpBox($"{importer.DisplayName}: SUCCESS: {importer.Success} | SKIPPED: {importer.Skipped} | FAILED: {importer.Failed}", MessageType.Info);
            }
        }

        private void UnselectAll()
        {
            selectedImporterIds.Clear();
        }

        private void SelectAll()
        {
            selectedImporterIds.Clear();
            foreach (var importer in importers)
                selectedImporterIds.Add(importer.Id);
        }
    }
}
