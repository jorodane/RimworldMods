using System;
using System.Linq;
using RoofBands;
using RoofsOnRoofs;
using Verse;
using AsAboveSoBelow;
using UnityEngine;
using Level = RoofsOnRoofs.RoofsOnRoofsGameComponent.RoofRenderLevel;
using Game = RoofsOnRoofs.RoofsOnRoofsGameComponent;

int tests = 0;
void Check(bool result, string name)
{
    if (!result) throw new Exception("FAIL " + name);
    Console.WriteLine("PASS " + name);
    tests++;
}
Console.WriteLine(typeof(HarmonyLib.Harmony).Assembly.FullName);
Check(RoofsOnRoofs_AASB2.IsActive, "patch enabled");
var m = Find.CurrentMap = new Map();
var vc = m.Component;
var gc = new Game();
void Frame() => gc.GameComponentUpdate();
Building_Roof Add(int x, int z, int band, bool wall = false, int material = 0, float y = 1f)
{
    var t = new Building_Roof() { Position = new(x, 0, z + ABBands.Slot * band), Map = m, Material = material, Altitude = y };
    t.def.replaceTags.Add(wall ? "WallSide" : "Roof");
    m.roofGrid.Roofs.Add(t.Position);
    vc.RegisterRoof(t);
    return t;
}
Vector3[] Draw(int x, int z)
{
    var layer = new SectionLayer_RoofSurface(new Section { map = m, botLeft = new(x / 17 * 17, 0, z / 17 * 17) });
    layer.Regenerate();
    return layer.subMeshes.SelectMany(mesh => mesh.verts).ToArray();
}
bool At(Vector3[] pts, int x, int z, float y = 1f) => pts.Contains(new Vector3(x + .5f, y, z + .5f));
var wall = Add(5, 15, 2, true);
var wall2 = Add(5, 16, 2, true);
var high = Add(5, 15, 3, true);
var top = Add(5, 15, 4, false, 0, 4f);
var trim = Add(5, 15, 4, false, 1, 5f);
trim.def.replaceTags = new() { "RoofPatch" };
var basement = Add(5, 15, 1, true);
var gutter = Add(5, 91, 3, true);
Frame();
Check(UpperRoofVisibility.Current.currentLevel == 2 && UpperRoofVisibility.Current.GetRoofFloor(wall.Position).autoHeight == 2, "nonzero surface band");
Check(At(Draw(5, 271), 5, 271), "native wall retained at last cell in section");
var a = Draw(5, 272);
Check(a.Length == 4 && At(a, 5, 272) && At(a, 5, 273) && At(a, 5, 274, 4) && At(a, 5, 274, 5), "height 90 stride 128, section boundary and linked trim");
Check(gutter.Position.z == 475 && top.Position.z == 527 && high.Position.z == 399, "physical coordinates unchanged");
vc.Hover(new CellRect(5, 274, 1, 1));
Frame();
Check(Draw(5, 272).Length == 0 && Draw(5, 271).Length == 0, "shifted cursor cutaway");
vc.Hover(null);
vc.Selected.Add(new Thing { Map = m, Position = new(5, 0, 271) });
Frame();
Check(Draw(5, 272).Length == 0, "pawn hides own and upper storeys");
vc.Selected.Clear();
Frame();
m.Fog.Add(top.Position); m.events.Fog(top.Position, true);
Frame();
Check(Draw(5, 272).Length == 2, "fog at upper source");
m.Fog.Clear(); m.events.Fog(top.Position, false);
Frame();
ABBandView.view = 3;
Frame();
a = Draw(5, 399);
Check(a.Length == 3 && At(a, 5, 399) && At(a, 5, 400, 4f) && At(a, 5, 400, 5f), "one storey above surface");
ABBandView.view = 4;
Frame();
Check(Draw(5, 527).Length == 2 && Draw(5, 272).Length == 1, "top band native, old band cleaned");
ABBandView.view = 1;
Frame();
Check(UpperRoofVisibility.Current == null && Draw(5, 143).Length == 1, "underground native");
ABBandView.view = 2;
Frame();
var bare = Add(32, 10, 3);
for (int x = 30; x <= 32; x++) m.roofGrid.Roofs.Add(new(x, 0, 266));
m.events.Roof(new(30, 0, 266));
Frame();
Check(At(Draw(32, 266), 32, 266), "upper facade over bare lower roof");
vc.Selected.Add(new Thing { Map = m, Position = new(30, 0, 266) });
Frame();
Check(!At(Draw(32, 266), 32, 266), "pawn on connected bare roof hides upper storey");
vc.Selected.Clear();
Frame();
Add(50, 89, 2, true); Add(50, 89, 3);
Frame();
Check(!At(Draw(50, 346), 50, 346), "projection cannot spill into gutter");
var designator = new Designator_StoreyHeight();
designator.DesignateSingleCell(wall.Position);
Find.WindowStack.Last().choices[7].Action();
Frame();
Check(wall2.GetRoofHeight() == 6 && At(Draw(5, 277), 5, 277) && At(Draw(5, 278), 5, 278, 4), "manual rise 6");
Scribe.mode = LoadSaveMode.Saving; wall.ExposeData();
var clone = new Building_Roof();
Scribe.mode = LoadSaveMode.LoadingVars; clone.ExposeData(); Scribe.mode = LoadSaveMode.None;
Check(clone.GetRoofHeight() == 6, "manual height roundtrip");
designator.DesignateSingleCell(wall.Position); Find.WindowStack.Last().choices[0].Action();
Frame();
Check(At(Draw(5, 274), 5, 274, 4f), "automatic reset");
m.mapDrawer.affected.Clear();
for (int i = 0; i < 500; i++) Frame();
Check(!m.mapDrawer.affected.Any(), "500 idle frames without mesh dirties");
Game.RenderLevel = Level.Must;
Frame();
Check(Draw(5, 272).Length == 1, "roof editing uses original");
Game.RenderLevel = Level.Not;
Frame();
Check(Draw(5, 272).Length == 0, "roof display off");
Game.RenderLevel = Level.Need;
Frame();
vc.MapRemoved();
Check(UpperRoofVisibility.Current == null, "map detached");
Find.CurrentMap = m = new Map(); vc = m.Component;
ABBands.Height = 127;
Add(7, 15, 2, true); Add(7, 15, 3);
Frame();
Check(At(Draw(7, 400), 7, 400), "height 127 stride 192");


