using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Assets.Scripts.ImportUtility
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
        private const string CATALOG_PATH = "Assets/StreamingAssets/ClientConfigGenerated/V2/audio.json";
        private const string TARGET_PATH = "Assets/Sounds";
        private const string AUDIO_SUBFOLDER = "wav";

        private static readonly string[] AllowedExtensions = { ".wav", ".ogg" };

        private IReadOnlyList<RoImportEntry> importPlan;

        public IReadOnlyList<RoCatalogEntry> Catalog;

        public AudioImport()
        {
            Id = "audio";
            DisplayName = "Audio";

            Catalog = ReadCatalog(CATALOG_PATH);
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
            if (!File.Exists(catalogPath))
                throw new FileNotFoundException("The server sound listing is missing.", catalogPath);

            var json = File.ReadAllText(catalogPath);
            var listing = JsonUtility.FromJson<AudioListing>(json);
            var entries = listing.effects;
            Count = entries.Length;

            return entries.ToArray();
        }

        public IReadOnlyList<RoImportEntry> GetImportPlan(RoImportContext context)
        {
            var requestedIds = context.Profile?.resources?.audios ?? Array.Empty<string>();
            var catalogById = Catalog.ToLookup(entry => entry.id);

            foreach (var id in requestedIds.Distinct())
            {
                if (!catalogById.Contains(id))
                {
                    Debug.LogWarning($"[Audio] Unknown audio id '{id}'.");
                    Skipped++;
                }
            }

            var selectedIds = requestedIds.ToHashSet();
            var filteredCatalog = context.Profile?.IsFullImport == false ?
                Catalog
                    .Where(entry => selectedIds.Contains(entry.id))
                    .ToArray() :
                Catalog;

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

        public override void PreProcess(RoImportContext context)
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
                    Debug.LogError($"[Audio] File {file.name} is null.");
                    Failed++;
                    continue;
                }

                if (file.sources.Length == 0)
                {
                    Debug.LogWarning($"[Audio] No files found for {file.name}");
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

                    var status = Utils.Copy(sourcePath, targetPath, context.Force);
                    switch (status)
                    {
                        case RoImportStatus.SUCCESS:
                            Debug.Log($"[Audio] Successfully copied {file.name}");
                            break;
                        case RoImportStatus.SKIPPED:
                            Debug.LogWarning($"[Audio] Skipped copying {file.name}");
                            anySkipped = true;
                            break;
                        case RoImportStatus.FAILED:
                            Debug.LogError($"[Audio] Failed to copy {file.name}");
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
        }

        public void PostProcess(RoImportContext context)
        {
            AssetDatabase.Refresh();
        }

        public override void Import(RoImportContext context)
        {
            Success = 0;
            Skipped = 0;
            Failed = 0;

            PreProcess(context);
            Process(context);
            PostProcess(context);

            Finished = true;
            Debug.Log($"[Audio] {Success} Success, {Skipped} Skipped, {Failed} Failed");
        }

        private string GetTargetPath(string sourceFolder, string targetFolder, string filePath)
        {
            var relativePath = Path.GetRelativePath(sourceFolder, filePath);
            var targetPath = Path.Combine(targetFolder, relativePath);

            var filename = Path.GetFileNameWithoutExtension(filePath);

            //FIXME do a proper mapping in pre-processing
            if (filename == "버튼소리")
            {
                return targetPath.Replace(filename, "button");
            }

            return targetPath;
        }

        public override int GetProfileResourceCount(RoImportProfile profile)
        {
            if (profile?.IsFullImport == true)
                return Count;

            var selectedIds = (profile?.resources?.audios ?? Array.Empty<string>()).ToHashSet();
            return Catalog.Count(entry => selectedIds.Contains(entry.id));
        }
    }
}
