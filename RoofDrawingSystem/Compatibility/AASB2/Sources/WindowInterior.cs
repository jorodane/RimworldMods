using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RoofsOnRoofs
{
    // Owned by one AASB2 view. No additional camera, map or per-window
    // render texture. Only the occupied panes require any work.
    internal sealed class WindowInterior : IDisposable
    {
        UpperRoofVisibility owner;
        readonly HashSet<IntVec3> sources = new HashSet<IntVec3>();
        readonly HashSet<Thing> printed = new HashSet<Thing>();
        readonly WindowClip clip = new WindowClip();
        readonly WindowPawns pawns = new WindowPawns();
        SectionLayer_ThingsGeneral scratch;
        Map Map => owner.Map;

        internal WindowInterior(UpperRoofVisibility owner)
        {
            this.owner = owner;
            owner.Events.ThingSpawned += OnThing;
            owner.Events.ThingDespawned += OnThing;
            owner.Events.TerrainChanged += OnTerrain;
        }

        public void Dispose()
        {
            if (owner == null) return;
            var events = owner.Events;
            // A culled section can keep its last view until it next regenerates.
            owner = null;
            sources.Clear();
            printed.Clear();
            events.ThingSpawned -= OnThing;
            events.ThingDespawned -= OnThing;
            events.TerrainChanged -= OnTerrain;
            var layer = scratch;
            scratch = null;
            try { layer?.Dispose(); }
            finally { pawns.Dispose(); }
        }

        internal bool Empty => sources.Count == 0;
        internal void BeginLayout() => sources.Clear();
        internal void Register(IntVec3 source) => sources.Add(source);

        void OnTerrain(IntVec3 cell)
        {
            if (sources.Contains(cell)) owner.OnRoofChanged(cell);
        }

        static bool StaticProp(Thing thing) => !(thing is Building_Roof) &&
            (thing.def.category == ThingCategory.Building || thing.def.category == ThingCategory.Item ||
             thing.def.category == ThingCategory.Plant) && thing.def.drawerType != DrawerType.None;

        void OnThing(Thing thing)
        {
            if (sources.Count == 0 || thing == null || !StaticProp(thing)) return;
            foreach (IntVec3 cell in thing.OccupiedRect().ExpandedBy(1)) OnTerrain(cell);
        }

        internal void PrintRoom(MapDrawLayer output, WindowPane pane)
        {
            var cell = pane.source;
            var terrain = Map.terrainGrid.TerrainAt(cell);
            if (terrain == null) return;
            var floor = Map.terrainGrid.GetMaterial(terrain, false, Map.terrainGrid.ColorAt(cell));
            if (floor?.mainTexture is Texture2D texture)
                PrintFloor(output.GetSubMesh(MaterialPool.MatFrom(texture, ShaderDatabase.Cutout, floor.color)), pane);

            // Include neighbouring anchors for off-centre props. For large
            // furniture the thing grid reports the same object in several cells.
            printed.Clear();
            foreach (var near in CellRect.CenteredOn(cell, 1).ClipInsideMap(Map))
            {
                if (near.Fogged(Map)) continue;
                var things = Map.thingGrid.ThingsListAtFast(near);
                for (int i = 0; i < things.Count; i++)
                {
                    Thing thing = things[i];
                    if (!thing.Spawned || !StaticProp(thing) || !printed.Add(thing) ||
                        thing.Position.Fogged(Map)) continue;
                    try
                    {
                        scratch ??= new SectionLayer_ThingsGeneral(Map.mapDrawer.SectionAt(cell));
                        foreach (var mesh in scratch.subMeshes) mesh.Clear(MeshParts.All);
                        // Retain modded Thing.Print offsets (including Free Placement System).
                        if (thing.def.drawerType == DrawerType.RealtimeOnly)
                            thing.Graphic?.GetShadowlessGraphic().Print(scratch, thing, 0f);
                        else
                            thing.Print(scratch);
                        foreach (var mesh in scratch.subMeshes)
                            if (mesh.verts.Count > 0) clip.Copy(mesh, output, pane);
                    }
                    catch (Exception error)
                    {
                        Log.WarningOnce("[RDS] Cannot display " + thing.def.defName + " in a window. " + error, 334819);
                    }
                }
            }
            printed.Clear();
            // Bound the cost of clearing scratch submeshes on heavily modded maps.
            if (scratch != null && scratch.subMeshes.Count > 64)
            {
                scratch.Dispose();
                scratch = null;
            }
        }

        static void PrintFloor(LayerSubMesh mesh, WindowPane pane)
        {
            // Continue the terrain texture across adjacent panes at the
            // original coordinates, regardless of the configured height.
            int start = mesh.verts.Count;
            float y = pane.Depth(0);
            for (int i = 0; i < 4; i++)
            {
                int x = pane.source.x + (i >= 2 ? 1 : 0);
                int z = pane.source.z + (i == 1 || i == 2 ? 1 : 0);
                mesh.verts.Add(new Vector3(x + pane.shift.x, y, z + pane.shift.z));
                mesh.uvs.Add(new Vector3(x / 8f, z / 8f, 0));
                mesh.colors.Add(new Color32(255, 255, 255, 255));
            }
            mesh.tris.Add(start);
            mesh.tris.Add(start + 1);
            mesh.tris.Add(start + 2);
            mesh.tris.Add(start);
            mesh.tris.Add(start + 2);
            mesh.tris.Add(start + 3);
        }

        internal void DrawPawns(List<WindowPane> panes) => pawns.Draw(Map, panes);
    }
}
