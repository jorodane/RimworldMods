// Simulation only. The shipping DLL references the game and the actual roof core.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RoofsOnRoofs;
using UnityEngine;
using Verse;

namespace UnityEngine
{
    public readonly record struct Vector3(float x, float y, float z)
    {
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
    }
}
namespace RimWorld
{
    public static class MapMeshFlagDefOf { public const ulong Things = 1, FogOfWar = 2; }
    namespace Planet { public static class WorldRendererUtility { public static bool WorldRendered; } }
}
namespace Verse
{
    [AttributeUsage(AttributeTargets.Class)] public class StaticConstructorOnStartupAttribute : Attribute { }
    public static class Log { public static void Message(string s) => Console.WriteLine(s); public static void Warning(string s) => Console.WriteLine("WARNING " + s); }
    public static class ModsConfig { public static bool IsActive(string s) => true; }
    public enum ProgramState { Playing }
    public static class Current { public static ProgramState ProgramState; }
    public static class Find { public static Map CurrentMap; public static List<FloatMenu> WindowStack = new(); }
    public readonly record struct IntVec3(int x, int y, int z)
    {
        public bool InBounds(Map m) => x >= 0 && x < 300 && z >= 0 && z < 640;
        public bool Fogged(Map m) => m.Fog.Contains(this);
        public static IntVec3 operator +(IntVec3 a, IntVec3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
        public static IntVec3 operator -(IntVec3 a, IntVec3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
    }
    public readonly record struct CellRect(int minX, int minZ, int Width, int Height)
    {
        public bool Contains(IntVec3 v) => v.x >= minX && v.x < minX + Width && v.z >= minZ && v.z < minZ + Height;
        public CellRect Encapsulate(CellRect other) => this;
        public CellRect MovedBy(IntVec3 v) => new(minX + v.x, minZ + v.z, Width, Height);
        public IEnumerator<IntVec3> GetEnumerator()
        {
            for (int x = minX; x < minX + Width; x++) for (int z = minZ; z < minZ + Height; z++) yield return new(x, 0, z);
        }
    }
    public class Map
    {
        public Map() { Component.map = this; }
        public bool Disposed;
        public MapEvents events = new();
        public MapDrawer mapDrawer = new();
        public RoofGrid roofGrid = new();
        public MapComponent_RoofVisibility Component = new();
        public HashSet<IntVec3> Fog = new();
        public T GetComponent<T>() where T : class => Component as T;
    }
    public class MapDrawer
    {
        public HashSet<IntVec3> affected = new();
        public void MapMeshDirty(IntVec3 origin, ulong flags, bool cells, bool sections) => affected.Add(origin);
    }
    public class MapEvents
    {
        public event Action<IntVec3, bool> CellFogChanged;
        public event Action MapFogged;
        public void FogMap() => MapFogged?.Invoke();
        public event Action<IntVec3> RoofChanged;
        public void Fog(IntVec3 v, bool b) => CellFogChanged?.Invoke(v, b);
        public void Roof(IntVec3 v) => RoofChanged?.Invoke(v);
    }
    public class RoofGrid { public HashSet<IntVec3> Roofs = new(); public bool Roofed(IntVec3 v) => Roofs.Contains(v); }
    public class ThingDef { public bool seeThroughFog; public List<string> replaceTags = new(); }
    public class Thing
    {
        public Map Map;
        public IntVec3 Position;
        public bool Spawned = true;
        public ThingDef def = new();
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
    public class LayerSubMesh
    {
        public List<Vector3> verts = new();
        public bool finalized;
    }
    public class MapDrawLayer
    {
        public List<LayerSubMesh> subMeshes = new();
        protected void ClearSubMeshes(MeshParts parts) { foreach (var mesh in subMeshes) mesh.verts.Clear(); }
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
    public class RoofsOnRoofsGameComponent
    {
        public enum RoofRenderLevel { Not, Need, Must }
        public static RoofRenderLevel RenderLevel = RoofRenderLevel.Need;
        public int frames;
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void GameComponentUpdate() { frames++; }
    }
    public class MapComponent { public Map map; }
    public class MapComponent_RoofVisibility : MapComponent
    {
        private readonly Dictionary<IntVec3, HashSet<Building_Roof>> roofSections = new();
        private readonly List<Thing> selectedThings = new();
        private CellRect? placementFootprint;
        public void Hover(CellRect? rect) => placementFootprint = rect;
        public List<Thing> Selected => selectedThings;
        private int count;
        public HashSet<IntVec3> hidden = new();
        internal bool IsRoofHidden(IntVec3 p) => hidden.Contains(p);
        public HashSet<Building_Roof> RoofsInSection(IntVec3 origin) => roofSections.GetValueOrDefault(origin);
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void RegisterRoof(Building_Roof t)
        {
            var p = t.Position; var key = new IntVec3(p.x / 17 * 17, 0, p.z / 17 * 17);
            if (!roofSections.ContainsKey(key)) roofSections[key] = new();
            roofSections[key].Add(t);
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void UnregisterRoof(Building_Roof t)
        {
            foreach (var set in roofSections.Values) set.Remove(t);
            t.Spawned = false;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void InvalidateRoofLayout() { count++; }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void MapRemoved() { count++; }
    }
    public class SectionLayer_RoofSurface : SectionLayer
    {
        CellRect bounds;
        public SectionLayer_RoofSurface(Section target) : base(target) { }
        public override CellRect GetBoundaryRect() => bounds;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public override void Regenerate()
        {
            ClearSubMeshes(MeshParts.All);
            bounds = section.CellRect;
            var roofs = Map.Component.RoofsInSection(section.botLeft);
            if (roofs == null) return;
            foreach (var roof in roofs)
                if (roof.VisibleOnMap) roof.Print(this);
        }
    }
    public class Building_Roof : Thing
    {
        public int Material;
        public float Altitude;
        public bool VisibleOnMap => GetRoofVisible() && (def.seeThroughFog || !Position.Fogged(Map));
        public bool GetRoofVisible() => RoofsOnRoofsGameComponent.RenderLevel == RoofsOnRoofsGameComponent.RoofRenderLevel.Must ||
            (RoofsOnRoofsGameComponent.RenderLevel == RoofsOnRoofsGameComponent.RoofRenderLevel.Need && !Map.Component.IsRoofHidden(Position));
        public void Print(SectionLayer layer)
        {
            if (!GetRoofVisible()) return;
            while (layer.subMeshes.Count <= Material) layer.subMeshes.Add(new());
            layer.subMeshes[Material].verts.Add(new Vector3(Position.x + 0.5f, Altitude, Position.z + 0.5f));
        }
        public int b;
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void SetBrightness(int v) { b = v; }
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void ExposeData() { b++; }
    }
}
namespace AsAboveSoBelow
{
    internal static class ABBandView
    {
        internal static int view = 2;
        internal static int CurrentBand(Map m) => view;
    }
    internal static class ABBands
    {
        internal static int Height = 90;
        internal static int Slot => ((Height + 2 + 63) / 64) * 64;
        internal static bool Enabled = true;
        internal static bool Banded(Map m) => Enabled;
        internal static int BandCount(Map m) => 5;
        internal static int SurfaceBand(Map m) => 2;
        internal static int BandOf(Map m, IntVec3 c) => c.z / Slot;
        internal static bool InGutter(Map m, IntVec3 c) => c.z % Slot >= Height;
        internal static CellRect RectOfBand(Map m, int band) => new CellRect(0, band * Slot, 300, Height);
    }
}
