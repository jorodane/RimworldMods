using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace RoofsOnRoofs
{
    public static class Extension_RoofsOnRoofs
    {
        public static void GapPatch(this Texture2D targetTexture)
        {
            if (targetTexture != null)
            {
                targetTexture.filterMode = FilterMode.Point;
                targetTexture.wrapMode = TextureWrapMode.Clamp;
                targetTexture.anisoLevel = 0;
                targetTexture.minimumMipmapLevel = 0;
                targetTexture.mipMapBias = -10.0f;
            }
        }

		public static void GapPatchNotPoint(this Texture2D targetTexture)
		{
			if (targetTexture != null)
			{
				targetTexture.wrapMode = TextureWrapMode.Clamp;
				targetTexture.anisoLevel = 0;
				targetTexture.minimumMipmapLevel = 0;
				targetTexture.mipMapBias = -10.0f;
			}
		}

    }

    [HarmonyPatch(typeof(PlaySettings), nameof(PlaySettings.DoPlaySettingsGlobalControls))]
    public static class Patch_PlaySettings_DoPlaySettingsGlobalControls_RoofsOnRoofs
    {
        public static string GetToggleTooltipDescription() => "RoofsOnRoofs_ShowRoofGraphicToggle_Description".Translate();
        static void Postfix(WidgetRow row, bool worldView)
        {
            if (worldView) { return; }

            bool isShowRoof;
            bool wasShowRoof = isShowRoof = RoofsOnRoofsGameComponent.ShowRoof;
            row.ToggleableIcon(ref isShowRoof, RoofsOnRoofsTextures.RoofIcon, GetToggleTooltipDescription());

            if (isShowRoof != wasShowRoof)
            {
                RoofsOnRoofsGameComponent.ShowRoof = isShowRoof;
            }

        }
    }

    [HarmonyPatch(typeof(MainTabWindow_Architect), "OpenTab")]
    public static class Patch_Architect_OpenTab_RoofsOnRoofs
    {
        static void Postfix(ArchitectCategoryTab __result)
        {
            RoofsOnRoofsGameComponent.Active?.SetRoofTab(
                __result != null && __result.def == RoofsOnRoofsDefs.DesignationCategory_Roofs);
        }
    }

    [HarmonyPatch(typeof(Window), nameof(Window.PostClose))]
    public static class Patch_Window_PostClose_RoofsOnRoofs
    {
        static void Postfix(Window __instance)
        {
            if (__instance is MainTabWindow_Architect)
                RoofsOnRoofsGameComponent.Active?.SetRoofTab(false);
        }
    }

    [HarmonyPatch(typeof(RoofGrid), nameof(RoofGrid.SetRoof))]
    static class Patch_RoofGrid_SetRoof_RoofsOnRoofs
    {
        static void Prefix(RoofGrid __instance, IntVec3 c, Map ___map, out bool __state)
        {
            __state = ___map != null && c.InBounds(___map) && __instance.Roofed(c);
        }

        static void Postfix(RoofGrid __instance, IntVec3 c, Map ___map, bool __state)
        {
            Map map = ___map;
            if (map == null || !c.InBounds(map)) return;

            bool newRoof = __instance.Roofed(c);
            if (newRoof != __state)
                map.GetComponent<MapComponent_RoofVisibility>()?.InvalidateRoofLayout();

            if (newRoof) return;

            List<Thing> everyThings = map.thingGrid.ThingsListAtFast(c);
            if (everyThings == null || everyThings.Count == 0) return;

            List<Thing> toDestroy = new List<Thing>();
            List<Thing> toCancel = new List<Thing>();

            foreach (Thing currentThing in everyThings)
            {
                if (currentThing == null) continue;
                else if (currentThing is Building_Roof)
                {
                    toDestroy.Add(currentThing);
                }
                else if (currentThing is Blueprint_Build asBlueprint)
                {
                    ThingDef buildDef = asBlueprint.def?.entityDefToBuild as ThingDef;
                    if (buildDef?.thingClass == typeof(Building_Roof)) toCancel.Add(currentThing);
                }
                else if (currentThing is Frame asFrame)
                {
                    ThingDef buildDef = asFrame.def?.entityDefToBuild as ThingDef;
                    if (buildDef?.thingClass == typeof(Building_Roof)) toCancel.Add(currentThing);
                }
            }
            foreach (Thing currentThing in toDestroy) currentThing.Destroy(DestroyMode.Deconstruct);
            foreach (Thing currentThing in toCancel) currentThing.Destroy(DestroyMode.Cancel);
        }
    }

    [HarmonyPatch(typeof(RoofGrid), nameof(RoofGrid.RemoveRoofUnsafe))]
    static class Patch_RoofGrid_RemoveRoofUnsafe_RoofsOnRoofs
    {
        static void Postfix(Map ___map)
        {
            ___map?.GetComponent<MapComponent_RoofVisibility>()?.InvalidateRoofLayout();
        }
    }

    [HarmonyPatch]
    static class Patch_GravshipCapture_RoofsOnRoofs
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(GravshipCapturer), nameof(GravshipCapturer.BeginGravshipRender));
            yield return AccessTools.Method(typeof(GravshipCapturer), nameof(GravshipCapturer.BeginTerrainRender));
        }

        static void Prefix(out RoofsOnRoofsGameComponent __state)
        {
            __state = RoofsOnRoofsGameComponent.Active;
            __state?.BeginCaptureSetup();
        }

        static void Finalizer(GravshipCapturer __instance, RoofsOnRoofsGameComponent __state, Exception __exception)
        {
            __state?.EndCaptureSetup(__instance, __exception == null);
        }
    }

    public class Graphic_Appearances_MultiColored : Graphic_Appearances
    {
        public override void Init(GraphicRequest req)
        {
            data = req.graphicData;
            path = req.path;
            color = req.color;
            colorTwo = req.colorTwo;
            drawSize = req.drawSize;
            List<StuffAppearanceDef> allDefsListForReading = DefDatabase<StuffAppearanceDef>.AllDefsListForReading;
            subGraphics = new Graphic[allDefsListForReading.Count];
            for (int i = 0; i < subGraphics.Length; i++)
            {
                StuffAppearanceDef stuffAppearance = allDefsListForReading[i];
                string text = req.path;
                if (!stuffAppearance.pathPrefix.NullOrEmpty())
                {
                    text = stuffAppearance.pathPrefix + "/" + text.Split('/').Last();
                }

                Texture2D texture2D = (from x in ContentFinder<Texture2D>.GetAllInFolder(text)
                                       where x.name.EndsWith(stuffAppearance.defName)
                                       select x).FirstOrDefault();
                if (texture2D != null)
                {
                    subGraphics[i] = GraphicDatabase.Get<Graphic_Single>(text + "/" + texture2D.name, req.shader, drawSize, color, colorTwo);
                }

                Texture2D texture2D_m = (from x in ContentFinder<Texture2D>.GetAllInFolder(text)
                                       where x.name.EndsWith(stuffAppearance.defName + "_m")
                                       select x).FirstOrDefault();
                texture2D_m?.GapPatch();
            }

            for (int j = 0; j < subGraphics.Length; j++)
            {
                if (subGraphics[j] == null)
                {
                    subGraphics[j] = subGraphics[StuffAppearanceDefOf.Smooth.index];
                }
            }
        }

        public override Graphic GetColoredVersion(Shader newShader, Color newColor, Color newColorTwo)
        {
            return GraphicDatabase.Get<Graphic_Appearances_MultiColored>(path, newShader, drawSize, newColor, newColorTwo, data);
        }
    }

    public class Graphic_Multi_MultiColored : Graphic_Multi
    {
        private Material[] mats = new Material[4];
        private float drawRotatedExtraAngleOffset;
        private bool westFlipped;
        private bool eastFlipped;
        public override Material MatWest => mats[3];

        public override Material MatSouth => mats[2];

        public override Material MatEast => mats[1];

        public override Material MatNorth => mats[0];

        public override bool WestFlipped => westFlipped;
        public override bool EastFlipped => eastFlipped;
        public override float DrawRotatedExtraAngleOffset => drawRotatedExtraAngleOffset;

        public override void TryInsertIntoAtlas(TextureAtlasGroup groupKey){ return; }

        public override void Init(GraphicRequest req)
        {
            data = req.graphicData;
            path = req.path;
            maskPath = req.maskPath;
            color = req.color;
            colorTwo = req.colorTwo;
            drawSize = req.drawSize;
            Texture2D[] array = new Texture2D[mats.Length];
            array[0] = ContentFinder<Texture2D>.Get(req.path + "_north", reportFailure: false);
            array[1] = ContentFinder<Texture2D>.Get(req.path + "_east", reportFailure: false);
            array[2] = ContentFinder<Texture2D>.Get(req.path + "_south", reportFailure: false);
            array[3] = ContentFinder<Texture2D>.Get(req.path + "_west", reportFailure: false);
            if (array[0] == null)
            {
                if (array[2] != null)
                {
                    array[0] = array[2];
                    drawRotatedExtraAngleOffset = 180f;
                }
                else if (array[1] != null)
                {
                    array[0] = array[1];
                    drawRotatedExtraAngleOffset = -90f;
                }
                else if (array[3] != null)
                {
                    array[0] = array[3];
                    drawRotatedExtraAngleOffset = 90f;
                }
                else
                {
                    array[0] = ContentFinder<Texture2D>.Get(req.path, reportFailure: false);
                }
            }

            if (array[0] == null)
            {
                Log.Error("Failed to find any textures at " + req.path + " while constructing " + this.ToStringSafe());
                mats[0] = (mats[1] = (mats[2] = (mats[3] = BaseContent.BadMat)));
                return;
            }

            if (array[2] == null)
            {
                array[2] = array[0];
            }

            if (array[1] == null)
            {
                if (array[3] != null)
                {
                    array[1] = array[3];
                    eastFlipped = base.DataAllowsFlip;
                }
                else
                {
                    array[1] = array[0];
                }
            }

            if (array[3] == null)
            {
                if (array[1] != null)
                {
                    array[3] = array[1];
                    westFlipped = base.DataAllowsFlip;
                }
                else
                {
                    array[3] = array[0];
                }
            }

            Texture2D[] array2 = new Texture2D[mats.Length];
            if (req.shader.SupportsMaskTex())
            {
                string text = (maskPath.NullOrEmpty() ? path : maskPath);
                string text2 = (maskPath.NullOrEmpty() ? "m" : string.Empty);
                array2[0] = ContentFinder<Texture2D>.Get(text + "_north" + text2, reportFailure: false);
                array2[1] = ContentFinder<Texture2D>.Get(text + "_east" + text2, reportFailure: false);
                array2[2] = ContentFinder<Texture2D>.Get(text + "_south" + text2, reportFailure: false);
                array2[3] = ContentFinder<Texture2D>.Get(text + "_west" + text2, reportFailure: false);
                if (array2[0] == null)
                {
                    if (array2[2] != null)
                    {
                        array2[0] = array2[2];
                    }
                    else if (array2[1] != null)
                    {
                        array2[0] = array2[1];
                    }
                    else if (array2[3] != null)
                    {
                        array2[0] = array2[3];
                    }
                }

                if (array2[2] == null)
                {
                    array2[2] = array2[0];
                }

                if (array2[1] == null)
                {
                    if (array2[3] != null)
                    {
                        array2[1] = array2[3];
                    }
                    else
                    {
                        array2[1] = array2[0];
                    }
                }

                if (array2[3] == null)
                {
                    if (array2[1] != null)
                    {
                        array2[3] = array2[1];
                    }
                    else
                    {
                        array2[3] = array2[0];
                    }
                }
            }

            for (int i = 0; i < mats.Length; i++)
            {
                MaterialRequest req2 = default(MaterialRequest);
                array[i].GapPatch();
                req2.mainTex = array[i];
                req2.shader = req.shader;
                req2.color = color;
                req2.colorTwo = colorTwo;
                array2[i].GapPatch();
                req2.maskTex = array2[i];
                req2.shaderParameters = req.shaderParameters;
                req2.renderQueue = req.renderQueue;
                mats[i] = MaterialPool.MatFrom(req2);
            }
        }

        public override Graphic GetColoredVersion(Shader newShader, Color newColor, Color newColorTwo)
        {
            return GraphicDatabase.Get<Graphic_Multi_MultiColored>(path, newShader, drawSize, newColor, newColorTwo, data, maskPath);
        }

    }

    public class Building_Roof : Building
    {
        public readonly static Color Color_Bright = Color.white;
        public readonly static Color Color_Normal = new Color(0.9f, 0.9f, 0.9f);
        public readonly static Color Color_Dark = new Color(0.7f, 0.7f, 0.7f);

        public readonly static Color[] Color_MainList = { Color_Bright, Color_Normal, Color_Dark, Color_Bright, Color_Bright, Color_Normal, Color_Normal, Color_Dark, Color_Dark };
        public readonly static Color[] Color_SubList = { Color_Bright, Color_Normal, Color_Dark, Color_Normal, Color_Dark, Color_Bright, Color_Dark, Color_Bright, Color_Dark };
        public override Color DrawColor => base.DrawColor * Color_MainList[brightness];
        public override Color DrawColorTwo => base.DrawColor * Color_SubList[brightness];

        protected int brightness = 1;
        internal int storeyRise = Extension_UpperRoof.AutoHeight;
        private MapComponent_RoofVisibility visibilityComponent;
        private IntVec3 registeredSection;

        internal bool VisibleOnMap => GetRoofVisible() && (def.seeThroughFog || !Position.Fogged(Map));

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref brightness, "Brightness", 1);
            this.ExposeRoofHeight();
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            visibilityComponent = map.GetComponent<MapComponent_RoofVisibility>();
            if (visibilityComponent != null)
                registeredSection = visibilityComponent.RegisterRoof(this);
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            visibilityComponent?.UnregisterRoof(registeredSection, this);
            visibilityComponent = null;
            base.DeSpawn(mode);
        }

        public override void Print(SectionLayer layer)
        {
            if (layer is SectionLayer_RoofSurface && GetRoofVisible())
                Graphic?.GetShadowlessGraphic().Print(layer, this, 0f);
        }

        public virtual bool GetRoofVisible()
        {
            if (Map == null) return false;

            var level = visibilityComponent?.RenderLevel ?? RoofsOnRoofsGameComponent.RenderLevel;
            return level switch
            {
                RoofsOnRoofsGameComponent.RoofRenderLevel.Must => true,
                RoofsOnRoofsGameComponent.RoofRenderLevel.Need => GetRoofVisibleByPosition(),
                _ => false,
            };
        }

        public virtual bool GetRoofVisibleByPosition() => visibilityComponent?.IsRoofHidden(Position) != true;

        public virtual void SetBrightness(int wantBrightness)
        {
            brightness = wantBrightness;
            if (visibilityComponent.TryGetUpperRoof(out var upper)) upper.OnRoofChanged(Position);
            Notify_ColorChanged();
        }
    }

    public class Placeworker_Roof : PlaceWorker
    {
        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot, Map map, Thing thingToIgnore = null, Thing thing = null)
        {
            return map.roofGrid.Roofed(loc);
        }

        public override bool ForceAllowPlaceOver(BuildableDef other)
        {
            return true;
        }
    }

    public class Designator_ChangeBrightnessRoof : Designator_Deconstruct
    {
        public static int brightnessCount = 9;

        string[] _brightnessTypeNames;
        public string[] BrightnessTypeNames => _brightnessTypeNames;

        Texture2D[] _brightnessTextures;
        public Texture2D[] BrightnessTextures => _brightnessTextures;

        List<FloatMenuOption> _brightFloatMenu = new List<FloatMenuOption>();

        public List<FloatMenuOption> BrightFloatMenu => _brightFloatMenu;

        protected string attachmentString = string.Empty;
        public int currentBrightnessType = 1;
        public virtual string TargetReplaceTag => "Roof";
        public virtual string GetLabel() => "RoofsOnRoofs_ChangeBrightnessRoof_Label".Translate();

        public override AcceptanceReport CanDesignateThing(Thing t) => OriginDesignateThing(t) && (t.def.replaceTags?.Contains(TargetReplaceTag) ?? false);

        AcceptanceReport OriginDesignateThing(Thing t) => base.CanDesignateThing(t);

        public Designator_ChangeBrightnessRoof()
        {
            defaultLabel = GetLabel();
            defaultDesc = "";
            icon = ContentFinder<Texture2D>.Get("UI/Designators/ChangeBrightness_Roof", true);
            useMouseIcon = true;
            soundSucceeded = SoundDefOf.Designate_Paint;

            _brightnessTextures = new Texture2D[brightnessCount];
            _brightnessTextures[0] = ContentFinder<Texture2D>.Get("UI/Designators/Color_BB", true);
            _brightnessTextures[1] = ContentFinder<Texture2D>.Get("UI/Designators/Color_NN", true);
            _brightnessTextures[2] = ContentFinder<Texture2D>.Get("UI/Designators/Color_DD", true);
            _brightnessTextures[3] = ContentFinder<Texture2D>.Get("UI/Designators/Color_BN", true);
            _brightnessTextures[4] = ContentFinder<Texture2D>.Get("UI/Designators/Color_BD", true);
            _brightnessTextures[5] = ContentFinder<Texture2D>.Get("UI/Designators/Color_NB", true);
            _brightnessTextures[6] = ContentFinder<Texture2D>.Get("UI/Designators/Color_ND", true);
            _brightnessTextures[7] = ContentFinder<Texture2D>.Get("UI/Designators/Color_DB", true);
            _brightnessTextures[8] = ContentFinder<Texture2D>.Get("UI/Designators/Color_DN", true);

            if (_brightnessTypeNames == null)
            {
                _brightnessTypeNames = new string[brightnessCount];
                for (int i = 0; i < _brightnessTypeNames.Length; i++) _brightnessTypeNames[i] = $"RoofsOnRoofs_BrightType{i}".Translate();
            }

            for (int i = 0; i < _brightnessTypeNames.Length; i++)
            {
                int buffer = i;
                string label = BrightnessTypeNames[i];
                _brightFloatMenu.Add(new FloatMenuOption(label, () =>
                {
                    currentBrightnessType = buffer;
                    attachmentString = label;
                }, BrightnessTextures[i], Color.white));
            }

            attachmentString = BrightnessTypeNames[currentBrightnessType];
        }

        public override void DrawMouseAttachments()
        {
            if (useMouseIcon)
            {
                Texture iconTex = icon;
                float angle = iconAngle;
                Vector2 offset = iconOffset;
                GenUI.DrawMouseAttachment(iconTex, attachmentString, angle, offset);
            }
        }
        public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions
        {
            get
            {
                Find.DesignatorManager.Select(this);
                SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
                return BrightFloatMenu;
            }
        }
        public override void DesignateThing(Thing t)
        {
            if (t is Building_Roof asRoof) asRoof.SetBrightness(currentBrightnessType);
        }

        public override void ProcessInput(Event ev)
        {
            Find.DesignatorManager.Select(this);
            SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
            ShowFloatMenu();
        }

        private void ShowFloatMenu()
        {
            Find.WindowStack.Add(new FloatMenu(BrightFloatMenu));
        }
    }

    public class Designator_ShowRoofOverlayToggle : Designator
    {
        public string GetLabel() => "RoofsOnRoofs_ShowRoofOverlayToggle_Description".Translate();
        public string GetDescription() => "ShowRoofOverlayToggleButton".Translate();
        public Designator_ShowRoofOverlayToggle()
        {
            defaultLabel = GetLabel();
            defaultDesc = GetDescription();
        }
        public override AcceptanceReport CanDesignateCell(IntVec3 loc) => true;

        public override void ProcessInput(Event ev)
        {
            PlaySettings setting = Find.PlaySettings;
            if (setting == null) return;
            ((setting.showRoofOverlay = !setting.showRoofOverlay) ? SoundDefOf.Checkbox_TurnedOn: SoundDefOf.Checkbox_TurnedOff).PlayOneShotOnCamera();
        }

        public void UpdateIcon()
        {
            icon = (Find.PlaySettings?.showRoofOverlay ?? false) ? RoofsOnRoofsTextures.IconRoofOverlayOn : RoofsOnRoofsTextures.IconRoofOverlayOff;
        }
        public override void DrawIcon(Rect rect, Material buttonMat, GizmoRenderParms parms)
        {
            UpdateIcon();
            base.DrawIcon(rect, buttonMat, parms);
        }
    }

    public class Designator_ChangeBrightnessWallSide : Designator_ChangeBrightnessRoof
    {
        public override string GetLabel() => "RoofsOnRoofs_ChangeBrightnessWallSide_Label".Translate();
        public override string TargetReplaceTag => "WallSide";
        public Designator_ChangeBrightnessWallSide()
        {
            defaultLabel = GetLabel();
            icon = ContentFinder<Texture2D>.Get("UI/Designators/ChangeBrightness_WallSide", true);
        }
    }

    public class Designator_ChangeBrightnessPatch : Designator_ChangeBrightnessRoof
    {
        public override string GetLabel() => "RoofsOnRoofs_ChangeBrightnessPatch_Label".Translate();
        public override string TargetReplaceTag => "RoofPatch";
        public Designator_ChangeBrightnessPatch()
        {
            defaultLabel = GetLabel();
            icon = ContentFinder<Texture2D>.Get("UI/Designators/ChangeBrightness_Patch", true);
        }
    }

    public class Designator_DeconstructRoof : Designator_Deconstruct
    {

        public virtual string GetLabel() => "RoofsOnRoofs_DeconstructRoof_Label".Translate();

        public override AcceptanceReport CanDesignateThing(Thing t) => OriginDesignateThing(t) && (t.def.replaceTags?.Contains(TargetReplaceTag) ?? false);

        AcceptanceReport OriginDesignateThing(Thing t) => base.CanDesignateThing(t);

        public virtual string TargetReplaceTag => "Roof";

        public Designator_DeconstructRoof()
        {
            defaultLabel = GetLabel();
            defaultDesc = "";
            icon = ContentFinder<Texture2D>.Get("UI/Designators/DeconstructRoof", true);
            useMouseIcon = true;
            soundSucceeded = SoundDefOf.Designate_Cancel;
        }
    }

    public class Designator_DeconstructWallSide : Designator_DeconstructRoof
    {
        public override string GetLabel() => "RoofsOnRoofs_DeconstructWallSide_Label".Translate();
        public override string TargetReplaceTag => "WallSide";
        public Designator_DeconstructWallSide()
        {
            defaultLabel = GetLabel();
            icon = ContentFinder<Texture2D>.Get("UI/Designators/DeconstructWallSide", true);
        }
    }

    public class Designator_DeconstructPatch : Designator_DeconstructRoof
    {
        public override string GetLabel() => "RoofsOnRoofs_DeconstructPatch_Label".Translate();
        public override string TargetReplaceTag => "RoofPatch";
        public Designator_DeconstructPatch()
        {
            defaultLabel = GetLabel();
            icon = ContentFinder<Texture2D>.Get("UI/Designators/DeconstructPatch", true);
        }
    }

}
