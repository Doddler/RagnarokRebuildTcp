using System;
using System.Collections.Generic;
using System.Linq;

namespace Assets.Scripts.ImportUtility
{
    public class IconImport : RoImport<IconList>
    {
        public IconImport(string displayName, string catalogPath, string[] basePaths, string targetPath, string[] allowedExtensions)
            : base(
                displayName,
                catalogPath,
                basePaths,
                targetPath,
                allowedExtensions)
        {
        }

        protected override string[] GetProfileResources(RoImportProfile profile)
        {
            return profile?.resources?.icons ?? Array.Empty<string>();
        }
    }

    #region Icon Structures
    [Serializable]
    public sealed class IconEntry : RoCatalogEntry { }

    [Serializable]
    public sealed class IconList : RoCatalogList
    {
        public IconEntry[] skills;
        public IconEntry[] items;
        public override IReadOnlyList<RoCatalogEntry> AllEntries =>
            (skills ?? Array.Empty<IconEntry>())
                .Concat(items ?? Array.Empty<IconEntry>())
                .Cast<RoCatalogEntry>()
                .ToArray();
    }
    #endregion
}
