using System;
using System.Collections.Generic;
using System.Linq;

namespace Assets.Scripts.ImportUtility
{
    public class EffectImport : RoImport<EffectConfig, EffectList>
    {
        protected override string[] GetProfileResources(RoImportProfile profile)
        {
            return profile?.resources?.sprites ?? Array.Empty<string>();
        }
    }

    #region Effect Structures
    [Serializable]
    public sealed class EffectEntry : RoCatalogEntry { }

    [Serializable]
    public sealed class EffectList : RoCatalogList
    {
        public EffectEntry[] effects;
        public override IReadOnlyList<RoCatalogEntry> AllEntries =>
            (effects ?? Array.Empty<EffectEntry>())
                .Cast<RoCatalogEntry>()
                .ToArray();
    }
    #endregion
}
