using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RoofsOnRoofs
{
    // Opt in through an inherited def. The roof's own graphic and its link
    // flags remain entirely under the asset pack's control.
    public sealed class RoofWindow : DefModExtension { }

    public sealed class SectionLayer_WindowInterior : SectionLayer
    {
        List<WindowPane> panes;
        WindowInterior interior;

        public SectionLayer_WindowInterior(Section section) : base(section)
        {
            relevantChangeTypes = (ulong)MapMeshFlagDefOf.Things | (ulong)MapMeshFlagDefOf.FogOfWar;
        }

        public override void Regenerate()
        {
            if (panes != null)
            {
                ClearSubMeshes(MeshParts.All);
                panes.Clear();
                interior = null;
            }
            var view = UpperRoofVisibility.Current;
            if (view == null || view.Map != Map || view.Windows == null ||
                !view.TryGetLayers(section.botLeft, out var layers)) return;
            try
            {
                foreach (var layer in layers)
                {
                    if (layer.group.isHidden || layer.windows == null) continue;
                    foreach (var window in layer.windows)
                    {
                        IntVec3 source = window.Position;
                        if (!window.Spawned || !window.VisibleOnMap || source.Fogged(Map) ||
                            (source + layer.offset).Fogged(Map)) continue;
                        var pane = new WindowPane(source, layer.Translation);
                        interior = view.Windows;
                        (panes ??= new List<WindowPane>()).Add(pane);
                        interior.PrintRoom(this, pane);
                    }
                }
                if (interior != null) FinalizeMesh(MeshParts.All);
            }
            catch (Exception error)
            {
                interior = null;
                Log.WarningOnce("[RDS] Window interior unavailable in this section. " + error, 334818);
            }
        }

        public override void DrawLayer()
        {
            if (interior == null || !DebugViewSettings.drawThingsPrinted ||
                UpperRoofVisibility.Current?.Windows != interior ||
                RoofsOnRoofsGameComponent.RenderLevel != RoofsOnRoofsGameComponent.RoofRenderLevel.Need) return;
            foreach (LayerSubMesh mesh in subMeshes)
                if (mesh.finalized && !mesh.disabled)
                    Graphics.DrawMesh(mesh.mesh, Matrix4x4.identity, mesh.material, mesh.renderLayer, null, 0,
                        null, castShadows: false, receiveShadows: false);
            interior.DrawPawns(panes);
        }
    }
}
