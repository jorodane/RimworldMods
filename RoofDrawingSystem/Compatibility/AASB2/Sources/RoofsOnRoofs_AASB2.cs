using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using RoofsOnRoofs;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace RoofBands
{
    public static class Extension_UpperRoof
    {
        public const int AutoHeight = -1;
        public const int MaxHeight = 12;

        class RoofHeight
        {
            public int height;
        }

        static readonly ConditionalWeakTable<Building_Roof, RoofHeight> roofHeights = new ConditionalWeakTable<Building_Roof, RoofHeight>();

        public static bool IsWallSide(this Building_Roof target) => target.def.replaceTags?.Contains("WallSide") == true;
        public static int GetRoofHeight(this Building_Roof target) => roofHeights.TryGetValue(target, out RoofHeight result) ? result.height : AutoHeight;

        public static void SetRoofHeight(this Building_Roof target, int wantHeight)
        {
            if (wantHeight < 0 || wantHeight > MaxHeight) roofHeights.Remove(target);
            else roofHeights.GetOrCreateValue(target).height = wantHeight;
        }

        public static bool CanDrawUpperRoof(this Building_Roof target, Map map)
            => target.Spawned && target.Map == map && !target.Position.Fogged(map) && target.GetRoofVisible();

        public static IntVec3 GetUpperRoofOffset(this CellRect originFloor, CellRect currentFloor, int height)
            => new IntVec3(currentFloor.minX - originFloor.minX, 0, currentFloor.minZ - originFloor.minZ + height);

        public static IntVec3 GetRoofSection(this IntVec3 cell)
            => new IntVec3(cell.x / Section.Size * Section.Size, 0, cell.z / Section.Size * Section.Size);

        public static bool TryGetUpperRoof(this MapComponent_RoofVisibility target, out UpperRoofVisibility result)
        {
            UpperRoofVisibility current = UpperRoofVisibility.Current;
            result = current?.Visibility == target ? current : null;
            return result != null;
        }
    }

    [StaticConstructorOnStartup]
    static class RoofsOnRoofs_AASB2
    {
        public static bool IsActive { get; private set; }

        static RoofsOnRoofs_AASB2()
        {
            if (!ModsConfig.IsActive("astryl.asabovesobelow2") || !ModsConfig.IsActive("bammalting.roofdrawingsystem")) return;
            try
            {
                InitRoofVisibility();
                Patch_SectionLayer_RoofSurface_Regenerate_AASB2.Init();
                new Harmony("bammalting.roofdrawing.aasb2").PatchAll(typeof(RoofsOnRoofs_AASB2).Assembly);
                IsActive = true;
                Log.Message("[RDS+AASB2] Storey display enabled.");
            }
            catch (Exception error) { Disable(error); }
        }

        public static void Disable(Exception error)
        {
            IsActive = false;
            Log.Warning("[RDS+AASB2] Using the original roof display. " + error);
            UpperRoofVisibility.ClearCurrentMap();
        }

        // Resolve these once so changing a floor or selecting a pawn needs no reflection.
        public static Func<Map, bool> HasFloors;
        public static Func<Map, int> GetFloorCount;
        public static Func<Map, int> GetCurrentFloor;
        public static Func<Map, int> GetSurfaceFloor;
        public static Func<Map, IntVec3, int> GetFloor;
        public static Func<Map, IntVec3, bool> InGutter;
        public static Func<Map, int, CellRect> GetFloorRect;

        public static AccessTools.FieldRef<MapComponent_RoofVisibility, Dictionary<IntVec3, HashSet<Building_Roof>>> GetRoofSections;
        public static AccessTools.FieldRef<MapComponent_RoofVisibility, List<Thing>> GetSelectedThings;
        public static AccessTools.FieldRef<MapComponent_RoofVisibility, CellRect?> GetPlacementRect;
        public static Func<MapComponent_RoofVisibility, IntVec3, bool> IsRoofHidden;

        static T GetFloorMethod<T>(Type targetType, string name, params Type[] parameters) where T : Delegate
        {
            MethodInfo method = targetType?.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, parameters, null);
            if (method == null) throw new MissingMethodException(targetType?.FullName ?? "AASB2", name);
            return (T)method.CreateDelegate(typeof(T));
        }

        static void InitRoofVisibility()
        {
            Type bands = AccessTools.TypeByName("AsAboveSoBelow.ABBands");
            Type view = AccessTools.TypeByName("AsAboveSoBelow.ABBandView");
            HasFloors = GetFloorMethod<Func<Map, bool>>(bands, "Banded", typeof(Map));
            GetFloorCount = GetFloorMethod<Func<Map, int>>(bands, "BandCount", typeof(Map));
            GetCurrentFloor = GetFloorMethod<Func<Map, int>>(view, "CurrentBand", typeof(Map));
            GetSurfaceFloor = GetFloorMethod<Func<Map, int>>(bands, "SurfaceBand", typeof(Map));
            GetFloor = GetFloorMethod<Func<Map, IntVec3, int>>(bands, "BandOf", typeof(Map), typeof(IntVec3));
            InGutter = GetFloorMethod<Func<Map, IntVec3, bool>>(bands, "InGutter", typeof(Map), typeof(IntVec3));
            GetFloorRect = GetFloorMethod<Func<Map, int, CellRect>>(bands, "RectOfBand", typeof(Map), typeof(int));

            GetRoofSections = AccessTools.FieldRefAccess<MapComponent_RoofVisibility, Dictionary<IntVec3, HashSet<Building_Roof>>>("roofSections");
            GetSelectedThings = AccessTools.FieldRefAccess<MapComponent_RoofVisibility, List<Thing>>("selectedThings");
            GetPlacementRect = AccessTools.FieldRefAccess<MapComponent_RoofVisibility, CellRect?>("placementFootprint");
            IsRoofHidden = (Func<MapComponent_RoofVisibility, IntVec3, bool>)AccessTools.DeclaredMethod(typeof(MapComponent_RoofVisibility), "IsRoofHidden")
                .CreateDelegate(typeof(Func<MapComponent_RoofVisibility, IntVec3, bool>));
        }
    }

    [HarmonyPatch(typeof(Building_Roof), nameof(Building_Roof.ExposeData))]
    static class Patch_Building_Roof_ExposeData_AASB2
    {
        static void Postfix(Building_Roof __instance)
        {
            if (Scribe.mode != LoadSaveMode.LoadingVars && Scribe.mode != LoadSaveMode.Saving) return;
            int currentHeight = __instance.GetRoofHeight();
            if (Scribe.mode == LoadSaveMode.Saving && currentHeight == Extension_UpperRoof.AutoHeight) return;
            Scribe_Values.Look(ref currentHeight, "BamRDS_AASB2_storeyRise", Extension_UpperRoof.AutoHeight);
            if (Scribe.mode == LoadSaveMode.LoadingVars) __instance.SetRoofHeight(currentHeight);
        }
    }

    [HarmonyPatch(typeof(Building_Roof), nameof(Building_Roof.SetBrightness))]
    static class Patch_Building_Roof_SetBrightness_AASB2
    {
        static void Postfix(Building_Roof __instance)
        {
            UpperRoofVisibility current = UpperRoofVisibility.Current;
            if (current != null && current.Map == __instance.Map) current.OnRoofChanged(__instance.Position);
        }
    }

    [HarmonyPatch(typeof(MapComponent_RoofVisibility), "RegisterRoof")]
    static class Patch_RoofVisibility_RegisterRoof_AASB2
    {
        static void Postfix(MapComponent_RoofVisibility __instance)
        {
            if (__instance.TryGetUpperRoof(out var asUpperRoof)) asUpperRoof.RequestRefresh();
        }
    }

    [HarmonyPatch(typeof(MapComponent_RoofVisibility), "UnregisterRoof")]
    static class Patch_RoofVisibility_UnregisterRoof_AASB2
    {
        static void Postfix(MapComponent_RoofVisibility __instance)
        {
            if (__instance.TryGetUpperRoof(out var asUpperRoof)) asUpperRoof.RequestRefresh();
        }
    }

    [HarmonyPatch(typeof(MapComponent_RoofVisibility), "InvalidateRoofLayout")]
    static class Patch_RoofVisibility_InvalidateRoofLayout_AASB2
    {
        static void Postfix(MapComponent_RoofVisibility __instance)
        {
            if (__instance.TryGetUpperRoof(out var asUpperRoof)) asUpperRoof.RequestRefresh();
        }
    }

    [HarmonyPatch(typeof(MapComponent_RoofVisibility), nameof(MapComponent_RoofVisibility.MapRemoved))]
    static class Patch_RoofVisibility_MapRemoved_AASB2
    {
        static void Prefix(MapComponent_RoofVisibility __instance)
        {
            if (__instance.TryGetUpperRoof(out _)) UpperRoofVisibility.ClearCurrentMap();
        }
    }

    [HarmonyPatch(typeof(RoofsOnRoofsGameComponent), nameof(RoofsOnRoofsGameComponent.GameComponentUpdate))]
    static class Patch_RoofsOnRoofsGameComponent_GameComponentUpdate_AASB2
    {
        static void Postfix()
        {
            if (!RoofsOnRoofs_AASB2.IsActive) return;
            try
            {
                Map currentMap = Current.ProgramState == ProgramState.Playing && !WorldRendererUtility.WorldRendered ? Find.CurrentMap : null;
                UpperRoofVisibility.UpdateCurrentMap(currentMap);
            }
            catch (Exception error) { RoofsOnRoofs_AASB2.Disable(error); }
        }
    }

    public class Designator_StoreyHeight : Designator
    {
        public virtual string GetLabel() => "RDSAB_Height".Translate();
        public virtual string GetDescription() => "RDSAB_Description".Translate();
        public static string GetAutoHeightString(int height) => "RDSAB_Auto".Translate(height);
        public static string GetRoofHeightString(int height) => "RDSAB_Cells".Translate(height);

        public Designator_StoreyHeight()
        {
            defaultLabel = GetLabel();
            defaultDesc = GetDescription();
            icon = RoofsOnRoofsTextures.RoofIcon;
            useMouseIcon = true;
        }

        public override bool Visible => base.Visible && RoofsOnRoofs_AASB2.IsActive && UpperRoofVisibility.Current != null;
        public override AcceptanceReport CanDesignateCell(IntVec3 loc) => GetTargetRoof(loc) != null;

        UpperRoofVisibility.RoofFloor GetTargetRoof(IntVec3 cell)
        {
            try { return UpperRoofVisibility.Current?.GetRoofFloor(cell); }
            catch (Exception error)
            {
                RoofsOnRoofs_AASB2.Disable(error);
                return null;
            }
        }

        public override void DesignateSingleCell(IntVec3 cell)
        {
            UpperRoofVisibility.RoofFloor currentRoof = GetTargetRoof(cell);
            if (currentRoof == null) return;

            UpperRoofVisibility origin = UpperRoofVisibility.Current;
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            for (int i = Extension_UpperRoof.AutoHeight; i <= Extension_UpperRoof.MaxHeight; i++)
            {
                int wantHeight = i;
                string label = wantHeight == Extension_UpperRoof.AutoHeight ? GetAutoHeightString(currentRoof.autoHeight) : GetRoofHeightString(wantHeight);
                if (wantHeight == currentRoof.manualHeight) label = "✓ " + label;

                options.Add(new FloatMenuOption(label, () =>
                {
                    if (UpperRoofVisibility.Current != origin) return;
                    UpperRoofVisibility.RoofFloor target = GetTargetRoof(cell);
                    if (target != null) OnClickTarget(target, wantHeight);
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        public virtual void OnClickTarget(UpperRoofVisibility.RoofFloor target, int wantHeight)
        {
            target.SetRoofHeight(wantHeight);
            UpperRoofVisibility.Current?.RequestRefresh();
        }
    }

    // The core already owns the map's roof cells and selection. Keep only the
    // current floor's drawing information here, without a second save component.
    public class UpperRoofVisibility
    {
        public class RoofCell
        {
            public IntVec3 originCell;
            public List<Building_Roof> roofs = new List<Building_Roof>();
            public bool isWallSide;
            public RoofFloor floor;

            public bool CanDraw(Map map)
            {
                foreach (Building_Roof currentRoof in roofs)
                    if (currentRoof.CanDrawUpperRoof(map)) return true;
                return false;
            }
        }

        public class RoofFloor
        {
            public int level;
            public int autoHeight;
            public int manualHeight = Extension_UpperRoof.AutoHeight;
            public int Height => manualHeight == Extension_UpperRoof.AutoHeight ? autoHeight : manualHeight;
            public List<RoofCell> cells = new List<RoofCell>();
            internal RoofGroup group;

            public void SetRoofHeight(int wantHeight)
            {
                foreach (RoofCell currentCell in cells)
                    foreach (Building_Roof currentRoof in currentCell.roofs)
                        if (currentRoof.Spawned) currentRoof.SetRoofHeight(wantHeight);
            }
        }

        internal class RoofGroup
        {
            public List<RoofFloor> floors = new List<RoofFloor>();
            public HashSet<IntVec3> occupiedCells = new HashSet<IntVec3>();
            public HashSet<IntVec3> sections = new HashSet<IntVec3>();
            public bool isHidden;

            public void AddFloor(RoofFloor target)
            {
                target.group = this;
                floors.Add(target);
            }

            // A single roof can bridge two wings. Join the smaller group first.
            public void Connect(RoofGroup target)
            {
                if (target == this) return;
                if (target.floors.Count > floors.Count)
                {
                    target.Connect(this);
                    return;
                }
                foreach (RoofFloor currentFloor in target.floors) AddFloor(currentFloor);
                occupiedCells.UnionWith(target.occupiedCells);
                target.floors.Clear();
                target.occupiedCells.Clear();
            }
        }

        public static UpperRoofVisibility Current { get; private set; }
        public readonly MapComponent_RoofVisibility Visibility;
        public Map Map => Visibility.map;
        public readonly int currentLevel;

        readonly int floorCount;
        readonly CellRect currentRect;
        readonly Dictionary<int, CellRect> floorRects = new Dictionary<int, CellRect>();
        readonly Dictionary<IntVec3, RoofCell> roofCells = new Dictionary<IntVec3, RoofCell>();
        readonly Dictionary<IntVec3, List<RoofCell>> drawableRoofs = new Dictionary<IntVec3, List<RoofCell>>();
        readonly Dictionary<IntVec3, List<RoofGroup>> groupsByCell = new Dictionary<IntVec3, List<RoofGroup>>();
        readonly Dictionary<IntVec3, List<IntVec3>> cellsBySection = new Dictionary<IntVec3, List<IntVec3>>();
        readonly Dictionary<IntVec3, IntVec3> sectionByRoof = new Dictionary<IntVec3, IntVec3>();
        readonly HashSet<IntVec3> dirtySections = new HashSet<IntVec3>();
        HashSet<RoofGroup> hiddenRoofs = new HashSet<RoofGroup>();
        HashSet<RoofGroup> nextHiddenRoofs = new HashSet<RoofGroup>();
        bool isDirty = true;
        bool showRoof;

        UpperRoofVisibility(Map map, int level, int count, CellRect rect)
        {
            Visibility = map.GetComponent<MapComponent_RoofVisibility>() ?? throw new InvalidOperationException("Missing roof visibility component.");
            currentLevel = level;
            floorCount = count;
            currentRect = rect;
            map.events.CellFogChanged += OnCellFogChanged;
            map.events.MapFogged += RequestRedraw;
            map.events.RoofChanged += OnRoofLayoutChanged;
        }

        public static void ClearCurrentMap()
        {
            UpperRoofVisibility origin = Current;
            if (origin == null) return;
            Current = null;

            origin.Map.events.CellFogChanged -= origin.OnCellFogChanged;
            origin.Map.events.MapFogged -= origin.RequestRedraw;
            origin.Map.events.RoofChanged -= origin.OnRoofLayoutChanged;
            if (origin.showRoof && !origin.Map.Disposed)
            {
                origin.RequestRedraw();
                origin.Redraw();
            }
        }

        public static void UpdateCurrentMap(Map currentMap)
        {
            if (currentMap == null || currentMap.Disposed || !RoofsOnRoofs_AASB2.HasFloors(currentMap))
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

            if (Current == null || Current.Map != currentMap || Current.currentLevel != level ||
                Current.floorCount != count || !Current.currentRect.Equals(rect))
            {
                ClearCurrentMap();
                Current = new UpperRoofVisibility(currentMap, level, count, rect);
            }
            Current.UpdateRoofVisibility(RoofsOnRoofsGameComponent.RenderLevel == RoofsOnRoofsGameComponent.RoofRenderLevel.Need);
        }

        public void RequestRefresh() => isDirty = true;
        void RequestRedraw() => dirtySections.UnionWith(cellsBySection.Keys);
        void OnRoofLayoutChanged(IntVec3 cell) => RequestRefresh();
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
            if (showRoof && currentLevel + 1 < floorCount)
            {
                if (isDirty) RefreshRoof();
                if (cellsBySection.Count > 0) UpdateHiddenRoofs();
            }
            Redraw();
        }

        public RoofFloor GetRoofFloor(IntVec3 cell)
        {
            if (!IsInFloor(cell, currentLevel, currentRect) || cell.Fogged(Map)) return null;
            if (isDirty) RefreshRoof();
            return roofCells.TryGetValue(cell, out RoofCell result) ? result.floor : null;
        }

        bool IsInFloor(IntVec3 cell, int level, CellRect rect)
            => rect.Contains(cell) && cell.InBounds(Map) && !RoofsOnRoofs_AASB2.InGutter(Map, cell) && RoofsOnRoofs_AASB2.GetFloor(Map, cell) == level;

        CellRect GetFloorRect(int level)
        {
            if (!floorRects.TryGetValue(level, out CellRect result))
            {
                result = RoofsOnRoofs_AASB2.GetFloorRect(Map, level);
                floorRects.Add(level, result);
            }
            return result;
        }

        void RefreshRoof()
        {
            RequestRedraw();
            floorRects.Clear();
            floorRects.Add(currentLevel, currentRect);
            roofCells.Clear();
            drawableRoofs.Clear();
            groupsByCell.Clear();
            cellsBySection.Clear();
            sectionByRoof.Clear();
            hiddenRoofs.Clear();
            nextHiddenRoofs.Clear();

            foreach (var currentSection in RoofsOnRoofs_AASB2.GetRoofSections(Visibility).Values)
                foreach (Building_Roof currentRoof in currentSection)
                    AddRoof(currentRoof);

            ConnectRoofs();
            RequestRedraw();
            isDirty = false;
        }

        void AddRoof(Building_Roof currentRoof)
        {
            if (!currentRoof.Spawned || currentRoof.Map != Map) return;
            IntVec3 currentCell = currentRoof.Position;
            if (!currentCell.InBounds(Map) || RoofsOnRoofs_AASB2.InGutter(Map, currentCell)) return;
            int level = RoofsOnRoofs_AASB2.GetFloor(Map, currentCell);
            if (level < currentLevel || level >= floorCount || !GetFloorRect(level).Contains(currentCell)) return;

            if (!roofCells.TryGetValue(currentCell, out RoofCell result))
            {
                result = new RoofCell { originCell = currentCell };
                roofCells.Add(currentCell, result);
            }
            result.roofs.Add(currentRoof);
            if (currentRoof.IsWallSide()) result.isWallSide = true;
        }

        bool IsWallSide(IntVec3 cell) => roofCells.TryGetValue(cell, out RoofCell result) && result.isWallSide;

        int GetWallHeight(IntVec3 cell, CellRect rect)
        {
            // Start only at the south end of a continuous wall.
            if (cell.z > rect.minZ && IsWallSide(new IntVec3(cell.x, 0, cell.z - 1))) return 0;

            int result = 1;
            while (cell.z + result < rect.minZ + rect.Height && IsWallSide(new IntVec3(cell.x, 0, cell.z + result))) result++;
            return result;
        }

        void ConnectRoofs()
        {
            HashSet<IntVec3> visited = new HashSet<IntVec3>();
            Dictionary<IntVec3, RoofFloor> floorByColumn = new Dictionary<IntVec3, RoofFloor>();
            List<RoofGroup> groups = new List<RoofGroup>();
            Queue<IntVec3> pending = new Queue<IntVec3>();

            foreach (RoofCell origin in roofCells.Values)
            {
                if (!visited.Add(origin.originCell)) continue;
                int level = RoofsOnRoofs_AASB2.GetFloor(Map, origin.originCell);
                CellRect rect = GetFloorRect(level);
                IntVec3 offset = rect.GetUpperRoofOffset(currentRect, 0);
                RoofFloor floor = new RoofFloor { level = level };
                RoofGroup group = new RoofGroup();
                group.AddFloor(floor);
                groups.Add(group);

                // Follow the actual roof, including cells without decorative tiles.
                pending.Enqueue(origin.originCell);
                while (pending.Count > 0)
                {
                    IntVec3 currentCell = pending.Dequeue();
                    if (roofCells.TryGetValue(currentCell, out RoofCell currentRoof))
                    {
                        currentRoof.floor = floor;
                        floor.cells.Add(currentRoof);
                        if (currentRoof.isWallSide) floor.autoHeight = Math.Max(floor.autoHeight, GetWallHeight(currentCell, rect));
                        foreach (Building_Roof asRoof in currentRoof.roofs)
                            floor.manualHeight = Math.Max(floor.manualHeight, asRoof.GetRoofHeight());
                    }

                    IntVec3 column = currentCell + offset;
                    if (floorByColumn.TryGetValue(column, out RoofFloor otherFloor)) floor.group.Connect(otherFloor.group);
                    else floorByColumn.Add(column, floor);
                    floor.group.occupiedCells.Add(column);
                    AddNeighbours(currentCell, level, rect, visited, pending, true);
                }
            }

            foreach (RoofGroup currentGroup in groups)
            {
                if (currentGroup.floors.Count == 0) continue;
                currentGroup.floors.Sort((a, b) => a.level.CompareTo(b.level));
                if (currentGroup.floors[currentGroup.floors.Count - 1].level <= currentLevel) continue;
                SetUpperRoofs(currentGroup, pending);
            }
        }

        void AddNeighbours(IntVec3 cell, int level, CellRect rect, HashSet<IntVec3> visited, Queue<IntVec3> pending, bool includeDecorations)
        {
            TryAdd(new IntVec3(cell.x, 0, cell.z + 1));
            TryAdd(new IntVec3(cell.x, 0, cell.z - 1));
            TryAdd(new IntVec3(cell.x + 1, 0, cell.z));
            TryAdd(new IntVec3(cell.x - 1, 0, cell.z));

            void TryAdd(IntVec3 target)
            {
                if (!rect.Contains(target) || visited.Contains(target) || !target.InBounds(Map)) return;
                if (!includeDecorations || !roofCells.ContainsKey(target))
                {
                    if (!Map.roofGrid.Roofed(target) || !IsInFloor(target, level, rect)) return;
                }
                visited.Add(target);
                pending.Enqueue(target);
            }
        }

        void SetUpperRoofs(RoofGroup group, Queue<IntVec3> pending)
        {
            // A selected pawn may be under an undecorated ground floor.
            if (group.floors[0].level > currentLevel)
            {
                foreach (IntVec3 cell in group.occupiedCells)
                    if (IsInFloor(cell, currentLevel, currentRect) && Map.roofGrid.Roofed(cell)) pending.Enqueue(cell);
                while (pending.Count > 0)
                    AddNeighbours(pending.Dequeue(), currentLevel, currentRect, group.occupiedCells, pending, false);
            }

            int level = currentLevel;
            int height = 0;
            int currentHeight = 0;
            foreach (RoofFloor currentFloor in group.floors)
            {
                if (level != currentFloor.level)
                {
                    height += currentHeight;
                    currentHeight = 0;
                    level = currentFloor.level;
                }

                // Wings which share an upper roof need the same offset.
                currentHeight = Math.Max(currentHeight, currentFloor.Height);
                IntVec3 offset = GetFloorRect(level).GetUpperRoofOffset(currentRect, height);
                foreach (RoofCell currentRoof in currentFloor.cells)
                    AddDrawableRoof(currentRoof, currentRoof.originCell + offset);
            }

            foreach (IntVec3 currentCell in group.occupiedCells)
            {
                if (!groupsByCell.TryGetValue(currentCell, out List<RoofGroup> currentList))
                    groupsByCell.Add(currentCell, currentList = new List<RoofGroup>());
                currentList.Add(group);
            }
            group.occupiedCells.Clear();
        }

        void AddDrawableRoof(RoofCell target, IntVec3 drawCell)
        {
            if (!IsInFloor(drawCell, currentLevel, currentRect)) return;
            IntVec3 section = drawCell.GetRoofSection();
            RoofGroup group = target.floor.group;
            group.sections.Add(section);
            group.occupiedCells.Add(drawCell);
            sectionByRoof[target.originCell] = section;

            if (!drawableRoofs.TryGetValue(drawCell, out List<RoofCell> currentList))
            {
                drawableRoofs.Add(drawCell, currentList = new List<RoofCell>());
                if (!cellsBySection.TryGetValue(section, out List<IntVec3> cells))
                    cellsBySection.Add(section, cells = new List<IntVec3>());
                cells.Add(drawCell);
            }
            currentList.Add(target);
        }

        void HideRoofAt(IntVec3 cell)
        {
            if (currentRect.Contains(cell) && groupsByCell.TryGetValue(cell, out List<RoofGroup> groups))
                nextHiddenRoofs.UnionWith(groups);
        }

        void UpdateHiddenRoofs()
        {
            foreach (Thing currentThing in RoofsOnRoofs_AASB2.GetSelectedThings(Visibility))
                if (currentThing.Spawned && currentThing.Map == Map) HideRoofAt(currentThing.Position);

            if (RoofsOnRoofs_AASB2.GetPlacementRect(Visibility) is CellRect rect)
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

        public bool TryGetRoofCells(IntVec3 section, out List<IntVec3> result)
        {
            result = null;
            return showRoof && cellsBySection.TryGetValue(section, out result);
        }

        public bool TryGetUpperRoof(IntVec3 cell, out RoofCell result, out bool hideCurrent)
        {
            result = null;
            hideCurrent = false;
            if (cell.Fogged(Map) || RoofsOnRoofs_AASB2.IsRoofHidden(Visibility, cell)) return false;
            if (!drawableRoofs.TryGetValue(cell, out List<RoofCell> currentList)) return false;

            int level = currentLevel;
            foreach (RoofCell currentRoof in currentList)
            {
                RoofFloor currentFloor = currentRoof.floor;
                if (currentFloor.level == currentLevel)
                {
                    if (currentFloor.group.isHidden) hideCurrent = true;
                    continue;
                }
                if (currentFloor.group.isHidden || currentFloor.level <= level || !currentRoof.CanDraw(Map)) continue;
                level = currentFloor.level;
                result = currentRoof;
                hideCurrent = true;
            }
            return result != null;
        }
    }

    [HarmonyPatch(typeof(SectionLayer_RoofSurface), nameof(SectionLayer_RoofSurface.Regenerate))]
    static class Patch_SectionLayer_RoofSurface_Regenerate_AASB2
    {
        static Action<MapDrawLayer, MeshParts> ClearSubMeshes;
        static Action<MapDrawLayer, MeshParts> FinalizeMesh;
        static AccessTools.FieldRef<SectionLayer, Section> GetSection;
        static AccessTools.FieldRef<SectionLayer_RoofSurface, CellRect> GetBounds;

        public static void Init()
        {
            ClearSubMeshes = (Action<MapDrawLayer, MeshParts>)AccessTools.DeclaredMethod(typeof(MapDrawLayer), "ClearSubMeshes", new[] { typeof(MeshParts) })
                .CreateDelegate(typeof(Action<MapDrawLayer, MeshParts>));
            FinalizeMesh = (Action<MapDrawLayer, MeshParts>)AccessTools.DeclaredMethod(typeof(MapDrawLayer), "FinalizeMesh", new[] { typeof(MeshParts) })
                .CreateDelegate(typeof(Action<MapDrawLayer, MeshParts>));
            GetSection = AccessTools.FieldRefAccess<SectionLayer, Section>("section");
            GetBounds = AccessTools.FieldRefAccess<SectionLayer_RoofSurface, CellRect>("bounds");
        }

        static bool Prefix(SectionLayer_RoofSurface __instance)
        {
            UpperRoofVisibility current = UpperRoofVisibility.Current;
            if (current == null || RoofsOnRoofsGameComponent.RenderLevel != RoofsOnRoofsGameComponent.RoofRenderLevel.Need) return true;

            try
            {
                Section currentSection = GetSection(__instance);
                if (currentSection.map != current.Map || !current.TryGetRoofCells(currentSection.botLeft, out List<IntVec3> cells)) return true;
                DrawRoofs(__instance, currentSection, current, cells);
                return false;
            }
            catch (Exception error)
            {
                RoofsOnRoofs_AASB2.Disable(error);
                return true;
            }
        }

        static void DrawRoofs(SectionLayer_RoofSurface layer, Section section, UpperRoofVisibility current, List<IntVec3> cells)
        {
            Map map = current.Map;
            HashSet<IntVec3> hiddenCells = new HashSet<IntVec3>();
            Dictionary<IntVec3, List<Building_Roof>> roofsByOffset = new Dictionary<IntVec3, List<Building_Roof>>();

            foreach (IntVec3 currentCell in cells)
            {
                bool hasUpperRoof = current.TryGetUpperRoof(currentCell, out var upperRoof, out bool hideCurrent);
                if (hideCurrent) hiddenCells.Add(currentCell);
                if (!hasUpperRoof) continue;

                IntVec3 offset = currentCell - upperRoof.originCell;
                if (!roofsByOffset.TryGetValue(offset, out List<Building_Roof> currentList))
                    roofsByOffset.Add(offset, currentList = new List<Building_Roof>());
                foreach (Building_Roof currentRoof in upperRoof.roofs)
                    if (currentRoof.CanDrawUpperRoof(map)) currentList.Add(currentRoof);
            }

            ClearSubMeshes(layer, MeshParts.All);
            CellRect bounds = section.CellRect;
            if (RoofsOnRoofs_AASB2.GetRoofSections(current.Visibility).TryGetValue(section.botLeft, out var originRoofs))
            {
                foreach (Building_Roof currentRoof in originRoofs)
                {
                    if (!currentRoof.Spawned || hiddenCells.Contains(currentRoof.Position) || !currentRoof.GetRoofVisible()) continue;
                    if (!currentRoof.def.seeThroughFog && currentRoof.Position.Fogged(map)) continue;
                    currentRoof.Print(layer);
                    bounds = bounds.Encapsulate(currentRoof.OccupiedDrawRect());
                }
            }

            Dictionary<LayerSubMesh, int> originCounts = new Dictionary<LayerSubMesh, int>();
            foreach (var currentPair in roofsByOffset)
            {
                IntVec3 offset = currentPair.Key;
                foreach (LayerSubMesh currentMesh in layer.subMeshes) originCounts[currentMesh] = currentMesh.verts.Count;

                // Linked graphics must read neighbours on their own floor.
                foreach (Building_Roof currentRoof in currentPair.Value)
                {
                    currentRoof.Print(layer);
                    bounds = bounds.Encapsulate(currentRoof.OccupiedDrawRect().MovedBy(offset));
                }
                Vector3 drawOffset = new Vector3(offset.x, 0f, offset.z);
                foreach (LayerSubMesh currentMesh in layer.subMeshes)
                {
                    originCounts.TryGetValue(currentMesh, out int originCount);
                    for (int i = originCount; i < currentMesh.verts.Count; i++) currentMesh.verts[i] += drawOffset;
                }
            }

            GetBounds(layer) = bounds;
            FinalizeMesh(layer, MeshParts.All);
        }
    }
}
