using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Properties;
using UnityEditor;
using UnityEngine;

namespace Assets.Scripts.ImportUtility
{
    public sealed class RoImportResult
    {
        public readonly int Success = 0;
        public readonly int Skipped = 0;
        public readonly int Failed = 0;
    }

    [Serializable]
    public class RoDataFolderEntry
    {
        public string filename;
        public string path;
    }

    [Serializable]
    public class RoCatalogEntry
    {
        public string id;
        public string name;
        public string enName;
    }

    public abstract class RoCatalogList
    {
        public abstract IReadOnlyList<RoCatalogEntry> AllEntries { get; }
    }

    [Serializable]
    public class RoImportEntry
    {
        public string id;
        public string name;
        public string[] sources;
        public string[] targets;
    }

    public abstract class RoImport
    {
        protected virtual string CATALOG_PATH => "";
        protected virtual string TARGET_PATH => "";

        protected virtual string[] AllowedExtensions => Array.Empty<string>();

        public string Id { get; protected set; }
        public string DisplayName { get; protected set; }
        public int Count { get; protected set; }

        public int Success { get; protected set; } = 0;
        public int Skipped { get; protected set; } = 0;
        public int Failed { get; protected set; } = 0;

        [CreateProperty] public bool Active { get; set; } = false;
        public bool Finished { get; protected set; } = false;

        protected IReadOnlyList<RoImportEntry> importPlan;

        #region Import Methods
        public virtual void PreProcess(RoImportContext context)
        {
            Finished = false;
            importPlan = GetImportPlan(context);
        }

