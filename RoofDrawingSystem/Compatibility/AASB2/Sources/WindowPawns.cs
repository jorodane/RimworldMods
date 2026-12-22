using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace RoofsOnRoofs
{
    // One clipped quad per visible pawn/pane pair. Unity defers DrawMesh,
    // so each quad must retain its own vertices until the next frame.
    internal sealed class WindowPawns : IDisposable
    {
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly Vector3[] positions = new Vector3[4];
        readonly Vector2[] uvs = new Vector2[4];
        static readonly int[] triangles = { 0, 1, 2, 0, 2, 3 };
        MaterialPropertyBlock properties;
        int frame = -1, used;

        internal void Draw(Map map, List<WindowPane> panes)
        {
            if (frame != Time.frameCount)
            {
                frame = Time.frameCount;
                used = 0;
            }
            foreach (var pane in panes)
            {
                if (pane.source.Fogged(map)) continue;
                foreach (var near in CellRect.CenteredOn(pane.source, 1).ClipInsideMap(map))
                {
                    var things = map.thingGrid.ThingsListAtFast(near);
                    for (int i = 0; i < things.Count; i++)
                    {
                        if (!(things[i] is Pawn pawn) || !pawn.Spawned || pawn.Position != near ||
                            near.Fogged(map) || pawn.IsHiddenFromPlayer()) continue;
                        try { DrawPawn(pane, pawn); }
                        catch (Exception error)
                        {
                            Log.WarningOnce("[RDS] Could not draw pawn in window. " + error, 334820);
                        }
                    }
                }
            }
        }

        void DrawPawn(WindowPane pane, Pawn pawn)
        {
            Vector3 center = pawn.DrawPos;
            const float halfSize = 1f;
            float left = Math.Max(pane.source.x, center.x - halfSize);
            float right = Math.Min(pane.source.x + 1, center.x + halfSize);
            float bottom = Math.Max(pane.source.z, center.z - halfSize);
            float top = Math.Min(pane.source.z + 1, center.z + halfSize);
            if (left >= right || bottom >= top) return;
            Rect uv = new Rect(0, 0, 1, 1);
            Texture texture = null;
            Rot4 facing = pawn.Rotation;
            if (GlobalTextureAtlasManager.TryGetPawnFrameSet(pawn, out var frames, out _, false))
            {
                int index = frames.GetIndex(facing, PawnDrawMode.BodyAndHead);
                if (!frames.isDirty[index])
                {
                    uv = frames.uvRects[index];
                    texture = frames.atlas;
                }
            }
            // A pawn on an offscreen band may not yet have a world atlas entry.
            if (texture == null)
            {
                uv = new Rect(0, 0, 1, 1);
                texture = PortraitsCache.Get(pawn, new Vector2(128, 128), facing, default, 1f, false, false);
            }
            if (texture == null) return;

            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? left : right;
                float z = i == 1 || i == 2 ? top : bottom;
                positions[i] = new Vector3(x + pane.shift.x, pane.Depth(1), z + pane.shift.z);
                uvs[i] = new Vector2(uv.x + uv.width * (.5f + (x - center.x) / (2 * halfSize)),
                    uv.y + uv.height * (.5f + (z - center.z) / (2 * halfSize)));
            }
            if (used == meshes.Count)
            {
                var quad = new Mesh();
                quad.MarkDynamic();
                quad.vertices = positions;
                quad.triangles = triangles;
                meshes.Add(quad);
            }
            else meshes[used].vertices = positions;
            Mesh mesh = meshes[used++];
            mesh.uv = uvs;
            mesh.RecalculateBounds();
            properties ??= new MaterialPropertyBlock();
            properties.SetTexture("_MainTex", texture);
            Graphics.DrawMesh(mesh, Matrix4x4.identity, MaterialPool.MatFrom(BaseContent.WhiteTex, ShaderDatabase.Cutout, Color.white),
                0, null, 0, properties, castShadows: false, receiveShadows: false);
        }

        public void Dispose()
        {
            foreach (var mesh in meshes) UnityEngine.Object.Destroy(mesh);
            meshes.Clear();
        }
    }
}