// Continuous walls, independent buildings, and two lower wings under one roof.
Find.CurrentMap = m = new Map();
vc = m.Component;
ABBands.Height = 90;
for (int x = 1; x <= 5; x++)
{
    Add(x, 10, 2, true);
    Add(x, 11, 2, true);
}
var decoration = Add(1, 12, 2);
decoration.def.replaceTags = new() { "WallSidePatch" };
var cottage = Add(9, 10, 2, true);
Add(9, 10, 3, false, 0, 3f);
Add(1, 10, 3, false, 0, 4f);
var wing = Add(15, 10, 2, true);
var rightWing = Add(17, 10, 2, true);
for (int x = 15; x <= 17; x++) Add(x, 10, 3, false, 0, 6f);
Frame();

UpperRoofVisibility.RoofFloor Floor(Building_Roof roof) => UpperRoofVisibility.Current.GetRoofFloor(roof.Position);
void ChangeHeight(Building_Roof roof, int wantHeight)
{
    designator.DesignateSingleCell(roof.Position);
    Find.WindowStack.Last().choices[wantHeight + 1].Action();
    Frame();
}
Check(Floor(decoration).Height == 2, "wall width and decorative trim do not add height");
Check(Floor(cottage) != Floor(decoration), "distinct buildings retain their own rise");
ChangeHeight(cottage, 0);
Check(At(Draw(9, 266), 9, 266, 3f) && !At(Draw(9, 266), 9, 266), "zero rise covers only the lower tile");
Check(At(Draw(1, 268), 1, 268, 4f), "neighbouring roof offset unchanged");
ChangeHeight(wing, 3);
ChangeHeight(rightWing, 2);
Check(Enumerable.Range(15, 3).All(x => At(Draw(x, 269), x, 269, 6f)), "bridged wings use the same rise");
vc.Selected.Add(wing);
Frame();
Check(!At(Draw(16, 269), 16, 269, 6f) && At(Draw(9, 266), 9, 266, 3f), "only the selected building is cut away");
vc.Selected.Add(cottage);
Frame();
Check(!At(Draw(9, 266), 9, 266, 3f), "multiple selections");
vc.Selected.Clear();
Frame();
Check(At(Draw(16, 269), 16, 269, 6f) && At(Draw(9, 266), 9, 266, 3f), "clear selection restores both buildings");
m.Fog.Add(new IntVec3(9, 0, 266));
Check(!At(Draw(9, 266), 9, 266, 3f), "target fog hides the projection");
m.Fog.Clear();
vc.Hover(new CellRect(0, 267, 3, 2));
Frame();
m.mapDrawer.affected.Clear();
vc.Hover(new CellRect(1, 266, 1, 1));
Frame();
Check(!m.mapDrawer.affected.Any(), "moving within one footprint does not redraw");
vc.Hover(null);
Frame();
m.mapDrawer.affected.Clear();
wing.SetBrightness(2);
Frame();
Check(m.mapDrawer.affected.Any(), "recolour invalidates projection");
vc.UnregisterRoof(wing);
Frame();
Check(At(Draw(16, 268), 16, 268, 6f), "removal recomputes the common height");
designator.DesignateSingleCell(cottage.Position);
var staleOption = Find.WindowStack.Last().choices[12];
ABBandView.view = 3;
Frame();
staleOption.Action();
Check(cottage.GetRoofHeight() == 0, "a menu from another storey cannot change the height");
ABBands.Enabled = false;
Frame();
Check(!designator.Visible && UpperRoofVisibility.Current == null, "ordinary maps use native rendering");
Console.WriteLine($"{tests} simulations passed");
LoadFolders.CheckPackage();
