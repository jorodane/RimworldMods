using System.Collections.Generic;
using Verse;

namespace RoofsOnRoofs
{
    // Keep the rise on the roof footprint even if no decorative thing is
    // installed at the stair landing. Default cells only need a runtime entry.
    public partial class MapComponent_RoofVisibility
    {
        internal Dictionary<IntVec3, int> storeyHeights = new Dictionary<IntVec3, int>();

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode != LoadSaveMode.Saving && Scribe.mode != LoadSaveMode.LoadingVars) return;
            Dictionary<IntVec3, int> saved = null;
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                foreach (var pair in storeyHeights)
                {
                    if (pair.Value == Extension_UpperRoof.DefaultHeight) continue;
                    saved ??= new Dictionary<IntVec3, int>();
                    saved.Add(pair.Key, pair.Value);
                }
                if (saved == null) return;
            }
            Scribe_Collections.Look(ref saved, "BamRDS_AASB2_roofHeights", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
                storeyHeights = saved ?? new Dictionary<IntVec3, int>();
        }
    }
}
