using RimWorld;
using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace RoofsOnRoofs
{
    public class UpperRoofVisibility
    {
        public class RoofCell
        {
            public IntVec3 originCell;
            public readonly List<Building_Roof> roofs = new List<Building_Roof>();
        }

        public class RoofFloor
        {
            internal UpperRoofVisibility owner;
            internal RoofGroup group = new RoofGroup();
            internal readonly List<IntVec3> footprint = new List<IntVec3>();
            internal readonly List<RoofCell> cells = new List<RoofCell>();
            internal int rise;
            public int level;
            public int Height { get; private set; } = Extension_UpperRoof.DefaultHeight;

            internal void StoreHeight(int height, Dictionary<IntVec3, int> saved)
            {
                Height = height;
                foreach (var cell in footprint) saved[cell] = height;
                foreach (var currentCell in cells)
                    foreach (var roof in currentCell.roofs)
                        if (roof.Spawned)
                            roof.SetRoofHeight(height == Extension_UpperRoof.DefaultHeight ? Extension_UpperRoof.Unset : height);
            }

            public void SetRoofHeight(int height)
            {
                if (owner != Current || height < 0 || height > Extension_UpperRoof.MaxHeight || height == Height) return;
                StoreHeight(height, owner.Visibility.storeyHeights);
                owner.RequestRefresh();
            }
        }

        internal class RoofGroup
        {
            public readonly List<RoofFloor> floors = new List<RoofFloor>();
            public readonly HashSet<IntVec3> occupiedCells = new HashSet<IntVec3>();
            public readonly HashSet<IntVec3> sections = new HashSet<IntVec3>();
            public bool isHidden;

            public void Connect(RoofGroup other)
            {
                if (other == this) return;
                if (other.floors.Count > floors.Count)
                {
                    other.Connect(this);
                    return;
                }
                foreach (var floor in other.floors)
                {
                    floor.group = this;
                    floors.Add(floor);
                }
                occupiedCells.UnionWith(other.occupiedCells);
                other.floors.Clear();
                other.occupiedCells.Clear();
            }
        }

        internal class RoofLayer
        {
            public RoofGroup group;
            public IntVec3 offset;
            public int levelsUp;
            public List<Building_Roof> windows;
            public readonly List<RoofCell> cells = new List<RoofCell>();

            // Two native altitude slots per storey keep each facade in front
            // of the previous roof and all three upper floors below lighting.
            public Vector3 Translation => new Vector3(offset.x, levelsUp * 2f *
                (AltitudeLayer.PawnState.AltitudeFor() - AltitudeLayer.PawnUnused.AltitudeFor()), offset.z);
        }

        internal WindowInterior Windows { get; private set; }
        public static UpperRoofVisibility Current { get; private set; }
        public readonly MapComponent_RoofVisibility Visibility;
        internal readonly MapEvents Events;
        public Map Map => Visibility.map;
        public readonly int currentLevel;

        readonly int floorCount;
        readonly CellRect currentRect;
        readonly Dictionary<int, CellRect> floorRects = new Dictionary<int, CellRect>();
        readonly Dictionary<IntVec3, RoofCell> roofCells = new Dictionary<IntVec3, RoofCell>();
        readonly Dictionary<IntVec3, RoofFloor> floorByCell = new Dictionary<IntVec3, RoofFloor>();
        readonly List<RoofFloor> floors = new List<RoofFloor>();
        readonly Dictionary<IntVec3, List<RoofLayer>> layersBySection = new Dictionary<IntVec3, List<RoofLayer>>();
        readonly int surface;
        readonly Dictionary<IntVec3, List<RoofGroup>> groupsByCell = new Dictionary<IntVec3, List<RoofGroup>>();
        readonly Dictionary<IntVec3, IntVec3> sectionByRoof = new Dictionary<IntVec3, IntVec3>();
        readonly HashSet<IntVec3> addedCells = new HashSet<IntVec3>();
        readonly HashSet<IntVec3> dirtySections = new HashSet<IntVec3>();
        HashSet<RoofGroup> hiddenRoofs = new HashSet<RoofGroup>();
        HashSet<RoofGroup> nextHiddenRoofs = new HashSet<RoofGroup>();
        bool isDirty = true;
        bool showRoof;
        Thing previewStair;
        int previewFrame;

        internal void PreviewHeight(Thing stair)
        {
            if (this != Current || !stair.Spawned || stair.Map != Map) return;
            previewStair = stair;
            previewFrame = UnityEngine.Time.frameCount;
        }

        // The gizmo is painted after GameComponentUpdate, even while paused.
        // Only suppress this staircase as a selection for the following update.
        internal Thing HeightPreview()
        {
            if (previewStair == null) return null;
            // Selection is evaluated before the regular upper-floor update.
            try
            {
                if (unchecked((uint)(UnityEngine.Time.frameCount - previewFrame)) > 1 ||
                    !previewStair.Spawned || previewStair.Map != Map || Events != Map.events ||
                    RoofsOnRoofs_AASB2.GetCurrentFloor(Map) != currentLevel)
                    previewStair = null;
                return previewStair;
            }
            catch (Exception error)
            {
                Visibility.ResetUpperRoofs(error);
                return null;
            }
        }

        UpperRoofVisibility(Map map, int level, int count, CellRect rect)
        {
            Visibility = map.GetComponent<MapComponent_RoofVisibility>() ?? throw new InvalidOperationException("Missing roof visibility component.");
            currentLevel = level;
            surface = RoofsOnRoofs_AASB2.GetSurfaceFloor(map);
            floorCount = count;
            currentRect = rect;
            // The previous map may have released or replaced its events by
            // the time the first update of a loaded game retires this view.
            Events = map.events;
            Events.CellFogChanged += OnCellFogChanged;
            Events.MapFogged += RequestRedraw;
            Events.RoofChanged += OnRoofLayoutChanged;
        }

        void ReleaseWindows()
        {
            var windows = Windows;
            Windows = null;
            try { windows?.Dispose(); }
            catch (Exception error)
            {
                // A stale graphics resource must not abort the next map's setup.
                Log.WarningOnce("[RDS+AASB2] Could not release window resources. " + error, 334821);
            }
        }

        public static void ClearCurrentMap()
        {
            UpperRoofVisibility origin = Current;
            if (origin == null) return;
            Current = null;

            origin.Events.CellFogChanged -= origin.OnCellFogChanged;
            origin.Events.MapFogged -= origin.RequestRedraw;
            origin.Events.RoofChanged -= origin.OnRoofLayoutChanged;
            origin.ReleaseWindows();
            if (origin.showRoof && origin.Map?.Disposed == false && origin.Map.events != null)
            {
                origin.RequestRedraw();
                origin.Redraw();
            }
        }

        public static void UpdateCurrentMap(Map currentMap)
        {
            if (currentMap == null || currentMap.Disposed || currentMap.events == null ||
                !RoofsOnRoofs_AASB2.HasFloors(currentMap))
            {
                ClearCurrentMap();
                return;
            }

            int level = RoofsOnRoofs_AASB2.GetCurrentFloor(currentMap);
            int count = RoofsOnRoofs_AASB2.GetFloorCount(currentMap);
            if (count < 2 || level < 0 || level >= count || level < RoofsOnRoofs_AASB2.GetSurfaceFloor(currentMap))
            {
                ClearCurrentMap();
                return;
            }

            CellRect rect = RoofsOnRoofs_AASB2.GetFloorRect(currentMap, level);
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                ClearCurrentMap();
                return;
            }

            if (Current == null || Current.Map != currentMap || Current.Events != currentMap.events ||
                Current.currentLevel != level ||
                Current.floorCount != count || !Current.currentRect.Equals(rect))
            {
                ClearCurrentMap();
                Current = new UpperRoofVisibility(currentMap, level, count, rect);
            }
            Current.UpdateRoofVisibility(RoofsOnRoofsGameComponent.RenderLevel == RoofsOnRoofsGameComponent.RoofRenderLevel.Need);
        }

        public void RequestRefresh() => isDirty = true;
        void RequestRedraw() => dirtySections.UnionWith(layersBySection.Keys);
        void OnRoofLayoutChanged(IntVec3 cell)
        {
            if (Map.roofGrid.Roofed(cell)) addedCells.Add(cell);
            else
            {
                addedCells.Remove(cell);
                Visibility.storeyHeights.Remove(cell);
            }
            RequestRefresh();
        }
        void OnCellFogChanged(IntVec3 cell, bool fogged) => OnRoofChanged(cell);

        public void OnRoofChanged(IntVec3 cell)
        {
            if (sectionByRoof.TryGetValue(cell, out IntVec3 section)) dirtySections.Add(section);
        }

        void Redraw()
        {
            if (!Map.Disposed && Map.mapDrawer != null)
                foreach (IntVec3 currentSection in dirtySections)
                    Map.mapDrawer.MapMeshDirty(currentSection, MapMeshFlagDefOf.Things, false, false);
            dirtySections.Clear();
        }

        void UpdateRoofVisibility(bool wantShowRoof)
        {
            if (showRoof != wantShowRoof)
            {
                showRoof = wantShowRoof;
                RequestRedraw();
            }
            // A merge must persist even when the roof overlay is off.
            if (isDirty) RefreshRoof();
            if (showRoof && layersBySection.Count > 0) UpdateHiddenRoofs();
            Redraw();
        }

        CellRect GetFloorRect(int level)
        {
            if (!floorRects.TryGetValue(level, out var rect))
            {
                rect = RoofsOnRoofs_AASB2.GetFloorRect(Map, level);
                floorRects.Add(level, rect);
            }
            return rect;
        }

        bool IsInFloor(IntVec3 cell, int level)
            => GetFloorRect(level).Contains(cell) && cell.InBounds(Map) &&
                !RoofsOnRoofs_AASB2.InGutter(Map, cell) && RoofsOnRoofs_AASB2.GetFloor(Map, cell) == level;

        public RoofFloor GetRoofFloor(IntVec3 cell) => GetRoofFloor(cell, currentLevel);

        internal RoofFloor GetRoofFloor(IntVec3 cell, int level)
        {
            if (level < surface || level >= floorCount || !IsInFloor(cell, level) || cell.Fogged(Map)) return null;
            if (isDirty) RefreshRoof();
            if (floorByCell.TryGetValue(cell, out var floor)) return floor;
            if (!Map.roofGrid.Roofed(cell)) return null;
            // This roof is still bare and has no decorated storey above it.
            return ReadFloor(cell, level, Visibility.storeyHeights);
        }

        void RefreshRoof()
        {
            RequestRedraw();
            floorRects.Clear();
            floorRects.Add(currentLevel, currentRect);
            roofCells.Clear();
            floorByCell.Clear();
            floors.Clear();
            groupsByCell.Clear();
            layersBySection.Clear();
            sectionByRoof.Clear();
            Windows?.BeginLayout();
            hiddenRoofs.Clear();
            nextHiddenRoofs.Clear();

            foreach (var section in Visibility.RoofSections)
                foreach (var roof in section)
                {
                    if (!roof.Spawned || roof.Map != Map) continue;
                    IntVec3 cell = roof.Position;
                    if (!cell.InBounds(Map)) continue;
                    int level = RoofsOnRoofs_AASB2.GetFloor(Map, cell);
                    if (level < surface || level >= floorCount || !IsInFloor(cell, level)) continue;
                    if (!roofCells.TryGetValue(cell, out RoofCell tile))
                        roofCells.Add(cell, tile = new RoofCell { originCell = cell });
                    tile.roofs.Add(roof);
                }

            var heights = new Dictionary<IntVec3, int>();
            foreach (var cell in roofCells.Keys)
                if (!floorByCell.ContainsKey(cell))
                    ReadFloor(cell, RoofsOnRoofs_AASB2.GetFloor(Map, cell), heights);
            foreach (var cell in Visibility.storeyHeights.Keys)
            {
                if (floorByCell.ContainsKey(cell) || !cell.InBounds(Map) || !Map.roofGrid.Roofed(cell)) continue;
                int level = RoofsOnRoofs_AASB2.GetFloor(Map, cell);
                if (level >= surface && level < floorCount && IsInFloor(cell, level)) ReadFloor(cell, level, heights);
            }

            // Discover undecorated supports without scanning the entire map.
            // New supports are themselves checked for another floor beneath.
            for (int i = 0; i < floors.Count; i++)
            {
                var floor = floors[i];
                CellRect source = GetFloorRect(floor.level);
                for (int level = floor.level - 1; level >= surface; level--)
                {
                    IntVec3 shift = source.GetUpperRoofOffset(GetFloorRect(level), 0);
                    foreach (var origin in floor.footprint)
                    {
                        IntVec3 cell = origin + shift;
                        if (floorByCell.ContainsKey(cell) || !IsInFloor(cell, level) || !Map.roofGrid.Roofed(cell)) continue;
                        ReadFloor(cell, level, heights);
                    }
                }
            }
            addedCells.Clear();
            Visibility.storeyHeights = heights;
            ConnectFloors();
            if (Windows?.Empty == true) ReleaseWindows();
            RequestRedraw();
            isDirty = false;
        }

        RoofFloor ReadFloor(IntVec3 origin, int level, Dictionary<IntVec3, int> heights)
        {
            var floor = new RoofFloor { owner = this, level = level };
            floor.group.floors.Add(floor);
            floors.Add(floor);
            floorByCell.Add(origin, floor);
            floor.footprint.Add(origin);
            int highest = Extension_UpperRoof.Unset;
            bool hasAddition = false;
            bool hasUntrackedRoof = false;
            for (int i = 0; i < floor.footprint.Count; i++)
            {
                IntVec3 cell = floor.footprint[i];
                if (Visibility.storeyHeights.TryGetValue(cell, out int saved) &&
                    saved >= 0 && saved <= Extension_UpperRoof.MaxHeight)
                    highest = Math.Max(highest, saved);
                else if (addedCells.Contains(cell)) hasAddition = true;
                else if (!roofCells.ContainsKey(cell)) hasUntrackedRoof = true;

                if (roofCells.TryGetValue(cell, out var tile))
                {
                    floor.cells.Add(tile);
                    // Import old per-thing heights from earlier releases.
                    foreach (var roof in tile.roofs) highest = Math.Max(highest, roof.GetRoofHeight());
                }
                TryAdd(new IntVec3(cell.x - 1, 0, cell.z));
                TryAdd(new IntVec3(cell.x + 1, 0, cell.z));
                TryAdd(new IntVec3(cell.x, 0, cell.z - 1));
                TryAdd(new IntVec3(cell.x, 0, cell.z + 1));
            }
            // A bare roof discovered beyond the new bridge was already there
            // at default height. The freshly laid bridge has no height of its own.
            if (hasAddition && hasUntrackedRoof)
                highest = Math.Max(highest, Extension_UpperRoof.DefaultHeight);
            floor.StoreHeight(highest < 0 ? Extension_UpperRoof.DefaultHeight : highest, heights);
            return floor;

            void TryAdd(IntVec3 cell)
            {
                if (floorByCell.ContainsKey(cell) || !IsInFloor(cell, level) ||
                    (!roofCells.ContainsKey(cell) && !Map.roofGrid.Roofed(cell))) return;
                floorByCell.Add(cell, floor);
                floor.footprint.Add(cell);
            }
        }

        void ConnectFloors()
        {
            var below = new Dictionary<IntVec3, RoofFloor>();
            floors.Sort((a, b) => a.level.CompareTo(b.level));
            foreach (var floor in floors)
            {
                if (floor.level < currentLevel) continue;
                IntVec3 shift = GetFloorRect(floor.level).GetUpperRoofOffset(currentRect, 0);
                int rise = -1;
                foreach (var cell in floor.footprint)
                {
                    IntVec3 column = cell + shift;
                    if (below.TryGetValue(column, out var support))
                    {
                        int missing = floor.level - support.level - 1;
                        rise = Math.Max(rise, support.rise + support.Height + missing * Extension_UpperRoof.DefaultHeight);
                        floor.group.Connect(support.group);
                    }
                    below[column] = floor;
                    floor.group.occupiedCells.Add(column);
                }
                // One displacement for the entire connected floor, independent
                // of where the north edge lies or how many notches it has.
                floor.rise = rise < 0 ? (floor.level - currentLevel) * Extension_UpperRoof.DefaultHeight : rise;
            }

            foreach (var floor in floors)
            {
                if (floor.level < currentLevel || floor.group.floors[0] != floor) continue;
                var group = floor.group;
                if (!group.floors.Exists(f => f.level > currentLevel && f.cells.Count > 0)) continue;
                foreach (var member in group.floors) AddLayer(member);
                foreach (var cell in group.occupiedCells)
                {
                    if (!groupsByCell.TryGetValue(cell, out var groups))
                        groupsByCell.Add(cell, groups = new List<RoofGroup>());
                    groups.Add(group);
                }
                group.occupiedCells.Clear();
            }
        }

        void AddLayer(RoofFloor floor)
        {
            IntVec3 shift = GetFloorRect(floor.level).GetUpperRoofOffset(currentRect, floor.rise);
            var inSection = new Dictionary<IntVec3, RoofLayer>();
            foreach (var cell in floor.cells)
            {
                IntVec3 target = cell.originCell + shift;
                if (!IsInFloor(target, currentLevel)) continue;
                var section = target.GetRoofSection();
                floor.group.sections.Add(section);
                floor.group.occupiedCells.Add(target);
                sectionByRoof[cell.originCell] = section;
                if (!layersBySection.TryGetValue(section, out var layers))
                    layersBySection.Add(section, layers = new List<RoofLayer>());
                if (floor.level == currentLevel) continue;
                if (!inSection.TryGetValue(section, out var layer))
                {
                    layer = new RoofLayer { group = floor.group, offset = shift, levelsUp = floor.level - currentLevel };
                    inSection.Add(section, layer);
                    layers.Add(layer);
                }
                layer.cells.Add(cell);
                foreach (var roof in cell.roofs)
                {
                    if (!roof.def.HasModExtension<RoofWindow>()) continue;
                    (layer.windows ??= new List<Building_Roof>()).Add(roof);
                    (Windows ??= new WindowInterior(this)).Register(cell.originCell);
                    break;
                }
            }
        }

        void HideRoofAt(IntVec3 cell)
        {
            if (currentRect.Contains(cell) && groupsByCell.TryGetValue(cell, out List<RoofGroup> groups))
                nextHiddenRoofs.UnionWith(groups);
        }

        void UpdateHiddenRoofs()
        {
            foreach (Thing currentThing in Visibility.SelectedThings)
                if (currentThing.Spawned && currentThing.Map == Map) HideRoofAt(currentThing.Position);

            if (Visibility.PlacementRect is CellRect rect)
                foreach (IntVec3 currentCell in rect) HideRoofAt(currentCell);

            foreach (RoofGroup currentGroup in hiddenRoofs)
            {
                if (nextHiddenRoofs.Contains(currentGroup)) continue;
                currentGroup.isHidden = false;
                dirtySections.UnionWith(currentGroup.sections);
            }
            foreach (RoofGroup currentGroup in nextHiddenRoofs)
            {
                if (hiddenRoofs.Contains(currentGroup)) continue;
                currentGroup.isHidden = true;
                dirtySections.UnionWith(currentGroup.sections);
            }

            HashSet<RoofGroup> temp = hiddenRoofs;
            hiddenRoofs = nextHiddenRoofs;
            nextHiddenRoofs = temp;
            nextHiddenRoofs.Clear();
        }

        internal bool IsCutAway(IntVec3 cell)
            => floorByCell.TryGetValue(cell, out var floor) && floor.group.isHidden;

        internal bool TryGetLayers(IntVec3 section, out List<RoofLayer> layers)
        {
            layers = null;
            return showRoof && layersBySection.TryGetValue(section, out layers);
        }
    }
}
