using System.Collections.Generic;
using System;
using System.Linq;
using RoofsOnRoofs;
using Verse;
#if NO_AASB
using UnloadedFloorApi;
#else
using AsAboveSoBelow;
#endif
using UnityEngine;
using Core = RoofsOnRoofs.RoofsOnRoofsGameComponent;

int tests = 0;
void Check(bool result, string name)
{
    if (!result) throw new Exception("FAIL " + name);
    Console.WriteLine("PASS " + name);
    tests++;
}
Console.WriteLine(typeof(HarmonyLib.Harmony).Assembly.FullName);
ModsConfig.Legacy = args.Contains("legacy");
var gc = Current.Game.Component = new Core(Current.Game);
Core.ShowRoof = true;
var m = Find.CurrentMap = new Map();
var vc = m.Component;
var selected = Find.Selector.SelectedObjectsListForReading;
var designator = new Designator_StoreyHeight();
void Hover(CellRect? rect)
{
    UI.Cell = rect.HasValue ? new IntVec3(rect.Value.minX, 0, rect.Value.minZ) : new IntVec3(-1, 0, -1);
    Find.DesignatorManager.SelectedDesignator = rect.HasValue
        ? new Designator_Place { PlacingDef = new BuildableDef { Size = rect.Value } }
        : null;
}
void Frame() { UnityEngine.Time.frameCount++; gc.GameComponentUpdate(); }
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
float Step() => 2f * (AltitudeLayer.PawnState.AltitudeFor() - AltitudeLayer.PawnUnused.AltitudeFor());
bool At(Vector3[] pts, int x, int z, float y = 1f, int levels = 0) =>
    pts.Any(p => p.x == x + .5f && p.z == z + .5f && Math.Abs(p.y - (y + Step() * levels)) < .0001f);
