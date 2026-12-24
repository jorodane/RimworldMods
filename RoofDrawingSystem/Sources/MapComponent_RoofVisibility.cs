using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using RoofRenderLevel = RoofsOnRoofs.RoofsOnRoofsGameComponent.RoofRenderLevel;

namespace RoofsOnRoofs
{
    public partial class MapComponent_RoofVisibility : MapComponent
    {
        private readonly Dictionary<IntVec3, HashSet<Building_Roof>> roofSections = new();
        private readonly HashSet<IntVec3> dirtySections = new();
        private readonly List<HashSet<IntVec3>> regionSections = new();
        private HashSet<int> hiddenRegions = new();
        private HashSet<int> nextHiddenRegions = new();
        private readonly List<Thing> selectedThings = new();
        private readonly List<(Thing Thing, IntVec3 Cell)> trackedThings = new();
        private CellRect? placementFootprint;
        private int[] regionByCell;
        private bool roofLayoutChanged;
        private bool trackingPawns;
        private bool trackingThings;
        private MapEvents fogEvents;

        internal Dictionary<IntVec3, HashSet<Building_Roof>>.ValueCollection RoofSections => roofSections.Values;
        internal List<Thing> SelectedThings => selectedThings;
        internal CellRect? PlacementRect => placementFootprint;

        internal RoofRenderLevel RenderLevel { get; private set; }

        public MapComponent_RoofVisibility(Map map) : base(map)
        {
            RenderLevel = RoofsOnRoofsGameComponent.RenderLevel;
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            SetRenderLevel(RoofsOnRoofsGameComponent.RenderLevel);
            BindFogEvents(map.events);
        }

        internal void BindFogEvents(MapEvents events)
        {
            if (fogEvents == events) return;
            if (fogEvents != null) fogEvents.MapFogged -= OnMapFogged;
            fogEvents = events;
            if (fogEvents != null) fogEvents.MapFogged += OnMapFogged;
        }

        public override void MapRemoved()
        {
            BindFogEvents(null);
            if (UpperRoofVisibility.Current?.Visibility == this) UpperRoofVisibility.ClearCurrentMap();
            base.MapRemoved();
        }

        internal IntVec3 RegisterRoof(Building_Roof roof)
        {
            IntVec3 section = SectionOrigin(roof.Position);
            if (!roofSections.TryGetValue(section, out var roofs))
            {
                roofs = new HashSet<Building_Roof>();
                roofSections.Add(section, roofs);
            }
            if (roofs.Add(roof)) NotifyRoofLayoutChanged();
            return section;
        }

        internal void UnregisterRoof(IntVec3 section, Building_Roof roof)
        {
            if (!roofSections.TryGetValue(section, out var roofs)) return;

            if (roofs.Remove(roof)) NotifyRoofLayoutChanged();
            if (roofs.Count == 0)
                roofSections.Remove(section);
        }

        internal HashSet<Building_Roof> RoofsInSection(IntVec3 section) =>
            roofSections.TryGetValue(section, out var roofs) ? roofs : null;

        internal void SetRenderLevel(RoofRenderLevel level)
        {
            if (level == RenderLevel) return;
            RenderLevel = level;
            foreach (IntVec3 section in roofSections.Keys)
                DirtySection(section);
        }

        private void NotifyRoofLayoutChanged()
        {
            if (this.TryGetUpperRoof(out var asUpperRoof)) asUpperRoof.RequestRefresh();
        }

        internal void InvalidateRoofLayout()
        {
            NotifyRoofLayoutChanged();
            // A new roof can appear over a stationary selection or preview.
            if (regionSections.Count > 0 || trackedThings.Count > 0 || placementFootprint.HasValue)
                roofLayoutChanged = true;
        }

        internal bool IsRoofHidden(IntVec3 cell) =>
            hiddenRegions.Count > 0
            && cell.InBounds(map)
            && hiddenRegions.Contains(regionByCell[map.cellIndices.CellToIndex(cell)]);

