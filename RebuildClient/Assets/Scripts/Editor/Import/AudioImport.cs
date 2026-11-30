using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Assets.Scripts.Editor.Import
{
    [Serializable]
    public sealed class AudioEntry : RoCatalogEntry { }

    [Serializable]
    public sealed class AudioListing
    {
        public AudioEntry[] effects;
    }

    public sealed class AudioImport : RoImport
    {
        private const string SOURCE_PATH = "Assets/StreamingAssets/ClientConfigGenerated/V2/audio.json";
        private const string TARGET_PATH = "Assets/Sounds";
        private const string AUDIO_SUBFOLDER = "wav";

        private static readonly string[] AllowedExtensions = { ".wav", ".ogg" };

        private IReadOnlyList<RoImportEntry> importPlan;

        public IReadOnlyList<RoCatalogEntry> Catalog;

        public AudioImport()
        {
            Id = "audio";
            DisplayName = "Audio";
            Catalog = ReadCatalog(SOURCE_PATH);
        }

        public override IReadOnlyList<RoDataFolderEntry> ReadDataFolder(string folderPath)
        {
            Debug.Log($"Reading data folder: {folderPath}");

            var resouceFolder = Path.Combine(folderPath, AUDIO_SUBFOLDER);

            if (!Directory.Exists(resouceFolder))
                throw new DirectoryNotFoundException($"The folder '{resouceFolder}' does not exist.");

            var files = Directory.GetFiles(resouceFolder, "*", SearchOption.AllDirectories)
                .Where(file => AllowedExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                .ToArray();

            return files.Select(file => new RoDataFolderEntry
            {
                path = file,
                filename = Path.GetFileName(file)
            }).ToArray();
        }

        public override IReadOnlyList<RoCatalogEntry> ReadCatalog(string catalogPath)
        {
            if (!File.Exists(SOURCE_PATH))
                throw new FileNotFoundException("The server sound listing is missing.", SOURCE_PATH);

            var json = File.ReadAllText(SOURCE_PATH);
            var listing = JsonUtility.FromJson<AudioListing>(json);
            var entries = listing.effects;
            Count = entries.Length;

            return entries.ToArray();
        }

        public IReadOnlyList<RoImportEntry> GetImportPlan(RoImportContext context)
        {
            var profile = context.Profile;
            var filteredCatalog = profile == null ?
                Catalog :
                Catalog.Where(entry => profile.resources.audios.Contains(entry.id)).ToArray();

            var dataFiles = ReadDataFolder(context.DataDirectory);
            var sourceFolder = Path.Combine(context.DataDirectory, AUDIO_SUBFOLDER);

            var importPlan = new List<RoImportEntry>();
            foreach (var catalogEntry in filteredCatalog)
            {
                var matchingFiles = dataFiles.Where(file => Path.GetFileNameWithoutExtension(file.filename) == catalogEntry.name).ToArray();
                importPlan.Add(new RoImportEntry
                {
                    id = catalogEntry.id,
                    name = catalogEntry.name,
                    sources = matchingFiles.Select(file => file.path).ToArray(),
                    targets = matchingFiles.Select(file => GetTargetPath(sourceFolder, TARGET_PATH, file.path)).ToArray()
                });
            }

            return importPlan.ToArray();
        }

        public void PreProcess(RoImportContext context)
        {
            Finished = false;
            importPlan = GetImportPlan(context);
        }

        public void Process(RoImportContext context)
        {
            foreach (var file in importPlan)
            {
                if (file == null)
                {
                    Debug.LogError($"[FAI] File {file.name} is null.");
                    Failed++;
                    continue;
                }

                if (file.sources.Length == 0)
                {
                    Debug.LogWarning($"[SKIP] No files found for {file.name}");
                    Skipped++;
                    continue;
                }

                var anySkipped = false;
                var anyFailed = false;

                for (var i = 0; i < file.sources.Length; i++)
                {
                    var sourcePath = file.sources[i];
                    var targetPath = file.targets[i];

                    Directory.CreateDirectory(Path.GetDirectoryName(targetPath));

                    Debug.Log($"NAME {file.name}\nSOURCE {sourcePath}\nTARGET {targetPath}");

                    Utils.Copy(sourcePath, targetPath, context.Force, out var status);
                    switch (status)
                    {
                        case RoImportStatus.SUCCESS:
                            break;
                        case RoImportStatus.SKIPPED:
                            anySkipped = true;
                            break;
                        case RoImportStatus.FAILED:
                            anyFailed = true;
                            break;
                    }
                }

                if (anyFailed)
                    Failed++;
                else if (anySkipped)
                    Skipped++;
                else
                    Success++;
            }

            Debug.Log($"{Success} Success, {Skipped} Skipped, {Failed} Failed");
        }

        public void PostProcess(RoImportContext context)
        {
            AssetDatabase.Refresh();
            Finished = true;
        }

        public override void Import(RoImportContext context)
        {
            Success = 0;
            Skipped = 0;
            Failed = 0;

            PreProcess(context);
            Process(context);
            PostProcess(context);
        }

        private string GetTargetPath(string sourceFolder, string targetFolder, string filePath)
        {
            var relativePath = Path.GetRelativePath(sourceFolder, filePath);
            var targetPath = Path.Combine(targetFolder, relativePath);

            var filename = Path.GetFileNameWithoutExtension(filePath);

            if (filename == "버튼소리")
            {
                return targetPath.Replace(filename, "button");
            }

            return targetPath;
        }
    }
}