Frame();
#if NO_AASB
string expectedStatus = "RDSAB_Missing";
#elif INCOMPLETE_AASB
string expectedStatus = "RDSAB_Failed";
#else
string expectedStatus = ModsConfig.Legacy ? "RDSAB_Legacy" : null;
#endif
if (expectedStatus != null)
{
    Add(5, 15, 2, true); Add(5, 15, 3);
    Frame();
    Check(!RoofsOnRoofs_AASB2.IsActive && RoofsOnRoofs_AASB2.StatusKey == expectedStatus, expectedStatus);
    Check(!designator.Visible && Draw(5, 271).Length == 1, "no duplicate menu or projection, original renderer active");
    Check(new Building_ABStairs2().GetGizmos().Count() == 1, "inactive support preserves the original gizmos");
    return;
}
Check(RoofsOnRoofs_AASB2.IsActive && RoofsOnRoofs_AASB2.StatusKey == "RDSAB_Linked", "automatic connection without package ID");
Check(designator.Visible, "storey height visible on surface");
void Reset(int view = 2, int height = 90, int count = 5)
{
    selected.Clear();
    Hover(null);
    gc.SetRoofTab(false);
    Core.ShowRoof = true;
    ABBandView.view = view;
    ABBands.Height = height;
    ABBands.Count = count;
    Find.CurrentMap = m = new Map();
    vc = m.Component;
    Frame();
}
IntVec3 Cell(int x, int z, int level = 2) => new(x, 0, z + level * ABBands.Slot);
void Bare(int x, int z, int level = 2, bool remove = false)
{
    var cell = Cell(x,z,level);
    if (remove) m.roofGrid.Roofs.Remove(cell); else m.roofGrid.Roofs.Add(cell);
    m.events.Roof(cell);
}
UpperRoofVisibility.RoofFloor Floor(Building_Roof roof) => UpperRoofVisibility.Current.GetRoofFloor(roof.Position);
void ChangeHeight(Building_Roof roof, int height)
{
    designator.DesignateSingleCell(roof.Position);
    Find.WindowStack.Last().choices[height].Action();
    Frame();
}
Building_ABStairs2 Stair(int x, int z, int level=2, string name="AB2_Stairs")
{
    var low = new Building_ABStairs2 { Map = m, Position = Cell(x,z,level) };
    var high = new Building_ABStairs2 { Map = m, Position = Cell(x,z,level+1) };
    low.def.defName = name + "Up";
    high.def.defName = name + "Down";
    low.ends.Add(high);
    high.ends.Add(low);
    return low;
}
Command_Action[] Buttons(Building_ABStairs2 stair) => stair.GetGizmos().OfType<Command_Action>().ToArray();
void Press(Building_ABStairs2 stair, int delta)
{
    var button = Buttons(stair).Single(g => g.icon == (delta > 0 ? TexButton.Plus : TexButton.Minus));
    if (button.disabledReason != null) throw new Exception("Disabled height button");
    button.action();
    Frame();
}
var wall = Add(5, 15, 2, true);
var wall2 = Add(5, 16, 2, true);
var high = Add(5, 15, 3, true, 0, 2f);
var top = Add(5, 15, 4, false, 0, 4f);
var trim = Add(5, 15, 4, false, 1, 5f);
trim.def.replaceTags = new() { "RoofPatch" };
var basement = Add(5, 15, 1, true);
var gutter = Add(5, 91, 3, true);
Frame();
Check(UpperRoofVisibility.Current.currentLevel == 2 && Floor(wall).Height == 4, "default is four even with two rows of facade");
Check(At(Draw(5, 271), 5, 271), "native wall retained at last cell in section");
var a = Draw(5, 272);
Check(a.Length == 4 && At(a, 5, 272) && At(a, 5, 275, 2, 1) && At(a, 5, 279, 4, 2) && At(a, 5, 279, 5, 2), "upper layers and trim cross the section boundary together");
Check(gutter.Position.z == 475 && top.Position.z == 527 && high.Position.z == 399, "physical coordinates unchanged");
Hover(new CellRect(5, 279, 1, 1));
Frame();
Check(Draw(5, 272).Length == 0 && Draw(5, 271).Length == 0, "shifted cursor cuts away the stack");
Hover(null);
selected.Add(new Pawn { Map = m, Position = new(5, 0, 271) });
Frame();
Check(Draw(5, 272).Length == 0, "pawn hides own and upper storeys");
selected.Clear();
Frame();
m.Fog.Add(top.Position); m.events.Fog(top.Position, true);
Frame();
Check(Draw(5, 272).Length == 2, "fog at upper source");
m.Fog.Clear(); m.events.Fog(top.Position, false);
m.Fog.Add(Cell(5,23));
Check(Draw(5,272).Length == 2, "target fog suppresses the projection");
m.Fog.Clear();
ABBandView.view = 3;
Frame();
a = Draw(5, 399);
Check(a.Length == 3 && At(a, 5, 399, 2) && At(a, 5, 403, 4f, 1) && At(a, 5, 403, 5f, 1), "one storey above surface");
ABBandView.view = 4;
Frame();
Check(Draw(5, 527).Length == 2 && Draw(5, 272).Length == 1, "top band native, old band cleaned");
ABBandView.view = 1;
Frame();
Check(UpperRoofVisibility.Current == null && Draw(5, 143).Length == 1, "underground native");
ABBandView.view = 2;
Frame();
var bare = Add(32, 10, 3);
for (int x = 30; x <= 32; x++) Bare(x,10);
Frame();
Check(At(Draw(32, 270), 32, 270, 1, 1), "upper facade over bare lower roof");
selected.Add(new Pawn { Map = m, Position = new(30, 0, 266) });
Frame();
Check(!At(Draw(32, 270), 32, 270, 1, 1), "pawn on connected bare roof hides upper storey");
selected.Clear();
Frame();
Add(50, 89, 2, true); Add(50, 89, 3);
Frame();
Check(!At(Draw(50, 349), 50, 349, 1, 1), "projection cannot spill into gutter");
ChangeHeight(wall,6);
Check(wall2.GetRoofHeight() == 6 && At(Draw(5, 277), 5, 277, 2, 1) && At(Draw(5, 281), 5, 281, 4, 2), "manual rise six then four");
Scribe.mode = LoadSaveMode.Saving; wall.ExposeData();
var clone = new Building_Roof();
Scribe.mode = LoadSaveMode.LoadingVars; clone.ExposeData(); Scribe.mode = LoadSaveMode.None;
Check(clone.GetRoofHeight() == 6, "previous per-thing height roundtrip");
ChangeHeight(wall,4);
Check(At(Draw(5, 279), 5, 279, 4f, 2), "reset to four");
m.mapDrawer.affected.Clear();
for (int i = 0; i < 500; i++) Frame();
Check(!m.mapDrawer.affected.Any(), "500 idle frames without mesh dirties");
gc.SetRoofTab(true);
Frame();
Check(designator.Visible && RoofsOnRoofs_AASB2.StatusKey == "RDSAB_Editing" && Draw(5, 272).Length == 1, "roof editing uses original with tool visible");
gc.SetRoofTab(false); Core.ShowRoof = false;
Frame();
Check(designator.Visible && RoofsOnRoofs_AASB2.StatusKey == "RDSAB_Hidden" && Draw(5, 272).Length == 0, "roof display off, tool visible");
Core.ShowRoof = true;
Frame();
vc.MapRemoved();
Check(UpperRoofVisibility.Current == null, "map detached");
Reset(height:127);
Add(7, 15, 2, true); Add(7, 15, 3);
Frame();
Check(At(Draw(7, 403), 7, 403, 1, 1), "height 127 stride 192");

// A connected U-shaped roof has different northern edges in every wing.
Reset();
var left = Add(14, 8, 2, true);
var right = Add(20, 8, 2, true);
var loft = Add(14, 8, 3, true, 1, 3f);
var loft2 = Add(20, 8, 3, true, 1, 3f);
for (int x=14; x<=20; x++) { Bare(x,8); Bare(x,8,3); }
for (int z=9; z<=17; z++)
{
    Add(14,z,2,true);
    Add(14,z,3,false,1,3f);
    if (z<=12) { Bare(20,z); Add(20,z,3,false,1,3f); }
}
var stairs = Stair(14,9);
var ladder = Stair(20,10,2,"AB2_Ladder");
var grand = Stair(16,8,2,"AB2_GrandStairs");
Frame();
Check(Floor(left)==Floor(right) && Floor(right).Height==4, "4-cell rise for uneven roof with a ten-cell facade");
Check(stairs.GetGizmos().First() == stairs.View && Buttons(stairs).Length == 2 &&
      Buttons(ladder).Length == 2 && Buttons(grand).Length == 2, "Harmony appends both commands and keeps stair and ladder originals");
