// The game, map, selection and layer logic come from the shipping sources. Only the game APIs and graphics are simulated.
using System;
using System.Collections.Generic;
using RoofsOnRoofs;
using UnityEngine;
using Verse;

namespace UnityEngine
{
    public struct Matrix4x4 { public static Matrix4x4 identity; }
    public static class Time { public static int frameCount; }
    public static class Graphics
    {
        public static readonly List<Mesh> Drawn = new();
        public static void DrawMesh(object mesh, Matrix4x4 transform, object material, int layer, object camera,
            int subMeshIndex, object properties, bool castShadows, bool receiveShadows)
        {
            if (mesh is Mesh quad && properties != null) Drawn.Add(quad);
        }
    }
    public readonly record struct Vector3(float x, float y, float z)
    {
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float f) =>
            new(a.x + f*(b.x-a.x), a.y + f*(b.y-a.y), a.z + f*(b.z-a.z));
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
    }
}
namespace RimWorld
{
    public static class MapMeshFlagDefOf { public const ulong Things = 1, FogOfWar = 2; }
    public class GravshipCapturer
    {
        public bool IsCaptureComplete, captureInProgress;
        public static bool IsGravshipRenderInProgress;
    }
    public class MainTabWindow_Architect { public bool IsOpen = true; }
    public static class ArchitectCategoryTab { public static CellRect InfoRect; }
    namespace Planet
    {
        public static class WorldRendererUtility { public static bool WorldRendered; }
        public static class WorldComponent_GravshipController { public static bool CutsceneInProgress, GravshipRenderInProgess; }
    }
}
namespace Verse
{
    [AttributeUsage(AttributeTargets.Class)] public class StaticConstructorOnStartupAttribute : Attribute { }
    public static class Log
    {
        public static int Warnings;
        public static void Message(string s) => Console.WriteLine(s);
        public static Action<string,int> WarningOnce = (s,key) => throw new Exception(s);
        public static void Warning(string s) { Warnings++; Console.WriteLine("WARNING " + s); }
    }
    public static class DebugViewSettings { public static bool drawThingsPrinted = true; }
    public static class LongEventHandler { public static void ExecuteWhenFinished(Action act) => act(); }
    public static class Prefs { public static bool DevMode = true; }
    public static class ModsConfig
    {
        // Simulate a renamed local install. Only the floor API should matter.
        public static bool OdysseyActive, Legacy;
        public static bool IsActive(string id) => Legacy && id == "bammalting.roofdrawingsystem.aasb2";
    }
    public enum ProgramState { Playing }
    public static class Current { public static ProgramState ProgramState; public static Game Game = new(); }
    public class Game
    {
        public List<Map> Maps = new();
        public Map CurrentMap => Find.CurrentMap;
        public RoofsOnRoofsGameComponent Component;
        public T GetComponent<T>() where T : class => Component as T;
    }
    public class GameComponent { public virtual void GameComponentUpdate() { } public virtual void ExposeData() { } }
    public class MapComponent
    {
        public Map map;
        public MapComponent(Map m) { map = m; }
        public virtual void ExposeData() { }
        public virtual void MapRemoved() { }
        public virtual void FinalizeInit() { }
    }
    public class WindowStack : List<FloatMenu> { public bool MouseObscuredNow; }
    public class Tabs { public Tab OpenTab = new(); }
    public class Tab { public object TabWindow = new RimWorld.MainTabWindow_Architect(); }
    public class Selector { public List<object> SelectedObjectsListForReading = new(); }
    public class DesignatorManager { public Designator SelectedDesignator; }
    public class Designator_Place : Designator
    {
        public Rot4 placingRot;
        public bool CanRemainSelected() => true;
        public BuildableDef PlacingDef;
    }
    public struct Rot4 { }
    public class BuildableDef { public Rot4 defaultPlacingRot; public CellRect Size; }
    public static class Find
    {
        public static Map CurrentMap;
        public static WindowStack WindowStack = new();
        public static Selector Selector = new();
        public static Tabs MainTabsRoot = new();
        public static DesignatorManager DesignatorManager = new();
    }
    public static class UI
    {
        public static IntVec3 MousePositionOnUIInverted;
        public static IntVec3 Cell = new(-1, 0, -1);
        public static IntVec3 MouseCell() => Cell;
    }
    public static class GenAdj
    {
        public static CellRect OccupiedRect(IntVec3 c, Rot4 r, CellRect size) => new(c.x, c.z, size.Width, size.Height);
    }
    public readonly record struct IntVec3(int x, int y, int z)
    {
        public bool InBounds(Map m) => x >= 0 && x < 300 && z >= 0 && z < 1024;
        public bool Fogged(Map m) => m.Fog.Contains(this);
        public static IntVec3 operator +(IntVec3 a, IntVec3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static IntVec3 operator -(IntVec3 a, IntVec3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
    }
    public readonly record struct CellRect(int minX, int minZ, int Width, int Height)
    {
        public bool Contains(IntVec3 v) => v.x >= minX && v.x < minX + Width && v.z >= minZ && v.z < minZ + Height;
        public static CellRect CenteredOn(IntVec3 v, int r) => new(v.x - r, v.z - r, 2 * r + 1, 2 * r + 1);
        public CellRect ExpandedBy(int n) => new(minX - n, minZ - n, Width + 2 * n, Height + 2 * n);
        public CellRect ClipInsideMap(Map m) => this;
        public CellRect Encapsulate(CellRect other) => this;
        public CellRect MovedBy(IntVec3 v) => new(minX + v.x, minZ + v.z, Width, Height);
        public IEnumerator<IntVec3> GetEnumerator()
        {
            for (int x = minX; x < minX + Width; x++) for (int z = minZ; z < minZ + Height; z++) yield return new(x, 0, z);
        }
    }
    public class Map
    {
        public Map()
        {
            Component = new(this);
            Component.FinalizeInit();
            Current.Game.Maps.Add(this);
        }
        public CellIndices cellIndices = new();
        public FloodFiller floodFiller = new();
        public bool Disposed;
        public MapEvents events = new();
        public MapDrawer mapDrawer = new();
        public RoofGrid roofGrid = new();
        public ThingGrid thingGrid = new();
        public TerrainGrid terrainGrid = new();
        public MapComponent_RoofVisibility Component;
        public HashSet<IntVec3> Fog = new();
        public T GetComponent<T>() where T : class => Component as T;
    }
    public class CellIndices
    {
        public int NumGridCells => 300 * 1024;
        public int CellToIndex(IntVec3 v) => v.z * 300 + v.x;
    }
    public class FloodFiller
    {
        public void FloodFill(IntVec3 start, Func<IntVec3, bool> valid, Action<IntVec3> visit, int max)
        {
            var seen = new HashSet<IntVec3>();
            var queue = new Queue<IntVec3>();
            queue.Enqueue(start);
            while (queue.TryDequeue(out var c) && seen.Count < max)
            {
                if (!seen.Add(c) || !valid(c)) continue;
                visit(c);
                queue.Enqueue(new(c.x + 1, 0, c.z));
                queue.Enqueue(new(c.x - 1, 0, c.z));
                queue.Enqueue(new(c.x, 0, c.z + 1));
                queue.Enqueue(new(c.x, 0, c.z - 1));
            }
        }
    }
    public class MapDrawer
    {
        public Section SectionAt(IntVec3 c) => new() {map=Find.CurrentMap, botLeft=c.GetRoofSection()};
        public HashSet<IntVec3> affected = new();
        public void MapMeshDirty(IntVec3 origin, ulong flags, bool cells, bool sections) => affected.Add(origin);
    }
    public class MapEvents
    {
        public event Action<IntVec3, bool> CellFogChanged;
        public event Action MapFogged;
        public void FogMap() => MapFogged?.Invoke();
        public event Action<IntVec3> RoofChanged, TerrainChanged;
        public event Action<Thing> ThingSpawned, ThingDespawned;
        public int Listeners => Count(CellFogChanged) + Count(MapFogged) + Count(RoofChanged) +
            Count(TerrainChanged) + Count(ThingSpawned) + Count(ThingDespawned);
        static int Count(Delegate handler) => handler?.GetInvocationList().Length ?? 0;
        public void Spawn(Thing t) => ThingSpawned?.Invoke(t);
        public void Despawn(Thing t) => ThingDespawned?.Invoke(t);
        public void Terrain(IntVec3 c) => TerrainChanged?.Invoke(c);
        public void Fog(IntVec3 v, bool b) => CellFogChanged?.Invoke(v, b);
        public void Roof(IntVec3 v) => RoofChanged?.Invoke(v);
    }
    public class RoofGrid { public HashSet<IntVec3> Roofs = new(); public bool Roofed(IntVec3 v) => Roofs.Contains(v); }
    public class Pawn : Thing { public bool Hidden; }
    public class ThingDef : BuildableDef
    {
        public DefModExtension extension;
        public bool HasModExtension<T>() => extension is T;
        public ThingCategory category;
        public DrawerType drawerType;
        public string defName; public Type thingClass; public bool seeThroughFog; public List<string> replaceTags = new(); }
    public class Thing
    {
        public Map Map;
        public IntVec3 Position;
        public bool Spawned = true;
        public ThingDef def = new();
        public Vector3 DrawPos;
        public Rot4 Rotation;
        public Graphic Graphic;
        public virtual void Print(SectionLayer layer) => Graphic?.Print(layer,this,0);
        public CellRect OccupiedRect() => OccupiedDrawRect();
        public CellRect OccupiedDrawRect() => new(Position.x, Position.z, 1, 1);
    }
    public class Section
    {
        public Map map;
        public IntVec3 botLeft;
        public const int Size = 17;
        public CellRect CellRect => new(botLeft.x, botLeft.z, Size, Size);
    }
    public enum MeshParts { All }
    public class Gizmo { }
    public class Command_Action : Gizmo
    {
        public string defaultLabel, defaultDesc;
        public object icon;
        public Action action, onHover;
        public string disabledReason;
        public void Disable(string reason) => disabledReason = reason;
    }
    public static class TexButton { public static object Plus = new(), Minus = new(); }
    public enum AltitudeLayer { PawnUnused = 24, PawnState = 25, LightingOverlay = 32 }
    public static class Altitudes
    {
        public static float AltitudeFor(this AltitudeLayer layer) => (float)layer * (15f / 41f);
    }
    public enum LookMode { Value }
    public static class Scribe_Collections
    {
        public static Dictionary<IntVec3, int> Data;
        public static void Look(ref Dictionary<IntVec3, int> values, string name, LookMode key, LookMode value)
        {
            if (name != "BamRDS_AASB2_roofHeights") throw new Exception("Unexpected storey key");
            if (Scribe.mode == LoadSaveMode.Saving) Data = new(values);
            if (Scribe.mode == LoadSaveMode.LoadingVars) values = Data == null ? null : new(Data);
        }
    }
    public class LayerSubMesh
    {
        public List<Vector3> verts = new();
        public List<Vector3> uvs = new();
        public List<Color32> colors = new();
        public List<int> tris = new();
        public bool finalized, disabled;
        public object mesh;
        public Material material;
        public void Clear(MeshParts parts) { verts.Clear(); uvs.Clear(); colors.Clear(); tris.Clear(); finalized = false; }
        public int renderLayer;
    }
    public class MapDrawLayer
    {
        public List<LayerSubMesh> subMeshes = new();
        public static bool ThrowOnDispose;
        public void Dispose()
        {
            if (ThrowOnDispose) throw new ObjectDisposedException("simulated expired mesh");
            subMeshes.Clear();
        }
        public LayerSubMesh GetSubMesh(Material mat)
        {
            foreach (var mesh in subMeshes) if (mesh.material == mat) return mesh;
            var m = new LayerSubMesh {material=mat};
            subMeshes.Add(m);
            return m;
        }
        protected void ClearSubMeshes(MeshParts parts) { foreach (var mesh in subMeshes) { mesh.verts.Clear(); mesh.uvs.Clear(); mesh.colors.Clear(); mesh.tris.Clear(); } }
        protected void FinalizeMesh(MeshParts parts) { foreach (var mesh in subMeshes) mesh.finalized = true; }
        public virtual void Regenerate() { }
        public virtual void DrawLayer() { }
        public virtual CellRect GetBoundaryRect() => default;
    }
    public class SectionLayer : MapDrawLayer
    {
        protected Section section;
        protected Map Map => section.map;
        protected ulong relevantChangeTypes;
        public SectionLayer(Section s) { section = s; }
    }
    public struct AcceptanceReport { public bool ok; public static implicit operator AcceptanceReport(bool v) => new() { ok = v }; }
    public class Designator
    {
        public string defaultLabel, defaultDesc;
        public object icon;
        public bool useMouseIcon;
        public virtual bool Visible => true;
        public virtual AcceptanceReport CanDesignateCell(IntVec3 c) => false;
        public virtual void DesignateSingleCell(IntVec3 c) { }
    }
    public static class Translation { public static string Translate(this string t, params object[] p) => t + string.Join(",", p); }
    public record FloatMenuOption(string Label, Action Action);
    public record FloatMenu(List<FloatMenuOption> choices);
    public enum LoadSaveMode { None, LoadingVars, Saving }
    public static class Scribe { public static LoadSaveMode mode; }
    public static class Scribe_Values
    {
        public static void Look(ref bool value, string name, bool def) { }
        public static int? Value;
        public static void Look(ref int i, string name, int def)
        {
            if (name != "BamRDS_AASB2_storeyRise" || def != -1) throw new Exception("Save format changed");
            if (Scribe.mode == LoadSaveMode.Saving) Value = i; else i = Value ?? def;
        }
    }
}
namespace RoofsOnRoofs
{
    public static class RoofsOnRoofsTextures { public static object RoofIcon = new(); }
    public static class RoofsOnRoofsSettings
    {
        public static bool TrackPawnMovement = true, TrackThingSelection = true, TrackMousePosition;
    }
    public class Building_Roof : Thing
    {
        public int Material;
        public bool Quad;
        public IntVec3 PrintedAt;
        public int Printed;
        internal int storeyRise = Extension_UpperRoof.Unset;
        public float Altitude;
        public bool VisibleOnMap => GetRoofVisible() && (def.seeThroughFog || !Position.Fogged(Map));
        public bool GetRoofVisible() => RoofsOnRoofsGameComponent.RenderLevel == RoofsOnRoofsGameComponent.RoofRenderLevel.Must ||
            (RoofsOnRoofsGameComponent.RenderLevel == RoofsOnRoofsGameComponent.RoofRenderLevel.Need && !Map.Component.IsRoofHidden(Position));
        public override void Print(SectionLayer layer)
        {
            if (!GetRoofVisible()) return;
            while (layer.subMeshes.Count <= Material) layer.subMeshes.Add(new());
            PrintedAt = Position;
            Printed++;
            var mesh = layer.subMeshes[Material];
            mesh.material = new Material();
            if (!Quad)
            {
                mesh.verts.Add(new Vector3(Position.x + 0.5f, Altitude, Position.z + 0.5f));
                return;
            }
            int n = mesh.verts.Count;
            mesh.tris.AddRange(new[] { n, n+1, n+2, n, n+2, n+3 });
            var p = new Vector3(Position.x, Altitude, Position.z);
            mesh.verts.AddRange(new[] { p, p + new Vector3(0,.01f,1), p + new Vector3(1,.01f,1), p + new Vector3(1,0,0) });
            foreach (int u in new[] { 11, 23, 47, 59 }) mesh.uvs.Add(new(u,0,0));
            foreach (byte a in new byte[] { 0, 83, 151, 255 }) mesh.colors.Add(new(0,0,0,a));
        }
        public void SetBrightness(int value)
        {
            if (Map.Component.TryGetUpperRoof(out var upper)) upper.OnRoofChanged(Position);
        }
        public void ExposeData() => this.ExposeRoofHeight();
    }
}
#if NO_AASB
namespace UnloadedFloorApi
#else
namespace AsAboveSoBelow
#endif
{
    public class Building_ABStairs2 : Thing
    {
        public readonly List<Building_ABStairs2> ends = new();
        public IReadOnlyList<Building_ABStairs2> Counterparts => ends;
        public bool LinksAllLevels { get; set; }
        public Gizmo View = new();
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public virtual IEnumerable<Gizmo> GetGizmos() { yield return View; }
    }
    internal static class ABBandView
    {
        internal static int view = 2;
#if !INCOMPLETE_AASB
        internal static int CurrentBand(Map m) => view;
#endif
    }
    internal static class ABBands
    {
        internal static int Height = 90;
        internal static int Slot => ((Height + 2 + 63) / 64) * 64;
        internal static bool Enabled = true;
        internal static bool Banded(Map m) => Enabled;
        internal static int Count = 5;
        internal static int BandCount(Map m) => Count;
        internal static int SurfaceBand(Map m) => 2;
        internal static int BandOf(Map m, IntVec3 c) => c.z / Slot;
        internal static bool InGutter(Map m, IntVec3 c) => c.z % Slot >= Height;
        internal static CellRect RectOfBand(Map m, int band) => new CellRect(0, band * Slot, 300, Height);
    }
}
