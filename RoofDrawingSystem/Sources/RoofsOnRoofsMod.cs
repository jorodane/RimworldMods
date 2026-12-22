using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace RoofsOnRoofs
{
    [StaticConstructorOnStartup]
    internal static class RoofsOnRoofsHarmonyInit
    {
        static RoofsOnRoofsHarmonyInit()
        {
            new Harmony("bammalting.roofsonroofs.core").PatchAll(typeof(RoofsOnRoofsHarmonyInit).Assembly);
            LongEventHandler.ExecuteWhenFinished(RoofsOnRoofs_AASB2.Initialize);
        }
    }

    public sealed class RoofsOnRoofsMod : Mod
    {
        private readonly RoofsOnRoofsSettings settings;

        public RoofsOnRoofsMod(ModContentPack content) : base(content)
        {
            settings = GetSettings<RoofsOnRoofsSettings>();
        }

        public override string SettingsCategory() => Content.Name;

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var listing = new Listing_Standard();
            listing.Begin(inRect);
            listing.CheckboxLabeled(
                "RoofsOnRoofs_TrackPawnMovementForRoofVisibility".Translate(),
                ref RoofsOnRoofsSettings.TrackPawnMovement);
            listing.CheckboxLabeled(
                "RoofsOnRoofs_TrackThingSelectForRoofVisibility".Translate(),
                ref RoofsOnRoofsSettings.TrackThingSelection);
            listing.CheckboxLabeled(
                "RoofsOnRoofs_TrackMousePositionForRoofVisibility".Translate(),
                ref RoofsOnRoofsSettings.TrackMousePosition);
            listing.Gap();
            listing.Label("AASB2 v" + RoofsOnRoofs_AASB2.Version + " · " + RoofsOnRoofs_AASB2.StatusKey.Translate());
            listing.End();
        }
    }

    public sealed class RoofsOnRoofsSettings : ModSettings
    {
        public static bool TrackPawnMovement = true;
        public static bool TrackThingSelection = true;
        public static bool TrackMousePosition;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref TrackPawnMovement, "RoofsOnRoofsTrackPawnMovementForRoofVisibility", true);
            Scribe_Values.Look(ref TrackThingSelection, "RoofsOnRoofsTrackThingSelectForRoofVisibility", true);
            Scribe_Values.Look(ref TrackMousePosition, "RoofsOnRoofsTrackMousePositionForRoofVisibility", false);
        }
    }

    [DefOf]
    public static class RoofsOnRoofsDefs
    {
        public static DesignationCategoryDef DesignationCategory_Roofs;
    }

    [StaticConstructorOnStartup]
    public static class RoofsOnRoofsTextures
    {
        static Texture2D _roofIcon;
        public static Texture2D RoofIcon
        {
            get
            {
                if (_roofIcon == null)
                {
                    _roofIcon = ContentFinder<Texture2D>.Get("UI/Buttons/ShowRoofGraphicOverlay") ?? TexButton.ShowRoofOverlay;
                }
                return _roofIcon;
            }
        }

        static Texture2D _iconRoofOverlayOn;
        public static Texture2D IconRoofOverlayOn
        {
            get
            {
                if (_iconRoofOverlayOn == null) { _iconRoofOverlayOn = ContentFinder<Texture2D>.Get("UI/Designators/RoofOverlayOn"); }
                return _iconRoofOverlayOn;
            }
        }
        static Texture2D _iconRoofOverlayOff;
        public static Texture2D IconRoofOverlayOff
        {
            get
            {
                if (_iconRoofOverlayOff == null) { _iconRoofOverlayOff = ContentFinder<Texture2D>.Get("UI/Designators/RoofOverlayOff"); }
                return _iconRoofOverlayOff;
            }
        }
    }
}