Check(Buttons(stairs)[0].icon == TexButton.Plus && Buttons(stairs)[1].icon == TexButton.Minus, "distinct height icons");
selected.Add(stairs);
Frame();
Check(!At(Draw(14,264),14,264) && !At(Draw(14,268),14,268,3,1), "selecting the stair hides both storeys");
Buttons(stairs)[0].onHover();
Frame();
Check(At(Draw(14,264),14,264) && At(Draw(14,268),14,268,3,1), "plus hover shows the selected stack");
Buttons(stairs)[1].onHover();
Frame();
Check(At(Draw(14,268),14,268,3,1) && selected.Single()==stairs, "minus hover keeps selection and roof visible");
Frame();
Check(!At(Draw(14,268),14,268,3,1), "leaving the gizmo restores selection cutaway without ticking");
selected.Clear();
selected.Add(ladder);
Buttons(ladder)[0].onHover();
Core.ShowRoof = false;
Frame();
Check(Draw(14,268).Length==0, "hover respects the master roof switch");
Core.ShowRoof = true;
Buttons(ladder)[0].onHover();
Frame();
Check(At(Draw(20,268),20,268,3,1), "ladder preview across sections");
selected.Add(new Pawn { Map=m,Position=left.Position });
Buttons(ladder)[0].onHover();
Frame();
Check(!At(Draw(14,268),14,268,3,1), "other selected pawns still hide their roof");
selected.Clear();
selected.Add(stairs);
Buttons(stairs)[0].onHover();
var stale = Buttons(ladder)[0];
Press(stairs,1);
Check(At(Draw(14,269),14,269,3,1), "height click redraws the new rise while hovered");
selected.Clear();
Check(Floor(right).Height == 5 && Buttons(ladder).All(b => b.defaultLabel.EndsWith("5")), "one click changes the entire floor, including its other ladder");
stale.action(); Frame();
Check(Floor(left).Height==5, "multi-select does not apply the same height step twice");
Check(At(Draw(14,278),14,278,3,1) && At(Draw(20,273),20,273,3,1) && At(Draw(20,269),20,269,3,1), "both arms and base rise as one across section boundaries");
Press(ladder,-1);
Check(Floor(left).Height==4, "lowering a ladder updates the stairs");
ABBandView.view=3; Frame();
Press(ladder.ends[0],1);
Check(Floor(loft).Height==4 && left.GetRoofHeight()==5, "upper landing changes the span below, not the next storey");
var toFourth=Stair(14,9,3);
Press(toFourth,-1);
Check(Floor(loft2).Height==3 && right.GetRoofHeight()==5, "separate heights on successive storeys");
var oldCommand=Buttons(toFourth)[0];
ABBandView.view=2; Frame();
oldCommand.action(); Frame();
Check(loft.GetRoofHeight()==3, "stale gizmo cannot edit a different view");
var lift=Stair(14,8); lift.LinksAllLevels=true;
var orphan=Stair(14,8); orphan.ends.Clear();
Check(Buttons(lift).Length==0 && Buttons(orphan).Length==0 && Buttons(Stair(57,66)).Length==0, "no controls for elevators, disconnected stairs or empty ground");
Check(Buttons(Stair(14,8,1).ends[0]).Length==0, "no basement controls");
var opening=Stair(15,9);
Check(Buttons(opening).Length==2, "stair opening resolves its adjoining roof");
ChangeHeight(left,0);
Check(Buttons(ladder).Single(b=>b.icon==TexButton.Minus).disabledReason!=null, "zero lower bound");
ChangeHeight(right,12);
Check(Buttons(stairs).Single(b=>b.icon==TexButton.Plus).disabledReason!=null, "twelve upper bound");
Press(stairs,-1);
Check(Floor(right).Height==11, "both wings can be lowered after unification");