        public virtual void Process(RoImportContext context)
        {
            foreach (var file in importPlan)
            {
                if (file == null)
                {
                    Debug.LogError($"[{DisplayName}] File {file.name} is null.");
                    Failed++;
                    continue;
                }

                if (file.sources.Length == 0)
                {
                    Debug.LogWarning($"[{DisplayName}] No files found for {file.name}");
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
                            Debug.Log($"[{DisplayName}] Successfully copied {file.name}");
                            break;
                        case RoImportStatus.SKIPPED:
                            Debug.LogWarning($"[{DisplayName}] Skipped copying {file.name}");
                            anySkipped = true;
                            break;
                        case RoImportStatus.FAILED:
                            Debug.LogError($"[{DisplayName}] Failed to copy {file.name}");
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

        public virtual void PostProcess(RoImportContext context)
        {
            AssetDatabase.Refresh();
        }

        public virtual void Import(RoImportContext context)
        {
            Success = 0;
            Skipped = 0;
            Failed = 0;

            PreProcess(context);
            Process(context);
            PostProcess(context);

            Finished = true;
            Debug.Log($"[{DisplayName}] {Success} Success, {Skipped} Skipped, {Failed} Failed");
        }
        #endregion

        #region Utils
        protected abstract IReadOnlyList<RoImportEntry> GetImportPlan(RoImportContext context);

        public abstract int GetProfileResourceCount(RoImportProfile profile);

        protected string GetTargetPath(string sourceFolder, string targetFolder, string filePath, RoCatalogEntry catalogEntry)
        {
            var relativePath = Path.GetRelativePath(sourceFolder, filePath);
            var pathSegments = relativePath.Split(
                new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);

            for (var i = 0; i < pathSegments.Length; i++)
            {
                var segment = pathSegments[i];
                var extension = Path.GetExtension(segment);
                var stem = Path.GetFileNameWithoutExtension(segment);
                var translated = RoImportMapping.Instance.GetEnglish(stem);

                // The catalog translation is authoritative for the imported file name.
                if (i == pathSegments.Length - 1 && !string.IsNullOrEmpty(catalogEntry?.enName))
                    translated = catalogEntry.enName;

                if (!string.IsNullOrEmpty(translated))
                    pathSegments[i] = translated + extension;
            }

            return Path.Combine(new[] { targetFolder }.Concat(pathSegments).ToArray());
        }
        #endregion
    }

    public abstract class RoImport<TCatalog> : RoImport where TCatalog : RoCatalogList
    {
        protected TCatalog Catalog;

        protected abstract string[] GetProfileResources(RoImportProfile profile);

        protected virtual IReadOnlyList<RoDataFolderEntry> ReadDataFolder(string folderPath)
        {
            var resouceFolder = Path.Combine(folderPath);

            if (!Directory.Exists(resouceFolder))
                throw new DirectoryNotFoundException($"The folder '{resouceFolder}' does not exist.");

            var files = Directory.GetFiles(resouceFolder, "*", SearchOption.AllDirectories)
                .Where(file => AllowedExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                .ToArray();

            return files.Select(file => new RoDataFolderEntry
            {
                path = file,
                filename = Path.GetFileNameWithoutExtension(file)
                    .Normalize(NormalizationForm.FormC)
            }).ToArray();
        }

        protected virtual TCatalog ReadCatalog(string catalogPath)
        {
            if (!File.Exists(catalogPath))
                throw new FileNotFoundException($"[{DisplayName}] The server catalog is missing.", catalogPath);

            var json = File.ReadAllText(catalogPath);
            var listing = JsonUtility.FromJson<TCatalog>(json);

            if (listing == null)
                throw new InvalidDataException($"[{DisplayName}] The catalog could not be parsed.");

            foreach (var entry in listing.AllEntries)
            {
                if (entry?.name != null)
                    entry.name = entry.name.Normalize(NormalizationForm.FormC);
            }

            Count = listing.AllEntries.Count;

            return listing;
        }

        protected override IReadOnlyList<RoImportEntry> GetImportPlan(RoImportContext context)
        {
            var requestedIds = GetProfileResources(context.Profile);
            var catalogById = Catalog.AllEntries.ToLookup(entry => entry.id);

            foreach (var id in requestedIds.Distinct())
            {
                if (!catalogById.Contains(id))
                {
                    Debug.LogWarning($"[{DisplayName}] Unknown resource id '{id}'.");
                    Skipped++;
                }
            }

            var selectedIds = requestedIds.ToHashSet();
            var filteredCatalog = context.Profile?.IsFullImport == false ?
                Catalog.AllEntries
                    .Where(entry => selectedIds.Contains(entry.id))
                    .ToArray() :
                Catalog.AllEntries;

            var sourceFolder = context.DataDirectory;
            var dataFiles = ReadDataFolder(sourceFolder);

            var importPlan = new List<RoImportEntry>();
            foreach (var catalogEntry in filteredCatalog)
            {
                var matchingFiles = dataFiles
                    .Where(file => string.Equals(
                        file.filename,
                        catalogEntry.name,
                        StringComparison.OrdinalIgnoreCase))
                    .ToArray();

                importPlan.Add(new RoImportEntry
                {
                    id = catalogEntry.id,
                    name = catalogEntry.name,
                    sources = matchingFiles
                        .Select(file => file.path)
                        .ToArray(),
                    targets = matchingFiles
                        .Select(file => GetTargetPath(sourceFolder, TARGET_PATH, file.path, catalogEntry))
                        .ToArray()
                });
            }

            return importPlan.ToArray();
        }

        public override int GetProfileResourceCount(RoImportProfile profile)
        {
            if (profile?.IsFullImport == true)
                return Count;

            var selectedIds = (GetProfileResources(profile) ?? Array.Empty<string>()).ToHashSet();
            return Catalog.AllEntries.Count(entry => selectedIds.Contains(entry.id));
        }
    }

    public sealed class RoImportCountDisplay
    {
        private readonly int profileCount;
        private readonly int totalCount;

        public RoImportCountDisplay(int profileCount, int totalCount)
        {
            this.profileCount = profileCount;
            this.totalCount = totalCount;
        }

        [CreateProperty]
        public string Text
        {
            get
            {
                var perc = totalCount > 0 ? (float)profileCount / totalCount * 100 : 0;
                return $"{profileCount} / {totalCount} ({perc:0.00}%)";
            }
        }
    }
}
