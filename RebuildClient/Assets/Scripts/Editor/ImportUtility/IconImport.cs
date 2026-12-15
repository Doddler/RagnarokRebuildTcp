using Assets.Scripts.ImportUtility;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Assets.Scripts.ImportUtility
{
    public class IconImport : RoImport<IconList>
    {
        protected override string CATALOG_PATH => "Assets/StreamingAssets/ClientConfigGenerated/V2/icons.json";
        protected override string TARGET_PATH => "Assets/Imported/Icons";
        protected override string[] AllowedExtensions => new[] { ".bmp" };

        public IconImport()
        {
            Id = "icon";
            DisplayName = "Icon";

            Catalog = ReadCatalog(CATALOG_PATH);
        }

        protected override string[] GetProfileResources(RoImportProfile profile)
        {
            return profile?.resources?.icons ?? Array.Empty<string>();
        }
    }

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
}