// Merges write back to both components and work even when not rendered.
Reset();
var west = Add(10,10,2);
var east = Add(12,10,2);
var separate=Add(15,12,2);
var upWest = Add(10,10,3,false,1,2f);
var upEast = Add(12,10,3,false,1,2f);
Frame();
ChangeHeight(west,2); ChangeHeight(east,7);
Check(At(Draw(10,268),10,268,2,1) && At(Draw(12,273),12,273,2,1), "disconnected roofs rise independently");
Core.ShowRoof=false;
Bare(11,10); Frame();
Check(Floor(west)==Floor(east) && Floor(west).Height==7 && west.GetRoofHeight()==7, "bare bridge uses maximum even with display disabled");
Bare(11,10,2,true); Frame();
Core.ShowRoof=true; Frame();
Check(Floor(west)!=Floor(east) && Floor(west).Height==7 && Floor(east).Height==7, "both halves retain merged value after splitting");
ChangeHeight(west,1);ChangeHeight(east,2);
var bridge=Add(11,10,2);
Frame();
Check(Floor(bridge).Height==2 && Floor(east).Height==2, "new bridge cannot replace a chosen low height with the default");
Press(Stair(10,10),-1);
Check(Floor(west).Height==1 && east.GetRoofHeight()==1 && bridge.GetRoofHeight()==1, "lowering a merged roof overwrites every old high value");
var neutral=Add(14,10,2); Frame();
Bare(13,10);Frame();
Check(Floor(west).Height==4 && Floor(neutral).Height==4, "existing unmodified roof contributes its actual default");
Check(Floor(separate)!=Floor(west) && Floor(separate).Height==4, "diagonal and detached roofs are separate");
ChangeHeight(west,8); Frame();
Check(Floor(separate).Height==4, "adjacent independent building unaffected");
Reset();
var a1=Add(10,10,2); var b1=Add(12,10,2);
var a2=Add(10,10,3,false,1,3f); var b2=Add(12,10,3,false,1,3f);
Bare(11,10,3);Frame();
ChangeHeight(a1,3);ChangeHeight(b1,6);
Check(At(Draw(10,272),10,272,3,1) && At(Draw(12,272),12,272,3,1), "single upper roof spanning lower wings has one continuous rise");
Check(Floor(a1).Height==3 && Floor(b1).Height==6, "distinct lower footprints do not merge merely by projection");
Bare(11,10,3,true);Frame();
Check(At(Draw(10,269),10,269,3,1) && At(Draw(12,272),12,272,3,1), "separate upper areas recover their own supports");
Reset();
Bare(9,10);Bare(10,10);
var plain=Stair(9,10);
Press(plain,1);Press(plain,1);
Check(UpperRoofVisibility.Current.GetRoofFloor(Cell(10,10)).Height==6, "height can be set before placing decorative tiles");
Scribe.mode=LoadSaveMode.Saving;vc.ExposeData();Scribe.mode=LoadSaveMode.None;
Check(Scribe_Collections.Data.Count==2, "both cells of bare footprint saved");
Reset(); Bare(9,10);Bare(10,10);
Scribe.mode=LoadSaveMode.LoadingVars;vc.ExposeData();Scribe.mode=LoadSaveMode.None;
Add(10,10,3,false,0,4f); Frame();
Check(At(Draw(10,272),10,272,4,1) && UpperRoofVisibility.Current.GetRoofFloor(Cell(9,10)).Height==6,"bare roof height survives save and load");
Bare(9,10,2,true);Bare(10,10,2,true);Frame();
Bare(9,10);Bare(10,10);Frame();
Check(UpperRoofVisibility.Current.GetRoofFloor(Cell(9,10)).Height==4, "removing a roof clears old overrides before rebuilding");
Reset();
var legacy=Add(5,6,2);legacy.SetRoofHeight(9);
var legacyB=Add(6,6,2);legacyB.SetRoofHeight(2);
Frame();
Check(Floor(legacyB).Height==9 && legacyB.GetRoofHeight()==9,"legacy conflicting heights converge to the higher saved value");

// An existing but completely undecorated roof still has the default height.
Reset();
Bare(10,10); Bare(13,10); Frame();
var plainStair=Stair(10,10);
Press(plainStair,-1); Press(plainStair,-1);
Bare(11,10); Frame();
Check(UpperRoofVisibility.Current.GetRoofFloor(Cell(11,10)).Height==2,"extending a low bare roof retains the chosen height");
Bare(12,10); Frame();
Check(UpperRoofVisibility.Current.GetRoofFloor(Cell(10,10)).Height==4,"untouched bare roof contributes four on merge");
Reset();
Bare(10,10); Bare(14,10); Frame();
Press(Stair(10,10),-1); Press(Stair(14,10),-1); Press(Stair(14,10),-1);
Bare(11,10);Bare(12,10);Bare(13,10);Frame();
Check(UpperRoofVisibility.Current.GetRoofFloor(Cell(12,10)).Height==3,"bare low roofs merge at three even over a long new bridge");

Reset();
var firstRoof=Add(5,5,2);
var diagonallyAdjacent=Add(6,6,2);
Frame();
ChangeHeight(firstRoof,9);
Check(Floor(diagonallyAdjacent).Height==4 && Buttons(Stair(4,4)).Length==0,
    "corner contact cannot join two roofs or control an unrelated diagonal roof");
Check(Buttons(Stair(6,5)).Length==0,"ambiguous openings cannot edit either roof");
var removed=Add(5,5,3);
Frame();
Check(At(Draw(5,270),5,270,1,1),"projected tile exists before removal");
vc.UnregisterRoof(removed.Position.GetRoofSection(),removed);
removed.Spawned=false;
Frame();
Check(!At(Draw(5,270),5,270,1,1) && At(Draw(5,261),5,261),"removal only clears the projected geometry");
Reset();
var baseLeft=Add(8,7,2);
var baseRight=Add(12,7,2);
for(int x=9;x<=11;x++) Bare(x,7);
var wing1=Add(8,7,3);
var wing2=Add(12,7,3);
Add(8,7,4,false,2,3);
Add(12,7,4,false,2,3);
Frame();
ABBandView.view=3;Frame();
ChangeHeight(wing1,1); ChangeHeight(wing2,7);
ABBandView.view=2;Frame();
Check(At(Draw(8,268),8,268,3,2) && At(Draw(12,274),12,274,3,2),
    "independent upper wings over a shared base retain distinct rises");
for (int x=9;x<=11;x++) Bare(x,7,3);
Frame();
Check(At(Draw(8,274),8,274,3,2) && At(Draw(12,274),12,274,3,2) && Floor(baseLeft).Height==4,
    "connecting the upper wings only unifies that floor");

