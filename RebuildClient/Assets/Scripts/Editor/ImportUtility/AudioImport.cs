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
    public sealed class AudioListing : RoCatalogList
    {
        public AudioEntry[] effects;
        public override IReadOnlyList<RoCatalogEntry> AllEntries =>
            (effects ?? Array.Empty<AudioEntry>())
                .Cast<RoCatalogEntry>()
                .ToArray();
    }

    public class AudioImport : RoImport<AudioListing>
    {
        protected override string CATALOG_PATH => "Assets/StreamingAssets/ClientConfigGenerated/V2/audios.json";
        protected override string TARGET_PATH => "Assets/Imported/Sounds";
        protected override string[] AllowedExtensions => new[] { ".wav", ".ogg" };

        public AudioImport()
        {
            Id = "audio";
            DisplayName = "Audio";

            Catalog = ReadCatalog(CATALOG_PATH);
        }

        protected override string[] GetProfileResources(RoImportProfile profile)
        {
            return profile?.resources?.audios ?? Array.Empty<string>();
        }
    }
}
