using System;
using System.Collections.Generic;
using System.Linq;

namespace Assets.Scripts.ImportUtility
{
    public class MapImport : RoImport<MapConfig, MapList>
    {
        protected override string[] GetProfileResources(RoImportProfile profile)
        {
            return profile?.resources?.sprites ?? Array.Empty<string>();
        }
    }

    #region Map Structures
    [Serializable]
    public sealed class MapEntry : RoCatalogEntry { }

    [Serializable]
    public sealed class MapList : RoCatalogList
    {
        public MapEntry[] maps;
        public override IReadOnlyList<RoCatalogEntry> AllEntries =>
            (maps ?? Array.Empty<MapEntry>())
                .Cast<RoCatalogEntry>()
                .ToArray();
    }
    #endregion
}
