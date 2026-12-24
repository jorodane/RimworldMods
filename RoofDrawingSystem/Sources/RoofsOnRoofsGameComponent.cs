using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace RoofsOnRoofs
{
    public class RoofsOnRoofsGameComponent : GameComponent
    {
        public enum RoofRenderLevel { Not, Need, Must }

        private static readonly FieldInfo CaptureInProgress =
            AccessTools.Field(typeof(GravshipCapturer), "captureInProgress");

        private static readonly AccessTools.FieldRef<Designator_Place, Rot4> PlacingRotation =
            AccessTools.Field(typeof(Designator_Place), "placingRot")?.FieldType == typeof(Rot4)
                ? AccessTools.FieldRefAccess<Designator_Place, Rot4>("placingRot")
                : null;

        private readonly Game game;
        private readonly HashSet<GravshipCapturer> captures = new();
        private Map trackedMap;
        private MapComponent_RoofVisibility trackedVisibility;
        private RoofRenderLevel renderLevel;
        private int captureSetups;
        private bool checkedUpperRoofs;
        private bool roofTab;
        private bool showRoof;
        private bool placingNonRoof;

        public RoofsOnRoofsGameComponent(Game game)
        {
            this.game = game;
        }

        internal static RoofsOnRoofsGameComponent Active => Current.Game?.GetComponent<RoofsOnRoofsGameComponent>();
        public static RoofRenderLevel RenderLevel => Active?.renderLevel ?? RoofRenderLevel.Not;

        public static bool ShowRoof
        {
            get => Active?.showRoof == true;
            set
            {
                var component = Active;
                if (component == null || component.showRoof == value) return;
                component.showRoof = value;
                component.RefreshRenderLevel();
            }
        }

        internal void SetRoofTab(bool open)
        {
            if (roofTab == open) return;
            roofTab = open;
            RefreshRenderLevel();
        }

        internal void BeginCaptureSetup()
        {
            captureSetups++;
            RefreshRenderLevel();
        }

        internal void EndCaptureSetup(GravshipCapturer capturer, bool succeeded)
        {
            captureSetups--;
            if (succeeded && IsCapturing(capturer))
                captures.Add(capturer);

            RefreshRenderLevel();
        }

        private static bool IsCapturing(GravshipCapturer capturer) =>
            capturer != null && !capturer.IsCaptureComplete && CaptureInProgress?.GetValue(capturer) is true;

        private static bool IsCaptureFinished(GravshipCapturer capturer) => !IsCapturing(capturer);

        private void RefreshRenderLevel()
        {
            if (captures.Count > 0)
                captures.RemoveWhere(IsCaptureFinished);

            bool forceRoof = (roofTab && !(showRoof && placingNonRoof)) || captureSetups > 0 || captures.Count > 0;
            if (!forceRoof && ModsConfig.OdysseyActive)
            {
                forceRoof = GravshipCapturer.IsGravshipRenderInProgress
                    || WorldComponent_GravshipController.CutsceneInProgress
                    || WorldComponent_GravshipController.GravshipRenderInProgess;
            }

            var next = forceRoof ? RoofRenderLevel.Must : showRoof ? RoofRenderLevel.Need : RoofRenderLevel.Not;
            if (next == renderLevel) return;
            renderLevel = next;

            foreach (Map map in game.Maps)
                if (!map.Disposed)
                    map.GetComponent<MapComponent_RoofVisibility>()?.SetRenderLevel(next);
        }

        public override void GameComponentUpdate()
        {
            base.GameComponentUpdate();
            if (Current.ProgramState != ProgramState.Playing) return;

            if (!checkedUpperRoofs)
            {
                checkedUpperRoofs = true;
                RoofsOnRoofs_AASB2.Initialize();
            }

            if (roofTab && (Find.MainTabsRoot?.OpenTab?.TabWindow is not MainTabWindow_Architect architect
                            || !architect.IsOpen))
                roofTab = false;

            Map map = WorldRendererUtility.WorldRendered ? null : game.CurrentMap;
            if (map?.Disposed == true) map = null;
            var designator = showRoof && map != null
                ? Find.DesignatorManager?.SelectedDesignator as Designator_Place
                : null;
            BuildableDef placingDef = designator?.CanRemainSelected() == true ? designator.PlacingDef : null;
            placingNonRoof = placingDef != null
                && !(placingDef is ThingDef thingDef && typeof(Building_Roof).IsAssignableFrom(thingDef.thingClass));

            RefreshRenderLevel();

            if (map != trackedMap)
            {
                trackedVisibility?.ClearSelection();
                trackedMap = map;
                trackedVisibility = null;
            }

            if (trackedVisibility == null && map != null)
            {
                trackedVisibility = map.GetComponent<MapComponent_RoofVisibility>();
                trackedVisibility?.SetRenderLevel(renderLevel);
            }

            if (trackedVisibility != null) trackedVisibility.BindFogEvents(map.events);
            if (trackedVisibility == null || map.events == null)
            {
                UpperRoofVisibility.ClearCurrentMap();
                return;
            }

            bool trackPawns = RoofsOnRoofsSettings.TrackPawnMovement;
            bool trackThings = RoofsOnRoofsSettings.TrackThingSelection;
            var selected = renderLevel == RoofRenderLevel.Need && (trackPawns || trackThings)
                ? Find.Selector?.SelectedObjectsListForReading
                : null;
            CellRect? footprint = renderLevel == RoofRenderLevel.Need
                ? CursorFootprint(map, designator, placingDef)
                : null;
            Thing preview = renderLevel == RoofRenderLevel.Need && trackedVisibility.TryGetUpperRoof(out var view)
                ? view.HeightPreview() : null;
            if (preview != null && !placingNonRoof) footprint = null;
            trackedVisibility.UpdateSelection(selected, trackPawns, trackThings, footprint, preview);
            trackedVisibility.UpdateUpperRoofs();
        }

        private CellRect? CursorFootprint(Map map, Designator_Place designator, BuildableDef placingDef)
        {
            if (!placingNonRoof && (placingDef != null || !RoofsOnRoofsSettings.TrackMousePosition))
                return null;

            bool architectOpen = Find.MainTabsRoot?.OpenTab?.TabWindow is MainTabWindow_Architect { IsOpen: true };
            if (Find.WindowStack?.MouseObscuredNow == true ||
                ((placingNonRoof || architectOpen) &&
                 ArchitectCategoryTab.InfoRect.Contains(UI.MousePositionOnUIInverted)))
                return null;

            IntVec3 cell = UI.MouseCell();
            if (!cell.InBounds(map)) return null;

            if (!placingNonRoof) return CellRect.CenteredOn(cell, 0);

            Rot4 rotation = PlacingRotation == null ? placingDef.defaultPlacingRot : PlacingRotation(designator);
            return GenAdj.OccupiedRect(cell, rotation, placingDef.Size).ClipInsideMap(map);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref showRoof, "ShowRoofGraphic", false);
        }
    }
}
