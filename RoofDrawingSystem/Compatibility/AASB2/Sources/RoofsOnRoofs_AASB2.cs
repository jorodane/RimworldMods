using RimWorld;
using System;
using System.Reflection;
using Verse;

namespace RoofsOnRoofs
{
    public static class Extension_UpperRoof
    {
        public const int Unset = -1;
        public const int DefaultHeight = 4;
        public const int MaxHeight = 12;

        public static int GetRoofHeight(this Building_Roof target) => target.storeyRise;

        public static void SetRoofHeight(this Building_Roof target, int wantHeight)
        {
            target.storeyRise = wantHeight < 0 || wantHeight > MaxHeight ? Unset : wantHeight;
        }

        internal static void ExposeRoofHeight(this Building_Roof target)
        {
            if (RoofsOnRoofs_AASB2.LegacyActive) return;
            if (Scribe.mode != LoadSaveMode.LoadingVars && Scribe.mode != LoadSaveMode.Saving) return;
            int height = target.GetRoofHeight();
            if (Scribe.mode == LoadSaveMode.Saving && height == Unset) return;
            Scribe_Values.Look(ref height, "BamRDS_AASB2_storeyRise", Unset);
            if (Scribe.mode == LoadSaveMode.LoadingVars) target.SetRoofHeight(height);
        }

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

    static class RoofsOnRoofs_AASB2
    {
        public const string Version = "0.1.5";
        public static bool IsActive { get; private set; }
        public static bool LegacyActive { get; private set; }
        static bool failed;
        static bool reportedMissing;
        static bool reportedMap;
        static bool reportedProjection;

        public static string StatusKey
        {
            get
            {
                if (LegacyActive) return "RDSAB_Legacy";
                if (failed) return "RDSAB_Failed";
                if (!IsActive) return "RDSAB_Missing";
                if (Current.ProgramState == ProgramState.Playing && Find.CurrentMap != null)
                {
                    if (UpperRoofVisibility.Current == null) return "RDSAB_Unavailable";
                    if (RoofsOnRoofsGameComponent.RenderLevel == RoofsOnRoofsGameComponent.RoofRenderLevel.Not) return "RDSAB_Hidden";
                    if (RoofsOnRoofsGameComponent.RenderLevel == RoofsOnRoofsGameComponent.RoofRenderLevel.Must) return "RDSAB_Editing";
                }
                return "RDSAB_Linked";
            }
        }

        // Run after mod assembly loading. Retry once on entering each game in
        // case startup ran before a different mod finished loading its types.
        public static void Initialize()
        {
            if (IsActive || failed || LegacyActive) return;
            try
            {
                LegacyActive = ModsConfig.IsActive("bammalting.roofdrawingsystem.aasb2");
                if (LegacyActive)
                {
                    Log.Warning("[RDS+AASB2] Disable the old standalone compatibility mod to use the built-in version.");
                    return;
                }

                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (assembly.IsDynamic) continue;
                    Type bands, view;
                    try
                    {
                        bands = assembly.GetType("AsAboveSoBelow.ABBands", false);
                        if (bands == null) continue;
                        view = assembly.GetType("AsAboveSoBelow.ABBandView", false);
                    }
                    catch (Exception error) when (error is TypeLoadException || error is System.IO.FileNotFoundException ||
                                                  error is System.IO.FileLoadException || error is NotSupportedException)
                    {
                        continue;
                    }
                    if (view == null) continue;
                    InitRoofVisibility(bands, view);
                    StairHeightCommands.Install(assembly);
                    IsActive = true;
                    Log.Message("[RDS+AASB2] Built-in " + Version + " enabled with " + assembly.GetName().Name + ".");
                    return;
                }

                if (reportedMissing) return;
                reportedMissing = true;
                string message = "[RDS+AASB2] Built-in " + Version + " could not find the AASB2 floor API.";
                if (ModsConfig.IsActive("astryl.asabovesobelow2")) Log.Warning(message);
                else if (Prefs.DevMode) Log.Message(message);
            }
            catch (Exception error) { Disable(error); }
        }

        public static void Update(Map map)
        {
            if (!IsActive) return;
            try
            {
                UpperRoofVisibility.UpdateCurrentMap(map);
                if (!reportedMap && map != null && !map.Disposed)
                {
                    reportedMap = true;
                    Log.Message($"[RDS+AASB2] Map floors={GetFloorCount(map)}, surface={GetSurfaceFloor(map)}, view={GetCurrentFloor(map)}, display={RoofsOnRoofsGameComponent.RenderLevel}.");
                }
            }
            catch (Exception error) { Disable(error); }
        }

        public static void ReportProjection(int level, int cells)
        {
            if (reportedProjection || cells == 0) return;
            reportedProjection = true;
            Log.Message($"[RDS+AASB2] Drawing upper roofs at band {level}. First section has {cells} projected cells.");
        }

        public static void Disable(Exception error)
        {
            failed = true;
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

        static T GetFloorMethod<T>(Type targetType, string name, params Type[] parameters) where T : Delegate
        {
            MethodInfo method = targetType?.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, parameters, null);
            if (method == null) throw new MissingMethodException(targetType?.FullName ?? "AASB2", name);
            return (T)method.CreateDelegate(typeof(T));
        }

        static void InitRoofVisibility(Type bands, Type view)
        {
            HasFloors = GetFloorMethod<Func<Map, bool>>(bands, "Banded", typeof(Map));
            GetFloorCount = GetFloorMethod<Func<Map, int>>(bands, "BandCount", typeof(Map));
            GetCurrentFloor = GetFloorMethod<Func<Map, int>>(view, "CurrentBand", typeof(Map));
            GetSurfaceFloor = GetFloorMethod<Func<Map, int>>(bands, "SurfaceBand", typeof(Map));
            GetFloor = GetFloorMethod<Func<Map, IntVec3, int>>(bands, "BandOf", typeof(Map), typeof(IntVec3));
            InGutter = GetFloorMethod<Func<Map, IntVec3, bool>>(bands, "InGutter", typeof(Map), typeof(IntVec3));
            GetFloorRect = GetFloorMethod<Func<Map, int, CellRect>>(bands, "RectOfBand", typeof(Map), typeof(int));
        }
    }
}
