using System;
using System.Collections.Generic;
using System.Linq;

namespace Assets.Scripts.ImportUtility
{
    public class SpriteImport : RoImport<SpriteConfig, SpriteList>
    {
        protected override string[] GetProfileResources(RoImportProfile profile)
        {
            return profile?.resources?.sprites ?? Array.Empty<string>();
        }
    }

    #region Sprite Structures
    [Serializable]
    public sealed class SpriteEntry : RoCatalogEntry { }

    [Serializable]
    public sealed class SpriteList : RoCatalogList
    {
        public SpriteEntry[] monsters;
        public override IReadOnlyList<RoCatalogEntry> AllEntries =>
            (monsters ?? Array.Empty<SpriteEntry>())
                .Cast<RoCatalogEntry>()
                .ToArray();
    }
    #endregion
}
