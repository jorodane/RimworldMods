using UnityEngine;
using Verse;

namespace RoofsOnRoofs
{
    // Window contents occupy the space between the previous roof's trim
    // and this floor's facade. Never edit the meshes of either roof.
    internal readonly struct WindowPane
    {
        internal readonly IntVec3 source;
        internal readonly Vector3 shift;
        internal WindowPane(IntVec3 source, Vector3 shift)
        {
            this.source = source;
            this.shift = shift;
        }

        internal float Depth(float fraction)
        {
            float front = AltitudeLayer.PawnUnused.AltitudeFor();
            float step = AltitudeLayer.PawnState.AltitudeFor() - front;
            return front + shift.y - step * (.38f - .33f * fraction);
        }
    }

    // Intersect printed triangles in source-map coordinates. A sprite can
    // straddle any number of panes, even on opposite sides of a section.
    internal sealed class WindowClip
    {
        internal struct Vertex
        {
            internal Vector3 pos, uv;
            internal Color32 color;

            internal Vertex(Vector3 pos, Vector3 uv, Color32 color)
            {
                this.pos = pos;
                this.uv = uv;
                this.color = color;
            }

            public static Vertex Between(Vertex a, Vertex b, float t) =>
                new Vertex(Vector3.LerpUnclamped(a.pos, b.pos, t),
                    Vector3.LerpUnclamped(a.uv, b.uv, t), Color32.Lerp(a.color, b.color, t));
        }

        // One edge adds at most one vertex to a convex polygon.
        readonly Vertex[] a = new Vertex[8], b = new Vertex[8];

        static int Clip(Vertex[] input, int count, Vertex[] output, bool horizontal, float bound, int sign)
        {
            if (count == 0) return 0;
            int n = 0;
            Vertex last = input[count - 1];
            float previous = ((horizontal ? last.pos.x : last.pos.z) - bound) * sign;
            for (int i = 0; i < count; i++)
            {
                Vertex current = input[i];
                float distance = ((horizontal ? current.pos.x : current.pos.z) - bound) * sign;
                if ((previous > 0 && distance < 0) || (previous < 0 && distance > 0))
                    output[n++] = Vertex.Between(last, current, previous / (previous - distance));
                if (distance >= 0) output[n++] = current;
                previous = distance;
                last = current;
            }
            return n;
        }

        internal int Triangle(IntVec3 cell, Vertex first, Vertex second, Vertex third)
        {
            a[0] = first;
            a[1] = second;
            a[2] = third;
            int n = Clip(a, 3, b, true, cell.x, 1);
            n = Clip(b, n, a, true, cell.x + 1, -1);
            n = Clip(a, n, b, false, cell.z, 1);
            return Clip(b, n, a, false, cell.z + 1, -1);
        }

        internal Vertex this[int index] => a[index];

        static Vertex Read(LayerSubMesh mesh, int i) => new Vertex(mesh.verts[i], mesh.uvs[i],
            i < mesh.colors.Count ? mesh.colors[i] : new Color32(255, 255, 255, 255));

        internal void Copy(LayerSubMesh mesh, MapDrawLayer target, WindowPane pane)
        {
            if (mesh.disabled || mesh.material == null || mesh.uvs.Count != mesh.verts.Count) return;
            LayerSubMesh result = null;
            float top = AltitudeLayer.PawnUnused.AltitudeFor();
            for (int i = 0; i + 2 < mesh.tris.Count; i += 3)
            {
                int n = Triangle(pane.source, Read(mesh, mesh.tris[i]), Read(mesh, mesh.tris[i + 1]),
                    Read(mesh, mesh.tris[i + 2]));
                if (n < 3) continue;
                result ??= target.GetSubMesh(mesh.material);
                int start = result.verts.Count;
                for (int j = 0; j < n; j++)
                {
                    Vertex v = a[j];
                    float h = .05f + .80f * Mathf.Clamp01(v.pos.y / top);
                    result.verts.Add(new Vector3(v.pos.x + pane.shift.x, pane.Depth(h), v.pos.z + pane.shift.z));
                    result.uvs.Add(v.uv);
                    result.colors.Add(v.color);
                    if (j < 2) continue;
                    result.tris.Add(start);
                    result.tris.Add(start + j - 1);
                    result.tris.Add(start + j);
                }
            }
        }
    }
}
