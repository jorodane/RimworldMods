using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Reflection;
using Verse;

namespace RoofsOnRoofs
{
    internal static class StairHeightCommands
    {
        static PropertyInfo counterparts;
        static PropertyInfo linksAllLevels;

        public static void Install(Assembly assembly)
        {
            try
            {
                Type type = assembly.GetType("AsAboveSoBelow.Building_ABStairs2");
                var target = type?.GetMethod("GetGizmos", BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                counterparts = type?.GetProperty("Counterparts");
                linksAllLevels = type?.GetProperty("LinksAllLevels");
                if (target == null || counterparts == null || linksAllLevels == null ||
                    target.ReturnType != typeof(IEnumerable<Gizmo>))
                    throw new MissingMethodException("Building_ABStairs2.GetGizmos");
                new Harmony("bammalting.roofdrawingsystem.stairheight").Patch(target,
                    postfix: new HarmonyMethod(typeof(StairHeightCommands), nameof(AddCommands)));
            }
            catch (Exception error)
            {
                Log.Warning("[RDS+AASB2] Stair controls unavailable. Use the roof height tool. " + error);
            }
        }

        // Both ends change the same interval. AASB2 stairs, grand stairs
        // and ladders share this type. Multi-level elevators are not stairs.
        static UpperRoofVisibility.RoofFloor FindFloor(UpperRoofVisibility view, Thing stair)
        {
            if (view == null || view != UpperRoofVisibility.Current || !stair.Spawned || stair.Map != view.Map ||
                view.Map?.Disposed != false || view.Events != view.Map.events) return null;
            try { return FindLinkedFloor(view, stair); }
            catch (Exception error)
            {
                Log.WarningOnce("[RDS+AASB2] Could not resolve stair height. " + error, 334822);
                return null;
            }
        }

        static UpperRoofVisibility.RoofFloor FindLinkedFloor(UpperRoofVisibility view, Thing stair)
        {
            if (linksAllLevels.GetValue(stair) is true ||
                RoofsOnRoofs_AASB2.GetFloor(view.Map, stair.Position) != view.currentLevel ||
                !(counterparts.GetValue(stair) is IEnumerable<Thing> ends)) return null;

            foreach (var other in ends)
            {
                if (other == null || !other.Spawned || other.Map != view.Map) continue;
                int dest = RoofsOnRoofs_AASB2.GetFloor(view.Map, other.Position);
                if (Math.Abs(dest - view.currentLevel) != 1) continue;
                int level = Math.Min(view.currentLevel, dest);
                Thing lower = level == view.currentLevel ? stair : other;
                var floor = view.GetRoofFloor(lower.Position, level);
                if (floor != null) return floor;

                // For an opening, accept only an unambiguous adjacent roof.
                var bounds = lower.OccupiedRect();
                foreach (IntVec3 cell in bounds.ExpandedBy(1))
                {
                    bool outsideX = cell.x < bounds.minX || cell.x >= bounds.minX + bounds.Width;
                    bool outsideZ = cell.z < bounds.minZ || cell.z >= bounds.minZ + bounds.Height;
                    if (outsideX && outsideZ) continue;
                    var candidate = view.GetRoofFloor(cell, level);
                    if (candidate == null) continue;
                    if (floor != null && floor != candidate) return null;
                    floor = candidate;
                }
                return floor;
            }
            return null;
        }

        static void AddCommands(Thing __instance, ref IEnumerable<Gizmo> __result)
        {
            if (!RoofsOnRoofs_AASB2.IsActive) return;
            var view = UpperRoofVisibility.Current;
            var floor = FindFloor(view, __instance);
            if (floor != null) __result = WithHeightButtons(__result, __instance, view, floor.Height);
        }

        static IEnumerable<Gizmo> WithHeightButtons(IEnumerable<Gizmo> original, Thing stair, UpperRoofVisibility view, int height)
        {
            foreach (var gizmo in original) yield return gizmo;
            yield return HeightButton(stair, view, height, 1);
            yield return HeightButton(stair, view, height, -1);
        }

        static Command_Action HeightButton(Thing stair, UpperRoofVisibility view, int height, int delta)
        {
            int next = height + delta;
            var command = new Command_Action
            {
                defaultLabel = (delta > 0 ? "RDSAB_Raise" : "RDSAB_Lower").Translate(height),
                defaultDesc = "RDSAB_Step".Translate(height, Extension_UpperRoof.DefaultHeight),
                icon = delta > 0 ? TexButton.Plus : TexButton.Minus,
                onHover = () => view.PreviewHeight(stair),
                action = () =>
                {
                    var floor = FindFloor(view, stair);
                    if (floor != null && floor.Height == height) floor.SetRoofHeight(next);
                }
            };
            if (next < 0 || next > Extension_UpperRoof.MaxHeight)
                command.Disable("RDSAB_Limit".Translate(Extension_UpperRoof.MaxHeight));
            return command;
        }
    }

    public class Designator_StoreyHeight : Designator
    {
        public Designator_StoreyHeight()
        {
            defaultLabel = "RDSAB_Height".Translate();
            defaultDesc = "RDSAB_Description".Translate(Extension_UpperRoof.DefaultHeight);
            LongEventHandler.ExecuteWhenFinished(() => icon = RoofsOnRoofsTextures.RoofIcon);
            useMouseIcon = true;
        }

        public override bool Visible => base.Visible && RoofsOnRoofs_AASB2.IsActive && UpperRoofVisibility.Current != null;
        public override AcceptanceReport CanDesignateCell(IntVec3 loc) => GetTargetRoof(loc) != null;

        UpperRoofVisibility.RoofFloor GetTargetRoof(IntVec3 cell)
        {
            var view = UpperRoofVisibility.Current;
            if (view == null) return null;
            try { return view.GetRoofFloor(cell); }
            catch (Exception error)
            {
                view.Visibility.ResetUpperRoofs(error);
                return null;
            }
        }

        public override void DesignateSingleCell(IntVec3 cell)
        {
            var target = GetTargetRoof(cell);
            if (target == null) return;
            var view = UpperRoofVisibility.Current;
            var options = new List<FloatMenuOption>();
            for (int i = 0; i <= Extension_UpperRoof.MaxHeight; i++)
            {
                int height = i;
                string label = (height == Extension_UpperRoof.DefaultHeight ? "RDSAB_Default" : "RDSAB_Cells").Translate(height);
                if (height == target.Height) label = "✓ " + label;
                options.Add(new FloatMenuOption(label, () =>
                {
                    if (view == UpperRoofVisibility.Current) GetTargetRoof(cell)?.SetRoofHeight(height);
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }
}
