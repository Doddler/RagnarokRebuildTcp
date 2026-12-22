using System;
using System.Collections.Generic;
using System.Linq;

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

    public class AudioImport : RoImport<AudioConfig, AudioListing>
    {
        protected override string[] GetProfileResources(RoImportProfile profile)
        {
            return profile?.resources?.audios ?? Array.Empty<string>();
        }
    }
}
