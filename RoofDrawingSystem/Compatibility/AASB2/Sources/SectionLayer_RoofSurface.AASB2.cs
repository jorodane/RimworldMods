using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace RoofsOnRoofs
{
    public sealed partial class SectionLayer_RoofSurface
    {
        bool TryDrawUpperRoofs()
        {
            UpperRoofVisibility current = UpperRoofVisibility.Current;
            if (current == null || current.Map != section.map ||
                RoofsOnRoofsGameComponent.RenderLevel != RoofsOnRoofsGameComponent.RoofRenderLevel.Need) return false;
            try
            {
                if (!current.TryGetLayers(section.botLeft, out var layers)) return false;
                PrintCurrentFloor(current);
                int count = 0;
                var starts = new Dictionary<LayerSubMesh, int>();
                foreach (var layer in layers)
                {
                    if (layer.group.isHidden) continue;
                    starts.Clear();
                    foreach (var mesh in subMeshes) starts.Add(mesh, mesh.verts.Count);

                    // Leave all existing geometry in place. Print at the source so
                    // the original graphic decides links, cutouts and materials.
                    foreach (var cell in layer.cells)
                    {
                        if (cell.originCell.Fogged(Map) || (cell.originCell + layer.offset).Fogged(Map)) continue;
                        foreach (Building_Roof roof in cell.roofs)
                            PrintRoof(roof, layer.offset);
                        count++;
                    }
                    TranslateLayer(starts, layer.Translation);
                }
                FinalizeMesh(MeshParts.All);
                RoofsOnRoofs_AASB2.ReportProjection(current.currentLevel, count);
                return true;
            }
            catch (Exception error)
            {
                current.Visibility.ResetUpperRoofs(error);
                return false;
            }
        }

        // One rigid translation per floor. Keep Verse's shared submeshes,
        // UVs, winding, vertex colours, and relative depths intact.
        void TranslateLayer(Dictionary<LayerSubMesh, int> starts, Vector3 translation)
        {
            foreach (var mesh in subMeshes)
            {
                starts.TryGetValue(mesh, out int first);
                for (int i = first; i < mesh.verts.Count; i++) mesh.verts[i] += translation;
            }
        }
    }
}