// Every original quad survives an exact overlap. The only permitted change
// is a rigid translation shared by every vertex of a projected storey.
Reset(count:6);
float facadeY = AltitudeLayer.PawnUnused.AltitudeFor();
float roofY = AltitudeLayer.PawnState.AltitudeFor();
var ground = Add(12,16,2,false,0,roofY);
var mid = Add(12,16,3,true,0,facadeY);
var second = Add(12,16,4,false,0,roofY);
var upper = Add(12,16,5,true,0,facadeY);
var finial = Add(12,16,5,false,1,roofY+.2f);
finial.def.replaceTags=new(){"RoofPatch"};
var pieces = new[] { ground, mid, second, upper, finial };
foreach(var item in pieces) item.Quad=true;
foreach(var item in pieces.Take(3)) item.SetRoofHeight(0);
Frame();
var shared = new SectionLayer_RoofSurface(new Section { map=m, botLeft=Cell(12,16).GetRoofSection() });
shared.Regenerate();
Check(pieces.All(t=>t.Printed==1 && t.PrintedAt==t.Position), "all four overlapping floors print at their source coordinates exactly once");
Check(shared.subMeshes.Count==2 && shared.subMeshes[0].verts.Count==16 && shared.subMeshes[1].verts.Count==4, "no deleted lower geometry, backing planes or duplicated trim");
var heights = new[] {roofY,facadeY+Step(),roofY+2*Step(),facadeY+3*Step()};
Check(heights.Zip(heights.Skip(1),(a,b)=>a+.01f<b).All(v=>v) && roofY+.21f+3*Step()<AltitudeLayer.LightingOverlay.AltitudeFor(),
    "upper facades clear lower roofs without crossing the lighting layer");
bool Near(float a,float b) => Math.Abs(a-b)<.0001f;
bool Block(LayerSubMesh sub,float y)
{
    int first=sub.verts.FindIndex(v=>Near(v.y,y));
    return first>=0 && first%4==0 &&
        sub.verts.Skip(first).Take(4).Select(p=>(p.x,p.z)).SequenceEqual(new[] {(12f,272f),(12f,273f),(13f,273f),(13f,272f)}) &&
        Near(sub.verts[first+1].y,y+.01f) && Near(sub.verts[first+2].y,y+.01f) && Near(sub.verts[first+3].y,y) &&
        sub.uvs.Skip(first).Take(4).Select(uv=>(int)uv.x).SequenceEqual(new[] {11,23,47,59}) &&
        sub.colors.Skip(first).Take(4).Select(c=>(int)c.a).SequenceEqual(new[] {0,83,151,255}) &&
        sub.tris.Skip(first/4*6).Take(6).Select(i=>i-first).SequenceEqual(new[]{0,1,2,0,2,3});
}
Check(heights.All(h=>Block(shared.subMeshes[0],h)) && Block(shared.subMeshes[1],roofY+.2f+3*Step()),
    "preserved UVs, alpha, winding, top bias and material groups at zero rise");
m.Fog.Add(upper.Position);shared.Regenerate();
Check(shared.subMeshes[0].verts.Count==12 && shared.subMeshes[1].verts.Count==0 && Block(shared.subMeshes[0],roofY), "fog hides only the source level and preserves the rest");
m.Fog.Clear();
selected.Add(new Pawn {Map=m,Position=ground.Position}); Frame();shared.Regenerate();
Check(!shared.subMeshes.Any(mesh=>mesh.verts.Any()), "selection cuts away all four layers and trim");
selected.Clear();Frame();shared.Regenerate();
Check(shared.subMeshes[0].verts.Count==16, "clearing selection restores all layers");
gc.SetRoofTab(true);Frame();shared.Regenerate();
Check(shared.subMeshes[0].verts.Count==4 && Block(shared.subMeshes[0],roofY),"editing uses the unchanged current-floor geometry");
gc.SetRoofTab(false);Frame();
Reset();
for(int x=14;x<=22;x++)
    for(int z=11;z<=18;z++) Add(x,z,2,z<=13,0,1f);
for(int x=14;x<=22;x++)
    for(int z=x<=18?12:15;z<=(x<=18?14:16);z++) Add(x,z,3,true,0,1f);
Frame();
Vector3[] House() => (from x in new[]{14,17} from z in new[]{267,272} from p in Draw(x,z) select p).ToArray();
Check(House().Count(p=>Near(p.y,1))==72 && House().Count(p=>Near(p.y,1+Step()))==23,"all 72 lower tiles and 23 upper tiles survive at section seams");
Check(At(House(),14,272,1) && At(House(),14,272,1,1) && At(House(),22,276,1,1),"default overlap and top overhang");
ChangeHeight(UpperRoofVisibility.Current.GetRoofFloor(Cell(14,11)).cells[0].roofs[0],3);
Check(House().Length==95 && At(House(),14,271,1,1) && At(House(),22,275,1,1),"previous three-row display without culling any lower tile");
m.mapDrawer.affected.Clear();
UpperRoofVisibility.Current.GetRoofFloor(Cell(14,11)).cells[0].roofs[0].SetBrightness(2);
Frame();
Check(m.mapDrawer.affected.Any(), "recolour invalidates the display");
RimWorld.Planet.WorldRendererUtility.WorldRendered=true;Frame();
Check(!designator.Visible && UpperRoofVisibility.Current==null && House().Length==72,"world view clears projections");
RimWorld.Planet.WorldRendererUtility.WorldRendered=false;Frame();
Check(designator.Visible && House().Length==95, "returning from world view");
ABBands.Enabled=false;
Frame();
Check(!designator.Visible && UpperRoofVisibility.Current==null && House().Length==72,"ordinary maps keep the original renderer");
ABBands.Enabled=true;

