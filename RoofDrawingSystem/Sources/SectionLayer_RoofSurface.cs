using RimWorld;
using UnityEngine;
using Verse;

namespace RoofsOnRoofs
{
    public sealed partial class SectionLayer_RoofSurface : SectionLayer
    {
        private CellRect bounds;

        public SectionLayer_RoofSurface(Section section) : base(section)
        {
            relevantChangeTypes = (ulong)MapMeshFlagDefOf.Things | (ulong)MapMeshFlagDefOf.FogOfWar;
        }

        public override void Regenerate()
        {
            if (TryDrawUpperRoofs()) return;
            PrintCurrentFloor(null);
            FinalizeMesh(MeshParts.All);
        }

        private void PrintCurrentFloor(UpperRoofVisibility projection)
        {
            ClearSubMeshes(MeshParts.All);
            bounds = section.CellRect;
            var roofs = Map.GetComponent<MapComponent_RoofVisibility>()?.RoofsInSection(section.botLeft);
            if (roofs == null) return;

            foreach (Building_Roof roof in roofs)
                if (projection?.IsCutAway(roof.Position) != true)
                    PrintRoof(roof, default);
        }

        private void PrintRoof(Building_Roof roof, IntVec3 offset)
        {
            if (!roof.Spawned || !roof.VisibleOnMap) return;
            roof.Print(this);
            bounds = bounds.Encapsulate(roof.OccupiedDrawRect().MovedBy(offset));
        }

        public override CellRect GetBoundaryRect() => bounds;

        public override void DrawLayer()
        {
            if (!DebugViewSettings.drawThingsPrinted) return;

            // Keep the original materials, altitude and queue for the game's lighting and overlays.
            foreach (LayerSubMesh mesh in subMeshes)
                if (mesh.finalized && !mesh.disabled)
                    Graphics.DrawMesh(mesh.mesh, Matrix4x4.identity, mesh.material, mesh.renderLayer, null, 0,
                        null, castShadows: false, receiveShadows: false);
        }
    }
}
