// Only Unity and Verse services are substituted. The shipping layers, selection,
// source-cell lookup, triangle clipping and texture coordinates run unmodified.
using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace UnityEngine
{
    public readonly record struct Vector2(float x, float y);
    public readonly record struct Rect(float x, float y, float width, float height);
    public readonly record struct Color32(byte r, byte g, byte b, byte a)
    {
        public static Color32 Lerp(Color32 x, Color32 y, float t) =>
            new((byte)(x.r+(y.r-x.r)*t),0,0,(byte)(x.a+(y.a-x.a)*t));
    }
    public struct Color { public static Color white; }
    public static class Mathf { public static float Clamp01(float v) => Math.Clamp(v,0f,1f); }
    public class Texture { }
    public class Texture2D : Texture { }
    public class Material { public Texture2D mainTexture = new(); public Color color; }
    public class Mesh
    {
        // Unity copies vertex buffers on assignment.
        private Vector3[] positions;
        private Vector2[] texCoords;
        public Vector3[] vertices { get => positions; set => positions=(Vector3[])value.Clone(); }
        public Vector2[] uv { get => texCoords; set => texCoords=(Vector2[])value.Clone(); }
        public int[] triangles;
        public bool disposed;
        public void MarkDynamic() { }
        public void RecalculateBounds() { }
    }
    public static class Object { public static void Destroy(Mesh m) => m.disposed = true; }
    public class MaterialPropertyBlock { public void SetTexture(string name,Texture texture) { } }
}

namespace RimWorld
{
    public static class PortraitsCache
    {
        public static Texture Get(Pawn p,Vector2 size,Rot4 rot,Vector3 offset,float zoom,bool a,bool b) => new();
    }
    public static class InvisibilityUtility { public static bool IsHiddenFromPlayer(this Pawn pawn) => pawn.Hidden; }
}
namespace Verse
{
    public enum ThingCategory { Undefined, Building, Item, Plant }
    public enum DrawerType { None, MapMeshOnly, RealtimeOnly }
    public class DefModExtension { }
    public static class BaseContent { public static Texture2D WhiteTex = new(); }
    public static class ShaderDatabase { public static object Cutout = new(); }
    public static class MaterialPool
    {
        public static Material Terrain = new();
        public static Material MatFrom(Texture2D texture,object shader,Color color) => Terrain;
    }
    public enum PawnDrawMode { BodyAndHead }
    public class PawnTextureAtlasFrameSet
    {
        public bool[] isDirty = { false };
        public Rect[] uvRects = { new(.5f,.5f,.25f,.25f) };
        public Texture atlas = new();
        public int GetIndex(Rot4 rotation,PawnDrawMode mode) => 0;
    }
    public static class GlobalTextureAtlasManager
    {
        public static PawnTextureAtlasFrameSet Cache;
        public static bool TryGetPawnFrameSet(Pawn pawn,out PawnTextureAtlasFrameSet frames,out bool fresh,bool create)
        {
            frames = Cache;
            fresh = false;
            return frames!=null;
        }
    }
    public class SectionLayer_ThingsGeneral : SectionLayer { public SectionLayer_ThingsGeneral(Section s) : base(s) { } }
    public class TerrainGrid
    {
        public object TerrainAt(IntVec3 c) => this;
        public Color ColorAt(IntVec3 c) => Color.white;
        public Material GetMaterial(object floor,bool polluted,Color color) => MaterialPool.Terrain;
    }
    public class ThingGrid
    {
        readonly Dictionary<IntVec3,List<Thing>> cells = new();
        public List<Thing> ThingsListAtFast(IntVec3 c)
        {
            if (!cells.TryGetValue(c, out var contents)) cells.Add(c,contents=new());
            return contents;
        }
    }
    public class Graphic
    {
        public readonly Material mat = new();
        public int prints;
        public Graphic GetShadowlessGraphic() => this;
        public void Print(SectionLayer layer,Thing t,float rotation)
        {
            var sub=layer.GetSubMesh(mat);
            prints++;
            int n=sub.verts.Count;
            for(int i=0;i<4;i++)
            {
                float u=i>=2?1:0, v=i==1||i==2?1:0;
                sub.verts.Add(t.DrawPos+new Vector3(2*u-1,0,v-.5f));
                sub.uvs.Add(new Vector3(u,v,1));
                sub.colors.Add(new Color32((byte)(u*200),0,0,255));
            }
            sub.tris.AddRange(new[] { n,n+1,n+2,n,n+2,n+3 });
        }
    }
}