// Window content is read in the upper band and clipped to the facade aperture.
Reset();
var baseTile=Add(16,8,2);
Add(17,8,2);
var paneA=Add(16,8,3,true);
var paneB=Add(17,8,3,true);
var solid=Add(18,8,3,true);
paneA.def.extension=paneB.def.extension=new RoofWindow();
Frame();
SectionLayer_WindowInterior Interior(int x,int z)
{
    var layer=new SectionLayer_WindowInterior(new Section { map=m,botLeft=Cell(x,z).GetRoofSection() });
    layer.Regenerate();
    return layer;
}
IEnumerable<Vector3> Verts(SectionLayer_WindowInterior w) => w.subMeshes.SelectMany(mesh=>mesh.verts);
var westWindow=Interior(16,12);
var eastWindow=Interior(17,12);
Check(Verts(westWindow).Count()==4 && Verts(eastWindow).Count()==4 &&
      Verts(eastWindow).All(v=>v.x>=17 && v.x<=18 && v.z>=268 && v.z<=269),
      "only marked windows project floor fragments, including section seams");
float front=AltitudeLayer.PawnUnused.AltitudeFor()+Step();
Check(Verts(westWindow).All(v=>v.y>AltitudeLayer.PawnState.AltitudeFor()+.2f && v.y<front),
      "interior remains between lower trim and upper facade");
var bed=new Thing { Map=m,Position=paneA.Position,DrawPos=new(17,5,paneA.Position.z+.5f),
    Graphic=new(),def=new() { category=ThingCategory.Building,drawerType=DrawerType.MapMeshOnly } };
foreach(var c in new[]{paneA.Position,paneB.Position}) m.thingGrid.ThingsListAtFast(c).Add(bed);
m.mapDrawer.affected.Clear();
m.events.Spawn(bed); Frame();
Check(m.mapDrawer.affected.Contains(Cell(16,12).GetRoofSection()) && m.mapDrawer.affected.Contains(Cell(17,12).GetRoofSection()),
      "furniture change redraws both window sections");
westWindow.Regenerate();
eastWindow.Regenerate();
var westHalf=westWindow.subMeshes.Single(s=>s.material==bed.Graphic.mat);
var eastHalf=eastWindow.subMeshes.Single(s=>s.material==bed.Graphic.mat);
bool Covers(LayerSubMesh m,float xMin)
{
    float area=0;
    for(int i=0;i<m.tris.Count;i+=3)
    {
        var a=m.verts[m.tris[i]];
        var b=m.verts[m.tris[i+1]];
        var c=m.verts[m.tris[i+2]];
        area+=((b.z-a.z)*(c.x-a.x)-(b.x-a.x)*(c.z-a.z))*.5f;
    }
    return Near(area,1f) && m.verts.All(v=>v.x>=xMin && v.x<=xMin+1 && v.z>=268 && v.z<=269) &&
        m.verts.Select((v,i)=>Near(m.uvs[i].x,(v.x-16)/2) && m.uvs[i].z==1 &&
         m.colors[i].a==255 && Near(m.colors[i].r,(v.x-16)*100)).All(ok=>ok);
}
Check(bed.Graphic.prints==2 && Covers(westHalf,16) && Covers(eastHalf,17),
      "two-cell bed has continuous UVs and colours with no spill, rotation or duplicate per cell");
// A free-placement prop is anchored just outside the opening but overhangs it.
var overhang=new Thing { Map=m,Position=solid.Position,DrawPos=new(18.75f,6,solid.Position.z+.5f),
    Graphic=new(),def=new() { category=ThingCategory.Building,drawerType=DrawerType.MapMeshOnly } };
m.thingGrid.ThingsListAtFast(solid.Position).Add(overhang);
eastWindow.Regenerate();
var sliver=eastWindow.subMeshes.Single(s=>s.material==overhang.Graphic.mat);
Check(sliver.verts.Count>0 && sliver.verts.All(v=>v.x>=17.75f && v.x<=18),
    "offset props outside the room are visible only where they overlap a pane");
m.thingGrid.ThingsListAtFast(solid.Position).Clear();
int staticPrintCount=bed.Graphic.prints;
var visitor=new Pawn { Map=m,Position=paneB.Position,DrawPos=new(17.25f,8,paneA.Position.z+.5f) };
m.thingGrid.ThingsListAtFast(paneB.Position).Add(visitor);
Graphics.Drawn.Clear();
westWindow.DrawLayer();eastWindow.DrawLayer();
Check(Graphics.Drawn.Count==2 && Graphics.Drawn[0].vertices.All(v=>v.x>=16 && v.x<=17 && v.y<front) &&
    Graphics.Drawn[1].vertices.All(v=>v.x>=17 && v.x<=18 && v.y<front) &&
    Near(Graphics.Drawn[0].uv[2].x,Graphics.Drawn[1].uv[1].x),
    "pawn crossing two windows is clipped on both sides and below the frame");
