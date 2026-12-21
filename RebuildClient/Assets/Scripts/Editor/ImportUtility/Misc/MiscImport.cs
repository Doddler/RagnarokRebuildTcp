using System;
using System.Collections.Generic;
using System.Linq;

namespace Assets.Scripts.ImportUtility
{
    public class MiscImport : RoImport<MiscConfig, MiscList>
    {
        protected override string[] GetProfileResources(RoImportProfile profile)
        {
            return profile?.resources?.sprites ?? Array.Empty<string>();
        }
    }

    #region Misc Structures
    [Serializable]
    public sealed class MiscEntry : RoCatalogEntry { }

    [Serializable]
    public sealed class MiscList : RoCatalogList
    {
        public MiscEntry[] misc;
        public override IReadOnlyList<RoCatalogEntry> AllEntries =>
            (misc ?? Array.Empty<MiscEntry>())
                .Cast<RoCatalogEntry>()
                .ToArray();
    }
    #endregion
}
