using System;
using System.Collections.Generic;
using Unity.Properties;
using UnityEngine;

namespace Assets.Scripts.ImportUtility
{
    public enum RoImportStatus
    {
        SUCCESS,
        SKIPPED,
        PARTIAL,
        FAILED,
    }

    [Serializable]
    public sealed class RoImportContext
    {
        public string DataDirectory { get; }
        public RoImportProfile Profile { get; set; }
        [CreateProperty] public bool Force { get; set; }

        public RoImportContext(string dataDirectory, RoImportProfile profile, bool force)
        {
            DataDirectory = dataDirectory;
            Profile = profile;
            Force = force;
        }
    }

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
    }

    [Serializable]
    public class RoImportEntry
    {
        public string id;
        public string name;
        public string[] sources;
        public string[] targets;
    }

    public class RoImport
    {
        public string Id { get; protected set; }
        public string DisplayName { get; protected set; }
        public int Count { get; protected set; }

        public int Success { get; protected set; } = 0;
        public int Skipped { get; protected set; } = 0;
        public int Failed { get; protected set; } = 0;

        [CreateProperty] public bool Active { get; set; } = false;
        public bool Finished { get; protected set; } = false;

        public virtual int GetProfileResourceCount(RoImportProfile profile)
        {
            return profile?.IsFullImport == true ? Count : 0;
        }

        public virtual IReadOnlyList<RoDataFolderEntry> ReadDataFolder(string folderPath)
        {
            throw new NotImplementedException();
        }

        public virtual IReadOnlyList<RoCatalogEntry> ReadCatalog(string catalogPath)
        {
            throw new NotImplementedException();
        }

        public virtual void Import(RoImportContext context)
        {
            throw new NotImplementedException();
        }

        public virtual void PreProcess(RoImportContext context)
        {
            throw new NotImplementedException();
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
        public string Text => $"{profileCount} / {totalCount} ({(float)profileCount / totalCount * 100}%)";
    }
}