visitor.Hidden=true;
Graphics.Drawn.Clear();westWindow.DrawLayer();
Check(Graphics.Drawn.Count==0,"hidden pawns do not appear");
visitor.Hidden=false;
visitor.DrawPos=new(17.75f,8,paneA.Position.z+.5f);
GlobalTextureAtlasManager.Cache=new();
Frame();westWindow.DrawLayer();
var animated=Graphics.Drawn.Single();
Check(Near(animated.vertices[0].x,16.75f) && Near(animated.uv[0].x,.5f) && bed.Graphic.prints==staticPrintCount,
      "world atlas updates moving pawn without rebuilding furniture");
GlobalTextureAtlasManager.Cache=null;
m.Fog.Add(paneA.Position);m.events.Fog(paneA.Position,true);Frame();westWindow.Regenerate();
Check(!Verts(westWindow).Any(),"window does not expose fogged source terrain");
m.Fog.Clear();m.Fog.Add(Cell(16,12));westWindow.Regenerate();
Check(!Verts(westWindow).Any(),"window does not expose terrain through target fog");
m.Fog.Clear();m.events.Fog(paneA.Position,false);
m.mapDrawer.affected.Clear();m.events.Terrain(paneA.Position);Frame();
Check(m.mapDrawer.affected.Contains(Cell(16,12).GetRoofSection()),"floor update invalidates projected section");
selected.Add(new Pawn { Map=m, Position=baseTile.Position });Frame();westWindow.Regenerate();
Check(!Verts(westWindow).Any(),"cutting away the stack also cuts away window contents");
selected.Clear();Frame();
ChangeHeight(baseTile,6);westWindow.Regenerate();
Check(Verts(westWindow).Any() && Verts(westWindow).All(v=>v.z>=270 && v.z<=271) && bed.Position==Cell(16,8,3),
    "height changes move the entire window without moving the real bed");
m.thingGrid.ThingsListAtFast(paneA.Position).Clear();m.thingGrid.ThingsListAtFast(paneB.Position).Clear();
m.mapDrawer.affected.Clear();m.events.Despawn(bed);Frame();westWindow.Regenerate();
Check(m.mapDrawer.affected.Contains(Cell(16,14).GetRoofSection()) && Verts(westWindow).Count()==4,
      "removing furniture leaves the real floor in the window");
gc.SetRoofTab(true);Frame();westWindow.Regenerate();
Check(!Verts(westWindow).Any(), "roof editing retains native local view");
gc.SetRoofTab(false); ABBandView.view=3; Frame();
Check(animated.disposed && !Verts(Interior(16,8)).Any() && UpperRoofVisibility.Current.Windows==null,
      "switching storey discards window resources and never projects the current room twice");

Reset();
var testBase=Add(36,10,2);
var movingWindow=Add(36,10,3,true);
movingWindow.def.extension=new RoofWindow();
Frame();
Check(Verts(Interior(36,14)).Count()==4,"a window can be placed on a previously undecorated storey");
vc.UnregisterRoof(movingWindow.Position.GetRoofSection(),movingWindow);
Frame();
Check(UpperRoofVisibility.Current.Windows==null && m.events.Listeners==4 && !Verts(Interior(36,14)).Any(),
    "removing the last upper window releases its event subscriptions");
Reset();
var door = Add(12,8,2);
var covering=Add(12,8,3);
var station=Stair(12,8);
Frame();selected.Add(station);
RoofsOnRoofsSettings.TrackMousePosition=true;
UI.Cell=door.Position;
Buttons(station)[1].onHover();
Frame();
Check(At(Draw(12,268),12,268,1f,1),"map cursor behind the height gizmo does not hide the roof");
RoofsOnRoofsSettings.TrackMousePosition=false;
var oldHover=Buttons(station)[0];
ABBandView.view=3;Frame();selected.Clear();selected.Add(station.ends[0]);
oldHover.onHover();
Frame();
Check(!At(Draw(12,392),12,392),"old hover cannot unhide an unrelated floor");
Buttons(station.ends[0])[0].onHover();
Frame();
Check(At(Draw(12,392),12,392),"upper landing previews the current floor");

// A new game's first update can run after the previous map lost its event
// source and drawer, but before the previous view received MapRemoved.
void WindowHouse()
{
    Add(16,8,2);
    Add(16,8,3,true).def.extension=new RoofWindow();
    Frame();
}
bool WindowVisible(int rise=4) => At(Draw(16,264+rise),16,264+rise,1,1) &&
    Verts(Interior(16,8+rise)).Count()==4 && m.events.Listeners==7;
Reset();
WindowHouse();
Check(WindowVisible(), "window view subscribed before reload");
var retiredView=UpperRoofVisibility.Current;
var retiredWindow=retiredView.Windows;
var retiredEvents=m.events;
int warningsBefore=Log.Warnings;
m.Disposed=true;
m.events=null;
m.mapDrawer=null;
Current.Game=new Game();
gc=Current.Game.Component=new Core(Current.Game);
Reset();
Check(RoofsOnRoofs_AASB2.IsActive && UpperRoofVisibility.Current?.Map==m && retiredEvents.Listeners==1,
    "first update after reload detaches the retired view even when its map events are gone");
WindowHouse();
retiredWindow.Dispose();
retiredView.Visibility.MapRemoved();
Check(retiredView.Windows==null && retiredEvents.Listeners==0 && WindowVisible(),
    "late map removal and repeated window cleanup leave the new game intact");
