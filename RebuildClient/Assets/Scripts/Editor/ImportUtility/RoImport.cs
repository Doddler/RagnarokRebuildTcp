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
    public abstract class RoImport
    {
        public string Id { get; protected set; }
        public string DisplayName { get; protected set; }

        // protected string CatalogPath;
        protected string[] BasePaths;
        protected string TargetPath;
        protected string[] AllowedExtensions;

        public int Count { get; protected set; }

        public int Success { get; protected set; } = 0;
        public int Skipped { get; protected set; } = 0;
        public int Failed { get; protected set; } = 0;

        [CreateProperty] public bool Active = false;
        public bool Finished { get; protected set; } = false;


        public RoImport(string displayName, string catalogPath, string[] basePaths, string targetPath, string[] allowedExtensions)
        {
            Id = displayName.ToLower();
            DisplayName = displayName;
            // CatalogPath = catalogPath;
            BasePaths = basePaths;
            TargetPath = targetPath;
            AllowedExtensions = allowedExtensions;
        }


        protected abstract IReadOnlyList<RoImportEntry> GetImportPlan(RoImportContext context);
        public abstract int GetProfileResourceCount(RoImportProfile profile);
        public abstract void RefreshCatalog(string catalogPath);


        public virtual IReadOnlyList<RoImportEntry> PreProcess(RoImportContext context)
        {
            Finished = false;
            return GetImportPlan(context);
        }

        public virtual void Process(RoImportContext context, IReadOnlyList<RoImportEntry> importPlan)
        {
            foreach (var file in importPlan)
            {
                if (file == null)
                {
                    Debug.LogError($"[{DisplayName}] File '{file.name}' is null.");
                    Failed++;
                    continue;
                }

                if (file.sources.Length == 0)
                {
                    Debug.LogWarning($"[{DisplayName}] No files found for '{file.name}'");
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
                            OnFileCopied(targetPath);
                            Debug.Log($"[{DisplayName}] Successfully copied {targetPath}");
                            break;
                        case RoImportStatus.SKIPPED:
                            Debug.LogWarning($"[{DisplayName}] Skipped copying {targetPath}");
                            anySkipped = true;
                            break;
                        case RoImportStatus.FAILED:
                            Debug.LogError($"[{DisplayName}] Failed to copy {targetPath}");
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

        protected virtual void OnFileCopied(string targetPath) { }

        public virtual void PostProcess(RoImportContext context, IReadOnlyList<RoImportEntry> importPlan)
        {
            AssetDatabase.Refresh();
        }

        public virtual void Import(RoImportContext context)
        {
            Success = 0;
            Skipped = 0;
            Failed = 0;

            var importPlan = PreProcess(context);
            Process(context, importPlan);
            PostProcess(context, importPlan);

            Finished = true;
            Debug.Log($"[{DisplayName}] {Success} Success, {Skipped} Skipped, {Failed} Failed");
        }
    }

    public abstract class RoImport<TConfig, TCatalog> : RoImport
        where TConfig : RoImportConfig, new()
        where TCatalog : RoCatalogList
    {
        protected static TConfig Config = new();

        protected IReadOnlyList<RoDataFolderEntry> DataFiles;
        protected TCatalog Catalog;


        protected abstract string[] GetProfileResources(RoImportProfile profile);


        public RoImport() : base(
            Config.DisplayName,
            Config.CatalogPath,
            Config.BasePaths,
            Config.TargetPath,
            Config.AllowedExtensions
        )
        { }

        public void RefreshData(string dataPath, string catalogPath)
        {
            DataFiles = ReadDataFolder(dataPath, BasePaths);
            Catalog = ReadCatalog(catalogPath);
        }

        public override void RefreshCatalog(string catalogPath)
        {
            var path = Path.Combine(catalogPath, Config.CatalogPath);
            Catalog = ReadCatalog(path);
        }

        protected virtual IReadOnlyList<RoDataFolderEntry> ReadDataFolder(string dataPath, string[] subFolders)
        {
            var allFiles = new List<RoDataFolderEntry>();

            foreach (var folder in subFolders)
            {
                var resouceFolder = Path.Combine(dataPath, folder);

                if (!Directory.Exists(resouceFolder))
                {
                    Debug.LogWarning($"[{DisplayName}] The folder '{resouceFolder}' does not exist.");
                    continue;
                }

                var files = Directory.GetFiles(resouceFolder, "*", SearchOption.AllDirectories)
                    .Where(file => AllowedExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                    .ToArray();

                foreach (var file in files)
                {
                    allFiles.Add(new RoDataFolderEntry
                    {
                        path = file,
                        filename = Path.GetFileNameWithoutExtension(file)
                            .Normalize(NormalizationForm.FormC)
                    });
                }
            }

            Debug.Log($"[{DisplayName}] Found {allFiles.Count} data files.");
            return allFiles;
        }

        protected virtual TCatalog ReadCatalog(string catalogPath)
        {
            if (!File.Exists(catalogPath))
            {
                Debug.LogWarning($"[{DisplayName}] The server catalog is missing: {catalogPath}");
                return default;
            }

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

            Debug.Log($"[{DisplayName}] Loaded catalog with {Count} entries.");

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
            var dataFiles = ReadDataFolder(sourceFolder, BasePaths); //FIXME is here the best place?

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
                        .Select(file => GetTargetPath(sourceFolder, TargetPath, file.path, catalogEntry))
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
            return Catalog?.AllEntries?.Count(entry => selectedIds.Contains(entry.id)) ?? 0;
        }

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
    }

    #region Structures
    public enum RoImportStatus
    {
        SUCCESS,
        SKIPPED,
        PARTIAL,
        FAILED,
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
    #endregion
}