        internal void UpdateSelection(IReadOnlyList<object> selected, bool trackPawns, bool trackThings,
                                      CellRect? footprint = null, Thing preview = null)
        {
            if (roofSections.Count == 0 || (selected == null && !footprint.HasValue))
            {
                ClearSelection();
                return;
            }

            selectedThings.Clear();
            if (selected != null && (trackPawns || trackThings))
                for (int i = 0; i < selected.Count; i++)
                    if (selected[i] is Thing thing && thing != preview &&
                        (trackThings || thing is Pawn) && thing.Spawned && thing.Map == map)
                        selectedThings.Add(thing);

            bool positionsChanged = SelectionChanged(trackPawns, trackThings);
            if (positionsChanged)
            {
                trackedThings.Clear();
                foreach (Thing thing in selectedThings)
                    trackedThings.Add((thing, thing.Position));

                trackingPawns = trackPawns;
                trackingThings = trackThings;
            }
            else if (trackPawns)
            {
                for (int i = 0; i < trackedThings.Count; i++)
                {
                    var (thing, cell) = trackedThings[i];
                    if (thing is Pawn && thing.Position != cell)
                    {
                        trackedThings[i] = (thing, thing.Position);
                        positionsChanged = true;
                    }
                }
            }

            if (!positionsChanged && !roofLayoutChanged && Nullable.Equals(placementFootprint, footprint)) return;

            placementFootprint = footprint;
            if (roofLayoutChanged)
                ResetRegions();

            nextHiddenRegions.Clear();
            foreach (var (_, cell) in trackedThings)
                AddHiddenRegionAt(cell);

            if (footprint is CellRect rect)
                foreach (IntVec3 cell in rect)
                    AddHiddenRegionAt(cell);

            foreach (int region in hiddenRegions)
                if (!nextHiddenRegions.Contains(region))
                    QueueRegionSections(region);

            foreach (int region in nextHiddenRegions)
                if (!hiddenRegions.Contains(region))
                    QueueRegionSections(region);

            (hiddenRegions, nextHiddenRegions) = (nextHiddenRegions, hiddenRegions);
            FlushDirtySections();
        }

        internal void ClearSelection()
        {
            selectedThings.Clear();
            trackedThings.Clear();
            placementFootprint = null;

            if (hiddenRegions.Count == 0) return;
            if (RenderLevel == RoofRenderLevel.Need)
                foreach (int region in hiddenRegions)
                    QueueRegionSections(region);

            hiddenRegions.Clear();
            FlushDirtySections();
        }

        private bool SelectionChanged(bool trackPawns, bool trackThings)
        {
            if (trackingPawns != trackPawns || trackingThings != trackThings || selectedThings.Count != trackedThings.Count)
                return true;

            for (int i = 0; i < selectedThings.Count; i++)
                if (!ReferenceEquals(selectedThings[i], trackedThings[i].Thing))
                    return true;

            return false;
        }

        private void AddHiddenRegionAt(IntVec3 cell)
        {
            int region = RegionAt(cell);
            if (region != 0)
                nextHiddenRegions.Add(region);
        }

        private int RegionAt(IntVec3 cell)
        {
            if (!cell.InBounds(map)) return 0;

            int index = map.cellIndices.CellToIndex(cell);
            int cached = regionByCell?[index] ?? 0;
            if (cached != 0 || !map.roofGrid.Roofed(cell))
                return cached;

            regionByCell ??= new int[map.cellIndices.NumGridCells];
            var sections = new HashSet<IntVec3>();
            regionSections.Add(sections);
            int region = regionSections.Count;
            map.floodFiller.FloodFill(
                cell,
                candidate => candidate.InBounds(map) && map.roofGrid.Roofed(candidate),
                candidate =>
                {
                    regionByCell[map.cellIndices.CellToIndex(candidate)] = region;
                    sections.Add(SectionOrigin(candidate));
                },
                int.MaxValue);
            return region;
        }

        private void ResetRegions()
        {
            foreach (int region in hiddenRegions)
                QueueRegionSections(region);

            hiddenRegions.Clear();
            regionSections.Clear();
            if (regionByCell != null)
                Array.Clear(regionByCell, 0, regionByCell.Length);
            roofLayoutChanged = false;
        }

        private void QueueRegionSections(int region)
        {
            foreach (IntVec3 section in regionSections[region - 1])
                if (roofSections.ContainsKey(section))
                    dirtySections.Add(section);
        }

        private void FlushDirtySections()
        {
            foreach (IntVec3 section in dirtySections)
                DirtySection(section);
            dirtySections.Clear();
        }

        private void DirtySection(IntVec3 section)
        {
            if (map?.Disposed == false)
                map.mapDrawer?.MapMeshDirty(section, MapMeshFlagDefOf.Things, false, false);
        }

        private void OnMapFogged()
        {
            foreach (IntVec3 section in roofSections.Keys)
                DirtySection(section);
        }

        private static IntVec3 SectionOrigin(IntVec3 cell)
        {
            int size = Section.Size;
            return new IntVec3(cell.x / size * size, 0, cell.z / size * size);
        }
    }
}