for(int i=0;i<500;i++) Frame();
Check(WindowVisible() && RoofsOnRoofs_AASB2.StatusKey=="RDSAB_Linked" && Log.Warnings==warningsBefore,
    "upper roof and interior remain visible for 500 frames after reloading");

var replaced=m.events;
m.events=new MapEvents();
Frame();
Check(replaced.Listeners==0 && WindowVisible(),"event replacement rebinds each handler exactly once");
var disconnected=m.events;
m.events=null;
Frame();
Check(disconnected.Listeners==0 && UpperRoofVisibility.Current==null && RoofsOnRoofs_AASB2.IsActive,
    "an unready map releases its view without disabling support");
m.events=disconnected;
Frame();
Check(WindowVisible() && Log.Warnings==warningsBefore,"the view returns as soon as the map is ready");
for(int i=0;i<20;i++) { ABBandView.view=3; Frame(); ABBandView.view=2; Frame(); }
Check(WindowVisible(),"repeated floor changes do not accumulate callbacks");
ABBandView.view=3;
Frame();
var noWindowEvents=m.events;
m.events=null;
m.Disposed=true;
m.mapDrawer=null;
vc.MapRemoved();
Frame();
Check(noWindowEvents.Listeners==0 && UpperRoofVisibility.Current==null && Log.Warnings==warningsBefore,
    "map removal without windows also tolerates a missing event source and drawer");

// Runtime failures must keep the floor API and stair patch installed.
Reset();
WindowHouse();
var support=UpperRoofVisibility.Current.GetRoofFloor(Cell(16,8));
support.SetRoofHeight(6);
Frame();
var banded=RoofsOnRoofs_AASB2.HasFloors;
int attempts=0;
RoofsOnRoofs_AASB2.HasFloors=_=>{ attempts++; throw new InvalidOperationException("simulated floor API fault"); };
Frame();
Check(RoofsOnRoofs_AASB2.IsActive && !designator.Visible && UpperRoofVisibility.Current==null &&
    m.events.Listeners==1 && Draw(16,264).Length==1 && !Verts(Interior(16,14)).Any(),
    "fault releases only this view and leaves native roofs visible");
for(int i=0;i<119;i++) Frame();
Check(attempts==2 && Log.Warnings==warningsBefore+1,"persistent fault retries once per 60 frames without log spam");
RoofsOnRoofs_AASB2.HasFloors=banded;
Frame();
Check(WindowVisible(6) && designator.Visible && Buttons(Stair(16,8)).Length==2,
    "automatic retry restores the window, custom height and a single pair of stair controls");

var bandOf=RoofsOnRoofs_AASB2.GetFloor;
RoofsOnRoofs_AASB2.GetFloor=(_,_)=>throw new InvalidOperationException("simulated height lookup fault");
_ = designator.CanDesignateCell(Cell(16,8));
RoofsOnRoofs_AASB2.GetFloor=bandOf;
Check(UpperRoofVisibility.Current==null && RoofsOnRoofs_AASB2.IsActive,
    "a failed height lookup leaves the integration active");
Reset();
WindowHouse();
Check(WindowVisible(),"failure on another map does not delay this map");
var badRoof=Add(17,8,3,material:-1);
Frame();
Draw(17,268);
Check(UpperRoofVisibility.Current==null && RoofsOnRoofs_AASB2.IsActive,"a section print failure only resets the view");
badRoof.Material=0;
for(int i=0;i<60;i++) Frame();
Check(WindowVisible() && At(Draw(17,268),17,268,1,1),"a failed section can be drawn again without a restart");

var currentBand=RoofsOnRoofs_AASB2.GetCurrentFloor;
Buttons(Stair(16,8))[0].onHover();
RoofsOnRoofs_AASB2.GetCurrentFloor=_=>throw new InvalidOperationException("simulated preview failure");
Frame();
RoofsOnRoofs_AASB2.GetCurrentFloor=currentBand;
Check(UpperRoofVisibility.Current==null && RoofsOnRoofs_AASB2.IsActive,"preview failure before map update is recoverable");
for(int i=0;i<60;i++) Frame();
Check(WindowVisible(),"hover failure clears without another hover");

var warn=Log.WarningOnce;
int warningKey=0;
Log.WarningOnce=(_,key)=>warningKey=key;
RoofsOnRoofs_AASB2.GetFloor=(_,_)=>throw new InvalidOperationException("simulated bad stair");
var badStair=Stair(16,8);
Check(Buttons(badStair).Length==0 && warningKey==334822 && WindowVisible(),
    "an invalid stair does not take down the entire view");
RoofsOnRoofs_AASB2.GetFloor=bandOf;
Check(Buttons(badStair).Length==2,"stair commands return when the stair is ready");
var furniture=new Thing { Map=m,Position=Cell(16,8,3),Graphic=new(),
    def=new() { category=ThingCategory.Building,drawerType=DrawerType.MapMeshOnly } };
m.thingGrid.ThingsListAtFast(furniture.Position).Add(furniture);
Interior(16,12);
var previousEvents=m.events;
MapDrawLayer.ThrowOnDispose=true;
Reset();
MapDrawLayer.ThrowOnDispose=false;
Log.WarningOnce=warn;
WindowHouse();
Check(warningKey==334821 && previousEvents.Listeners==1 && WindowVisible(),
    "expired window graphics do not block the next map or retain view callbacks");
Console.WriteLine($"{tests} simulations passed");
LoadFolders.CheckPackage();
