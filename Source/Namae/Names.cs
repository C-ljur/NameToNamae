using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace Namae
{
    // Language name pack. Any mod can add one in its Defs/. Paths are relative to that mod.
    public class NamaeNameSetDef : Def
    {
        public string language;      // language folderName, e.g. Japanese
        public string firstMale;
        public string firstFemale;
        public string last;
        public string nickMale;
        public string nickFemale;
        public string nickUnisex;
        public string animalMale;
        public string animalFemale;
        public string animalUnisex;
        public List<string> skipPatterns;   // .NET regex; names matching these stay out of the reports
    }

    public class NamaeSettings : ModSettings
    {
        public List<CustomReading> customReadings = new List<CustomReading>();
        public bool translateNames = true;
        public bool autoNameBabies = false;
        public bool translateAnimalNames = true;
        public bool autoNameColonyAnimals = true;
        public bool autoNameGeneratedAnimals = true;
        public bool autoNameJoiningAnimals = true;
        public bool autoNamePurchasedAnimals = true;
        public bool avoidDuplicateAnimalNames = true;
        public bool disablePseudoTranslation = true;
        public bool devModeTooltips = true;
        public bool translateDevModeLabels = true;
        public bool inspectLongNameTooltips = true;
        public bool naturalLineBreaks = false;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref translateNames, "translateNames", true);
            Scribe_Values.Look(ref autoNameBabies, "autoNameBabies", false);
            Scribe_Values.Look(ref translateAnimalNames, "translateAnimalNames", true);
            Scribe_Values.Look(ref autoNameColonyAnimals, "autoNameColonyAnimals", true);
            Scribe_Values.Look(ref autoNameGeneratedAnimals, "autoNameGeneratedAnimals", true);
            Scribe_Values.Look(ref autoNameJoiningAnimals, "autoNameJoiningAnimals", true);
            Scribe_Values.Look(ref autoNamePurchasedAnimals, "autoNamePurchasedAnimals", true);
            Scribe_Values.Look(ref avoidDuplicateAnimalNames, "avoidDuplicateAnimalNames", true);
            Scribe_Values.Look(ref disablePseudoTranslation, "disablePseudoTranslation", true);
            Scribe_Values.Look(ref devModeTooltips, "devModeTooltips", true);
            Scribe_Values.Look(ref translateDevModeLabels, "translateDevModeLabels", true);
            Scribe_Values.Look(ref inspectLongNameTooltips, "inspectLongNameTooltips", true);
            Scribe_Values.Look(ref naturalLineBreaks, "naturalLineBreaks", false);
            Scribe_Collections.Look(ref customReadings, "customReadings", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && customReadings == null)
                customReadings = new List<CustomReading>();
            base.ExposeData();
        }
    }

    public class NamaeMod : Mod
    {
        public static NamaeSettings Settings;
        private static bool patchesApplied;
        private static readonly MethodInfo PseudoTranslatedMethod =
            AccessTools.Method(typeof(Translator), "PseudoTranslated");
        private string lastExportPath;
        private Vector2 settingsScrollPosition;
        private float settingsContentHeight;

        public NamaeMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<NamaeSettings>();
            if (patchesApplied) return;
            try
            {
                new Harmony("cljur.namae").PatchAll(Assembly.GetExecutingAssembly());
                patchesApplied = true;
            }
            catch (Exception e)
            {
                Log.Error("[Namae] patch failed: " + e);
            }
        }

        public override string SettingsCategory() => "Name to Namaé";

        public override void DoSettingsWindowContents(Rect inRect)
        {
            float minimumViewHeight = Prefs.DevMode ? 1400f : 760f;
            float viewHeight = Math.Max(minimumViewHeight, Math.Max(inRect.height + 1f, settingsContentHeight + 80f));
            var viewRect = new Rect(0f, 0f, inRect.width - 18f, viewHeight);
            Widgets.BeginScrollView(inRect, ref settingsScrollPosition, viewRect);

            var list = new Listing_Standard();
            list.Begin(viewRect);

            NamaeSettings s = Settings;

            Text.Font = GameFont.Medium;
            list.Label("Namae_PawnNamesHeader".Translate());
            Text.Font = GameFont.Small;
            list.CheckboxLabeled("Namae_NamesEnable".Translate(), ref s.translateNames,
                "Namae_NamesEnableDesc".Translate());
            if (ModsConfig.BiotechActive)
                list.CheckboxLabeled("Namae_AutoNameBabies".Translate(), ref s.autoNameBabies,
                    "Namae_AutoNameBabiesDesc".Translate());
            list.Gap();
            if (Current.Game != null)
            {
                if (list.ButtonText("Namae_RetranslateButton".Translate()))
                    Find.WindowStack.Add(new Dialog_Retranslation(false));
            }
            else
            {
                list.Label("Namae_PlayingOnly".Translate());
            }

            if (list.ButtonText("Namae_CustomReadings".Translate()))
                Find.WindowStack.Add(new Dialog_CustomReadings(WriteSettings));
            NameUndo undo = Current.Game?.GetComponent<NameUndo>();
            if (undo?.Available == true && list.ButtonText("Namae_UndoNames".Translate()))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("Namae_UndoNamesConfirm".Translate(), () =>
                {
                    int restored = undo.Undo(out int skipped);
                    Messages.Message("Namae_UndoNamesResult".Translate(restored, skipped), MessageTypeDefOf.TaskCompletion, false);
                }));

            list.GapLine();
            Text.Font = GameFont.Medium;
            list.Label("Namae_AnimalNamesHeader".Translate());
            Text.Font = GameFont.Small;
            list.CheckboxLabeled("Namae_AnimalNamesEnable".Translate(), ref s.translateAnimalNames,
                "Namae_AnimalNamesEnableDesc".Translate());
            list.CheckboxLabeled("Namae_AutoNameColonyAnimals".Translate(), ref s.autoNameColonyAnimals,
                "Namae_AutoNameColonyAnimalsDesc".Translate());
            if (s.translateAnimalNames && s.autoNameColonyAnimals)
            {
                list.CheckboxLabeled("Namae_AutoNameGeneratedAnimals".Translate(), ref s.autoNameGeneratedAnimals,
                    "Namae_AutoNameGeneratedAnimalsDesc".Translate());
                list.CheckboxLabeled("Namae_AutoNameJoiningAnimals".Translate(), ref s.autoNameJoiningAnimals,
                    "Namae_AutoNameJoiningAnimalsDesc".Translate());
                list.CheckboxLabeled("Namae_AutoNamePurchasedAnimals".Translate(), ref s.autoNamePurchasedAnimals,
                    "Namae_AutoNamePurchasedAnimalsDesc".Translate());
            }
            list.CheckboxLabeled("Namae_AvoidDuplicateAnimalNames".Translate(), ref s.avoidDuplicateAnimalNames,
                "Namae_AvoidDuplicateAnimalNamesDesc".Translate());
            list.Gap();
            if (Current.Game != null)
            {
                if (list.ButtonText("Namae_RetranslateAnimalsButton".Translate()))
                    Find.WindowStack.Add(new Dialog_Retranslation(true));
            }
            else
            {
                list.Label("Namae_AnimalsPlayingOnly".Translate());
            }
            if (Prefs.DevMode)
            {
            list.GapLine();
            Text.Font = GameFont.Medium;
            list.Label("Namae_NameReportsHeader".Translate());
            Text.Font = GameFont.Small;
            list.Label("Namae_Counts".Translate(MissingNames.NewTotal, MissingNames.Total));
            list.Label("Namae_AnimalCounts".Translate(MissingNames.NewAnimalTotal, MissingNames.AnimalTotal));
            list.Gap();

            if (list.ButtonText("Namae_ExportNew".Translate()))
            {
                lastExportPath = MissingNames.ExportNewNames();
            }
            if (list.ButtonText("Namae_ExportUntranslated".Translate()))
            {
                lastExportPath = MissingNames.Export();
            }
            if (list.ButtonText("Namae_ExportNewAnimals".Translate()))
            {
                lastExportPath = MissingNames.ExportAnimalNames(false);
            }
            if (list.ButtonText("Namae_ExportUntranslatedAnimals".Translate()))
            {
                lastExportPath = MissingNames.ExportAnimalNames(true);
            }
            if (list.ButtonText("Namae_ExportNickAudit".Translate()))
            {
                lastExportPath = MissingNames.ExportNickAudit();
            }
            if (list.ButtonText("Namae_OpenFolder".Translate()))
            {
                Application.OpenURL(MissingNames.OutputFolder());
            }

            list.GapLine();
            Text.Font = GameFont.Medium;
            list.Label("Namae_DeveloperModeHeader".Translate());
            Text.Font = GameFont.Small;
            list.Label("Namae_PseudoTranslationHeader".Translate());
            list.CheckboxLabeled("Namae_PseudoTranslationEnable".Translate(),
                ref s.disablePseudoTranslation,
                "Namae_PseudoTranslationEnableDesc".Translate());
            list.Gap();
            list.Label("Namae_PseudoTranslationCheckDesc".Translate());
            list.Label(PseudoTranslationCheckText());

            list.Gap();
            list.Label("Namae_DevTooltipsHeader".Translate());
            list.CheckboxLabeled("Namae_DevTooltipsEnable".Translate(),
                ref s.devModeTooltips,
                "Namae_DevTooltipsEnableDesc".Translate());

            list.Gap();
            list.Label("Namae_DevLabelsHeader".Translate());
            list.CheckboxLabeled("Namae_DevLabelsEnable".Translate(),
                ref s.translateDevModeLabels,
                "Namae_DevLabelsEnableDesc".Translate());
            list.Label("Namae_DevTranslationsMissing".Translate(DeveloperTranslationReport.UntranslatedCount));
            if (list.ButtonText("Namae_ExportDevTranslations".Translate()))
            {
                lastExportPath = DeveloperTranslationReport.Export();
            }
            }

            list.GapLine();
            Text.Font = GameFont.Medium;
            list.Label("Namae_UIImprovementsHeader".Translate());
            Text.Font = GameFont.Small;
            list.CheckboxLabeled("Namae_LongNameTooltipsEnable".Translate(),
                ref s.inspectLongNameTooltips,
                "Namae_LongNameTooltipsEnableDesc".Translate());

            list.GapLine();
            Text.Font = GameFont.Medium;
            list.Label("Namae_NaturalLineBreaksHeader".Translate());
            Text.Font = GameFont.Small;
            list.CheckboxLabeled("Namae_NaturalLineBreaksEnable".Translate(),
                ref s.naturalLineBreaks,
                "Namae_NaturalLineBreaksEnableDesc".Translate());
            DrawNaturalLineBreaksPreview(list, s.naturalLineBreaks);

            if (!string.IsNullOrEmpty(lastExportPath))
            {
                list.Gap();
                list.Label("Namae_ExportedTo".Translate());
                list.Label(lastExportPath);
            }

            settingsContentHeight = Math.Max(inRect.height, list.CurHeight + 40f);
            list.End();
            Widgets.EndScrollView();
        }

        private static void DrawNaturalLineBreaksPreview(Listing_Standard list, bool enabled)
        {
            list.Gap();
            list.Label(enabled
                ? "Namae_NaturalLineBreaksPreviewEnabled".Translate()
                : "Namae_NaturalLineBreaksPreviewDisabled".Translate());

            const float previewWidth = 280f;
            string sample = "Namae_NaturalLineBreaksPreviewText".Translate();
            float height = Math.Max(Text.LineHeight * 3f, Text.CalcHeight(sample, previewWidth) + 12f);
            Rect outer = list.GetRect(height);
            outer.width = Math.Min(previewWidth + 12f, outer.width);
            Widgets.DrawMenuSection(outer);
            Widgets.Label(outer.ContractedBy(6f), sample);
        }

        private static string PseudoTranslationCheckText()
        {
            const string sample = "If this sentence is readable, the setting is working.";
            try
            {
                return PseudoTranslatedMethod?.Invoke(null, new object[] { sample }) as string ?? sample;
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[Namae] pseudo-translation check failed: " + e, 197438621);
                return sample;
            }
        }
    }

    [HarmonyPatch(typeof(Translator), "PseudoTranslated")]
    internal static class Patch_PseudoTranslated
    {
        static bool Prefix(string original, ref string __result)
        {
            if (NamaeMod.Settings == null || !NamaeMod.Settings.disablePseudoTranslation)
            {
                return true;
            }

            __result = original;
            return false;
        }
    }

    [HarmonyPatch(typeof(DevGUI), nameof(DevGUI.Label))]
    internal static class Patch_DevGUI_Label
    {
        static void Postfix(Rect rect, string label)
        {
            if (Find.WindowStack.WindowOfType<Dialog_DevPalette>() != null
                || Find.WindowStack.WindowOfType<Dialog_Debug>() != null)
            {
                bool actionRow = Text.Font == GameFont.Tiny;
                Patch_DevActionTooltip.Register(rect, label, rect.width, actionRow);
                return;
            }
            if (!ShouldAddDevTooltip(rect, label, rect.width)) return;
            TooltipHandler.TipRegion(rect, label);
        }

        internal static bool ShouldAddDevTooltip(Rect rect, string label, float availableWidth)
        {
            if (NamaeMod.Settings == null || !NamaeMod.Settings.devModeTooltips) return false;
            if (!Prefs.DevMode || string.IsNullOrEmpty(label) || availableWidth <= 0f) return false;
            return Text.CurFontStyle.CalcSize(new GUIContent(label)).x > availableWidth;
        }
    }

    [HarmonyPatch(typeof(WidgetRow), nameof(WidgetRow.ButtonIcon))]
    internal static class Patch_WidgetRow_ButtonIconTooltip
    {
        static void Prefix(Texture2D tex, ref string tooltip)
        {
            if (DevWindowTooltips.InDebugToolbar)
            {
                tooltip = DevWindowTooltips.ObserveAndTranslate(tooltip, tex);
                return;
            }
            tooltip = DevWindowTooltips.Translate(tooltip, null);
        }
    }

    [HarmonyPatch(typeof(WidgetRow), nameof(WidgetRow.ToggleableIcon))]
    internal static class Patch_WidgetRow_ToggleableIconTooltip
    {
        static void Prefix(Texture2D tex, ref string tooltip)
        {
            if (DevWindowTooltips.InDebugToolbar)
            {
                tooltip = DevWindowTooltips.ObserveAndTranslate(tooltip, tex);
                return;
            }
            tooltip = DevWindowTooltips.Translate(tooltip, null);
        }
    }

    [HarmonyPatch(typeof(DebugWindowsOpener), "DrawButtons")]
    internal static class Patch_DebugWindowsOpener_DrawButtons
    {
        static void Prefix()
        {
            DevWindowTooltips.EnterDebugToolbar();
        }

        static void Postfix()
        {
            DevWindowTooltips.ExitDebugToolbar();
        }
    }

    internal static class DevWindowTooltips
    {
        private static int debugToolbarDepth;
        private static int debugToolbarSlot;
        private static readonly DeveloperTooltipSourceCache SourceCache =
            new DeveloperTooltipSourceCache();
        private static readonly Func<MethodInfo> ResolveSourceMethod = SourceMethodForCaller;
        private static readonly Func<string, MethodInfo, string> ResolveTranslationKey =
            TranslationKeyFor;
        private static readonly MethodInfo CoreSourceMethod = typeof(DebugWindowsOpener).GetMethod(
            "DrawButtons", BindingFlags.Instance | BindingFlags.Static
                | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly Dictionary<string, string> Keys =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["Open the debug menu"] = "Namae_DevWindow_OpenDebugMenu",
                ["Open the debug menu."] = "Namae_DevWindow_OpenDebugMenu",
                ["Open the debug log."] = "Namae_DevWindow_OpenDebugLog",
                ["Open tweakvalues menu.\n\nThis lets you change internal values."] = "Namae_DevWindow_OpenTweakValues",
                ["Open debug actions menu.\n\nThis lets you spawn items and force various events."] = "Namae_DevWindow_OpenDebugActions",
                ["Open the view settings.\n\nThis lets you see special debug visuals."] = "Namae_DevWindow_OpenViewSettings",
                ["Open debug logging menu."] = "Namae_DevWindow_OpenDebugLogging",
                ["Open the inspector.\n\nThis lets you inspect what's happening in the game, down to individual variables."] = "Namae_DevWindow_OpenInspector",
                ["Toggle the dev palette.\n\nAllows you to setup a palette of debug actions for ease of use."] = "Namae_DevWindow_TogglePalette",
                ["Toggle god mode.\n\nWhen god mode is on, you can build stuff instantly, for free, and sell things that aren't yours."] = "Namae_DevWindow_ToggleGodMode"
            };

        internal static bool InDebugToolbar => debugToolbarDepth > 0;

        internal static string ObserveAndTranslate(string tooltip, object icon)
        {
            int slot = debugToolbarSlot++;
            Keys.TryGetValue(tooltip ?? string.Empty, out string knownKey);
            DeveloperTooltipSourceCache.Resolution resolution = SourceCache.Resolve(
                slot, tooltip, icon, CoreSourceMethod, knownKey,
                ResolveSourceMethod, ResolveTranslationKey, out bool added);
            if (added)
            {
                MissingDevTooltips.Observe(tooltip, resolution.TranslationKey,
                    resolution.SourceMethod);
            }
            return Translate(tooltip, resolution.TranslationKey);
        }

        internal static MethodInfo SourceMethodForCaller()
        {
            MethodInfo coreFallback = null;
            var trace = new StackTrace();
            foreach (StackFrame frame in trace.GetFrames() ?? Array.Empty<StackFrame>())
            {
                MethodInfo method = frame.GetMethod() as MethodInfo;
                Assembly assembly = method?.DeclaringType?.Assembly;
                if (assembly == null || assembly == typeof(DevWindowTooltips).Assembly) continue;
                if (assembly.GetName().Name == "0Harmony") continue;
                string packageId = DeveloperTranslationReport.PackageIdFor(assembly);
                if (packageId == "unknown") continue;
                if (assembly.GetName().Name != "Assembly-CSharp")
                {
                    return method;
                }
                if (method.DeclaringType == typeof(DebugWindowsOpener)) coreFallback = method;
            }
            return coreFallback;
        }

        internal static void EnterDebugToolbar()
        {
            if (debugToolbarDepth == 0) debugToolbarSlot = 0;
            debugToolbarDepth++;
        }

        internal static void ExitDebugToolbar()
        {
            if (debugToolbarDepth > 0) debugToolbarDepth--;
        }

        internal static string TranslationKeyFor(string tooltip, MethodInfo sourceMethod)
        {
            if (string.IsNullOrEmpty(tooltip)) return null;
            if (Keys.TryGetValue(tooltip, out string key)) return key;
            string packageId = DeveloperTranslationReport.PackageIdFor(
                sourceMethod?.DeclaringType?.Assembly);
            return StableTranslationKey.ForDeveloperTooltip(packageId, tooltip);
        }

        internal static string Translate(string tooltip, string key)
        {
            if (string.IsNullOrEmpty(tooltip) || NamaeMod.Settings == null
                || !NamaeMod.Settings.translateDevModeLabels) return tooltip;
            if (key == null && Keys.TryGetValue(tooltip, out string knownKey)) key = knownKey;
            return key != null && key.CanTranslate()
                ? key.TranslateSimple()
                : tooltip;
        }
    }

    [HarmonyPatch(typeof(DevGUI), nameof(DevGUI.CheckboxPinnable))]
    internal static class Patch_DevGUI_CheckboxPinnable
    {
        static void Postfix(Rect rect, string label)
        {
            Patch_DevActionTooltip.Register(rect, label, rect.width - 15f, true);
        }
    }

    [HarmonyPatch(typeof(DebugTabMenu_Actions), "GenerateCacheForMethod")]
    internal static class Patch_DebugTabMenu_Actions_GenerateCacheForMethod
    {
        static void Prefix(MethodInfo method, DebugActionAttribute attribute)
        {
            if (method == null || attribute == null) return;

            MissingDevActions.Observe(method, attribute);
        }
    }

    [HarmonyPatch(typeof(DebugTabMenu_Settings), nameof(DebugTabMenu_Settings.InitActions))]
    internal static class Patch_DebugTabMenu_Settings_InitActions
    {
        static void Postfix(DebugActionNode __result)
        {
            if (__result == null) return;
            bool translate = NamaeMod.Settings != null && NamaeMod.Settings.translateDevModeLabels;
            DeveloperTranslationReport.Observe("tab", "Settings", "Namae_DevTab_Settings",
                typeof(DebugTabMenu_Settings).Assembly, typeof(DebugTabMenu_Settings).FullName,
                nameof(DebugTabMenu_Settings.InitActions), null);

            if (__result.children == null) return;
            foreach (DebugActionNode child in __result.children)
            {
                FieldInfo field = child?.settingsField;
                if (field == null) continue;
                string specificKey = StableTranslationKey.ForDeveloperSetting(field);
                string legacyKey = "Namae_DevSetting_" + field.DeclaringType.Name + "_" + field.Name;
                string key = specificKey.CanTranslate() || !legacyKey.CanTranslate()
                    ? specificKey
                    : legacyKey;
                string original = child.label;
                DeveloperTranslationReport.Observe("setting", original, key,
                    field.DeclaringType?.Assembly, field.DeclaringType?.FullName,
                    field.Name, child.category);
                string translated = translate && key.CanTranslate() ? key.TranslateSimple() : original;
                DevMenuDescriptions.Register(original, translated, key);

                string categoryKey = "Namae_DevCategory_" + child.category;
                DeveloperTranslationReport.Observe("category", child.category, categoryKey,
                    field.DeclaringType?.Assembly, field.DeclaringType?.FullName,
                    field.Name, child.category);
                if (translate && categoryKey.CanTranslate()) child.category = categoryKey.TranslateSimple();
            }
        }
    }

    [HarmonyPatch(typeof(DebugTabMenu_Output), "GenerateCacheForMethod")]
    internal static class Patch_DebugTabMenu_Output_GenerateCacheForMethod
    {
        static void Prefix(MethodInfo method, DebugOutputAttribute attribute)
        {
            if (method == null || attribute == null) return;
            MissingDevActions.ObserveOutput(method, attribute);
        }
    }

    [HarmonyPatch(typeof(DebugTabMenu_Output), nameof(DebugTabMenu_Output.InitActions))]
    internal static class Patch_DebugTabMenu_Output_InitActions
    {
        static void Postfix(DebugActionNode __result)
        {
            if (__result == null) return;
            bool translate = NamaeMod.Settings != null && NamaeMod.Settings.translateDevModeLabels;
            DeveloperTranslationReport.Observe("tab", "Outputs", "Namae_DevTab_Outputs",
                typeof(DebugTabMenu_Output).Assembly, typeof(DebugTabMenu_Output).FullName,
                nameof(DebugTabMenu_Output.InitActions), null);

            if (__result.children == null) return;
            foreach (DebugActionNode child in __result.children)
            {
                if (child == null || string.IsNullOrEmpty(child.category)) continue;
                string categoryKey = "Namae_DevCategory_" + child.category.Replace(" ", "");
                DeveloperTranslationReport.Observe("category", child.category, categoryKey,
                    MissingDevActions.SourceMembersFor(child), child.category);
                if (translate && categoryKey.CanTranslate()) child.category = categoryKey.TranslateSimple();
            }
        }
    }

    [HarmonyPatch(typeof(DebugActionNode), nameof(DebugActionNode.AddChild))]
    internal static class Patch_DebugActionNode_AddChild
    {
        static void Postfix(DebugActionNode child)
        {
            if (child == null || child.sourceAttribute != null) return;
            MissingDevActions.ObserveDynamic(child);
        }
    }

    [HarmonyPatch(typeof(DebugActionNode), "get_LabelNow")]
    internal static class Patch_DebugActionNode_LabelNow
    {
        static void Postfix(DebugActionNode __instance, ref string __result)
        {
            if (__instance == null) return;
            string translated = MissingDevActions.TranslationFor(__instance);
            if (__instance.sourceAttribute == null)
            {
                translated = MissingDevActions.ObserveDynamic(__instance) ?? translated;
            }
            if (NamaeMod.Settings != null && NamaeMod.Settings.translateDevModeLabels
                && !string.IsNullOrEmpty(translated) && !string.IsNullOrEmpty(__result))
            {
                string original = __instance.label;
                if (__instance.labelGetter != null && !string.IsNullOrEmpty(original)
                    && __result.StartsWith(original, StringComparison.Ordinal))
                {
                    __result = translated + __result.Substring(original.Length);
                }
                else
                {
                    __result = translated;
                }
            }

            DeveloperSearchContext.Set(__instance, __result);
        }
    }

    [HarmonyPatch(typeof(Dialog_Debug), nameof(Dialog_Debug.FilterAllows))]
    internal static class Patch_Dialog_Debug_FilterAllows
    {
        static void Postfix(Dialog_Debug __instance, string label, ref bool __result)
        {
            if (__result || __instance == null || string.IsNullOrEmpty(__instance.Filter)) return;
            __result = DeveloperSearchContext.Matches(label, __instance.Filter);
        }
    }

    [HarmonyPatch(typeof(Dialog_Debug), nameof(Dialog_Debug.DoLabel))]
    internal static class Patch_Dialog_Debug_DoLabel
    {
        static void Prefix(ref string label)
        {
            if (NamaeMod.Settings == null || !NamaeMod.Settings.translateDevModeLabels
                || string.IsNullOrEmpty(label)) return;

            string key = StableTranslationKey.ForDeveloperCategory(label);
            if (key != null && key.CanTranslate()) label = key.TranslateSimple();
        }
    }

    internal static class DeveloperSearchContext
    {
        [ThreadStatic]
        private static DebugActionNode currentNode;

        [ThreadStatic]
        private static string currentLabel;

        internal static void Set(DebugActionNode node, string displayedLabel)
        {
            currentNode = node;
            currentLabel = displayedLabel;
        }

        internal static bool Matches(string displayedLabel, string filter)
        {
            DebugActionNode node = currentNode;
            if (node == null || !string.Equals(displayedLabel, currentLabel, StringComparison.Ordinal))
                return false;

            string actionDescription = MissingDevActions.DescriptionFor(node);
            string menuDescription = DevMenuDescriptions.ForLabel(node.label)
                ?? DevMenuDescriptions.ForLabel(displayedLabel);
            return DeveloperSearchPolicy.Matches(filter, displayedLabel, node.label,
                actionDescription, menuDescription);
        }
    }

    [HarmonyPatch(typeof(Dialog_DevPalette), "SetInitialSizeAndPosition")]
    internal static class Patch_Dialog_DevPalette_SetInitialSizeAndPosition
    {
        private const float SettingsLabelPadding = 32f;
        private static readonly HashSet<Dialog_DevPalette> PaddedInstances =
            new HashSet<Dialog_DevPalette>();

        static void Prefix(Dialog_DevPalette __instance)
        {
            if (!PaddedInstances.Remove(__instance)) return;

            Rect rect = __instance.windowRect;
            rect.width = Mathf.Max(0f, rect.width - SettingsLabelPadding);
            __instance.windowRect = rect;
        }

        static void Postfix(Dialog_DevPalette __instance)
        {
            if (NamaeMod.Settings == null || !NamaeMod.Settings.translateDevModeLabels
                || !HasPinnedSettings()) return;

            Rect rect = __instance.windowRect;
            rect.width += SettingsLabelPadding;
            __instance.windowRect = rect;
            PaddedInstances.Add(__instance);
        }

        private static bool HasPinnedSettings()
        {
            foreach (string path in Prefs.DebugActionsPalette)
            {
                DebugActionNode node = Dialog_Debug.GetNode(path);
                if (node?.settingsField != null) return true;
            }
            return false;
        }
    }

    internal static class Patch_DevActionTooltip
    {
        private static readonly Dictionary<string, string> TooltipCache =
            new Dictionary<string, string>(StringComparer.Ordinal);

        internal static bool Register(Rect rect, string label, float availableWidth,
            bool actionRow = false)
        {
            if (NamaeMod.Settings == null || !NamaeMod.Settings.devModeTooltips
                || string.IsNullOrEmpty(label)) return false;

            string normalized = label.Trim();
            string description = MissingDevActions.DescriptionForLabel(normalized)
                ?? DevMenuDescriptions.ForLabel(normalized);
            bool truncated = availableWidth > 0f
                && Text.CurFontStyle.CalcSize(new GUIContent(label)).x > availableWidth;
            string cacheKey = normalized + "\n" + actionRow + "\n" + truncated;
            if (TooltipCache.TryGetValue(cacheKey, out string cached))
            {
                TooltipHandler.TipRegion(rect, cached);
                return true;
            }

            string tooltip = DeveloperTooltipPolicy.Select(normalized, description,
                actionRow, truncated);
            if (tooltip == null) return false;
            TooltipCache[cacheKey] = tooltip;
            TooltipHandler.TipRegion(rect, tooltip);
            return true;
        }
    }

    internal static class DevMenuDescriptions
    {
        private static readonly Dictionary<string, string> Keys =
            new Dictionary<string, string>(StringComparer.Ordinal);

        internal static void Register(string original, string translated, string key)
        {
            if (!string.IsNullOrEmpty(original)) Keys[original] = key;
            if (!string.IsNullOrEmpty(translated)) Keys[translated] = key;
        }

        internal static string ForLabel(string label)
        {
            if (string.IsNullOrEmpty(label) || !Keys.TryGetValue(label, out string key)) return null;
            string descriptionKey;
            const string settingPrefix = "Namae_DevSetting_";
            const string outputPrefix = "Namae_DevOutput_";
            if (key.StartsWith(settingPrefix, StringComparison.Ordinal))
                descriptionKey = "Namae_DevSettingDesc_" + key.Substring(settingPrefix.Length);
            else if (key.StartsWith(outputPrefix, StringComparison.Ordinal))
                descriptionKey = "Namae_DevOutputDesc_" + key.Substring(outputPrefix.Length);
            else
                return null;
            return descriptionKey.CanTranslate() ? descriptionKey.TranslateSimple() : null;
        }
    }

    [StaticConstructorOnStartup]
    internal static class NamaeStartup
    {
        static NamaeStartup()
        {
            NameDictionaries.LoadFromDefs();
            MissingNames.ScanLoadedNames();
        }
    }

    public static class NameDictionaries
    {
        public static bool Active;
        internal static bool CanTranslate => Active || CustomReadings.HasEntries;

        // Pack info for one slot: spelling -> kana, the spellings seen in pack
        // rows, and (human slots only) the kana readings this pack produces.
        private sealed class PackSlot
        {
            public readonly NameSlot Slot;
            public readonly Dictionary<string, string> Translations = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly HashSet<string> Rows = new HashSet<string>(StringComparer.Ordinal);
            public readonly HashSet<string> Readings = new HashSet<string>(StringComparer.Ordinal);

            public PackSlot(NameSlot slot) { Slot = slot; }
        }

        private static readonly PackSlot[] Slots =
        {
            new PackSlot(new NameSlot(NameCategory.First, NameGender.Male)),
            new PackSlot(new NameSlot(NameCategory.First, NameGender.Female)),
            new PackSlot(new NameSlot(NameCategory.Last, NameGender.Unisex)),
            new PackSlot(new NameSlot(NameCategory.Nick, NameGender.Male)),
            new PackSlot(new NameSlot(NameCategory.Nick, NameGender.Female)),
            new PackSlot(new NameSlot(NameCategory.Nick, NameGender.Unisex)),
            new PackSlot(new NameSlot(NameCategory.Animal, NameGender.Male)),
            new PackSlot(new NameSlot(NameCategory.Animal, NameGender.Female)),
            new PackSlot(new NameSlot(NameCategory.Animal, NameGender.Unisex))
        };

        private static readonly Dictionary<NameSlot, PackSlot> SlotTable =
            Slots.ToDictionary(s => s.Slot);

        // Readings from every human slot. A pawn whose spelling is already a kana
        // reading counts as translated regardless of which slot it came from.
        private static readonly HashSet<string> HumanTranslationValues = new HashSet<string>(StringComparer.Ordinal);

        // Declared by the language pack, never by this mod: whether a name needs a
        // translation depends on the target script, not on the name itself.
        public static readonly List<SkipRule> SkipRules = new List<SkipRule>();
        public static readonly HashSet<string> SkipNames = new HashSet<string>(StringComparer.Ordinal);

        public sealed class SkipRule
        {
            public string Pattern;
            public string DefName;
            public Regex Regex;
            public int Matches;
        }

        private static PackSlot Slot(NameCategory category, NameGender gender)
        {
            return SlotTable[new NameSlot(category, gender)];
        }

        // Inspection surface for probes and reports.
        public static IEnumerable<NameSlot> AllSlots => Slots.Select(s => s.Slot);

        public static IReadOnlyDictionary<string, string> TranslationsIn(NameSlot slot)
        {
            return SlotTable[slot].Translations;
        }

        public static IReadOnlyCollection<string> RowsIn(NameSlot slot)
        {
            return SlotTable[slot].Rows;
        }

        public static IReadOnlyCollection<string> ReadingsIn(NameSlot slot)
        {
            return SlotTable[slot].Readings;
        }

        public static IReadOnlyCollection<string> HumanReadingList => HumanTranslationValues;

        internal static bool HasTranslation(NameCategory category, NameGender gender, string spelling)
        {
            return Slot(category, gender).Translations.ContainsKey(spelling);
        }

        internal static bool HasRow(NameSlot slot, string spelling)
        {
            return SlotTable[slot].Rows.Contains(spelling);
        }

        internal static bool HasReading(NameCategory category, NameGender gender, string reading)
        {
            return Slot(category, gender).Readings.Contains(reading);
        }

        internal static bool IsHumanReading(string reading)
        {
            return !string.IsNullOrEmpty(reading) && HumanTranslationValues.Contains(reading);
        }

        public static bool IsSkipped(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (SkipNames.Contains(name)) return true;
            foreach (SkipRule rule in SkipRules)
            {
                try
                {
                    if (rule.Regex.IsMatch(name)) { rule.Matches++; return true; }
                }
                catch (RegexMatchTimeoutException)
                {
                    Log.Warning($"[Namae] skip pattern '{rule.Pattern}' ({rule.DefName}) timed out on '{name}'.");
                }
            }
            return false;
        }

        public static void LoadFromDefs()
        {
            Clear();
            try
            {
                string activeName = LanguageDatabase.activeLanguage?.folderName;
                if (string.IsNullOrEmpty(activeName)) return;

                int packs = 0;
                foreach (NamaeNameSetDef def in DefDatabase<NamaeNameSetDef>.AllDefs)
                {
                    if (!LanguageMatches(activeName, def.language)) continue;
                    string root = def.modContentPack?.RootDir;
                    if (string.IsNullOrEmpty(root)) continue;

                    MergeFile(root, def.firstMale, Slot(NameCategory.First, NameGender.Male));
                    MergeFile(root, def.firstFemale, Slot(NameCategory.First, NameGender.Female));
                    MergeFile(root, def.last, Slot(NameCategory.Last, NameGender.Unisex));
                    MergeFile(root, def.nickMale, Slot(NameCategory.Nick, NameGender.Male));
                    MergeFile(root, def.nickFemale, Slot(NameCategory.Nick, NameGender.Female));
                    MergeFile(root, def.nickUnisex, Slot(NameCategory.Nick, NameGender.Unisex));
                    MergeFile(root, def.animalMale, Slot(NameCategory.Animal, NameGender.Male));
                    MergeFile(root, def.animalFemale, Slot(NameCategory.Animal, NameGender.Female));
                    MergeFile(root, def.animalUnisex, Slot(NameCategory.Animal, NameGender.Unisex));
                    AddSkipPatterns(def);
                    packs++;
                }

                foreach (PackSlot slot in Slots.Where(s => s.Slot.IsHuman))
                {
                    CopyReadings(slot);
                    HumanTranslationValues.UnionWith(slot.Readings);
                }

                Active = packs > 0;
                Log.Message($"[Namae] language='{activeName}' packs={packs} "
                    + $"FM={CountOf(Slot(NameCategory.First, NameGender.Male))} FF={CountOf(Slot(NameCategory.First, NameGender.Female))} Last={CountOf(Slot(NameCategory.Last, NameGender.Unisex))} "
                    + $"NM={CountOf(Slot(NameCategory.Nick, NameGender.Male))} NF={CountOf(Slot(NameCategory.Nick, NameGender.Female))} NU={CountOf(Slot(NameCategory.Nick, NameGender.Unisex))}");
                Log.Message($"[Namae] animal names M={CountOf(Slot(NameCategory.Animal, NameGender.Male))} F={CountOf(Slot(NameCategory.Animal, NameGender.Female))} U={CountOf(Slot(NameCategory.Animal, NameGender.Unisex))}");
                if (SkipRules.Count > 0 || SkipNames.Count > 0)
                {
                    Log.Message($"[Namae] skip declarations: {SkipRules.Count} pattern(s), {SkipNames.Count} item(s)");
                }
            }
            catch (Exception e)
            {
                Log.Error("[Namae] LoadFromDefs failed: " + e);
            }
        }

        private static void Clear()
        {
            Active = false;
            foreach (PackSlot slot in Slots)
            {
                slot.Translations.Clear();
                slot.Rows.Clear();
                slot.Readings.Clear();
            }
            HumanTranslationValues.Clear();
            SkipRules.Clear(); SkipNames.Clear();
        }

        // One bad pattern disables itself, not the whole pack.
        private static void AddSkipPatterns(NamaeNameSetDef def)
        {
            if (def.skipPatterns == null) return;
            foreach (string pattern in def.skipPatterns)
            {
                if (string.IsNullOrEmpty(pattern)) continue;
                try
                {
                    var regex = new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
                    SkipRules.Add(new SkipRule { Pattern = pattern, DefName = def.defName, Regex = regex });
                }
                catch (ArgumentException e)
                {
                    Log.Error($"[Namae] skip pattern '{pattern}' in {def.defName} is not a valid regex "
                        + $"and was ignored: {e.Message}");
                }
            }
        }

        private static void CopyReadings(PackSlot slot)
        {
            foreach (string value in slot.Translations.Values)
            {
                if (!string.IsNullOrEmpty(value)) slot.Readings.Add(value);
            }
        }

        private static int CountOf(PackSlot slot)
        {
            return slot.Translations.Count;
        }

        // Match on the language code (folderName up to " ("), not a prefix.
        // Avoids "Chinese"/"Spanish"/"Portuguese" leaking into their regional variants.
        private static bool LanguageMatches(string activeName, string token)
        {
            if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(activeName)) return false;
            if (string.Equals(activeName, token, StringComparison.OrdinalIgnoreCase)) return true;
            string code = activeName;
            int p = activeName.IndexOf(" (", StringComparison.Ordinal);
            if (p > 0) code = activeName.Substring(0, p);
            return string.Equals(code, token, StringComparison.OrdinalIgnoreCase);
        }

        private static void MergeFile(string root, string relPath, PackSlot slot)
        {
            if (string.IsNullOrEmpty(relPath)) return;
            string path = Path.Combine(root, relPath);
            if (!File.Exists(path)) return;
            try
            {
                XDocument doc = XDocument.Load(path);
                foreach (XElement e in doc.Descendants("n"))
                {
                    string en = (string)e.Attribute("en");
                    string t = (string)e.Attribute("t");
                    if (string.IsNullOrEmpty(en)) continue;
                    slot.Rows.Add(en);
                    if (!string.IsNullOrEmpty(t)) slot.Translations[en] = t;
                    if ((string)e.Attribute("skip") == "true") SkipNames.Add(en);
                }
            }
            catch (Exception ex)
            {
                Log.Error($"[Namae] failed to load {path}: {ex}");
            }
        }

        public static void Translate(Pawn pawn, ref Name name)
        {
            if (!CanTranslate || !(name is NameTriple nt)) return;
            if (NamaeMod.Settings != null && !NamaeMod.Settings.translateNames) return;

            bool female = pawn != null && pawn.gender == Gender.Female;

            MissingNames.Observe(nt, female, pawn);

            string first = Lookup(new NameSlot(NameCategory.First, GenderOf(female)), nt.First);
            string last = Lookup(new NameSlot(NameCategory.Last, NameGender.Unisex), nt.Last);
            string nick = LookupNick(female, nt.Nick);

            if (first == nt.First && last == nt.Last && nick == nt.Nick) return;
            name = new NameTriple(first, nick, last);
        }

        public static bool TryGenerateAnimalName(Pawn pawn, NameStyle style, out Name name)
        {
            name = null;
            if (!CanTranslate || pawn?.RaceProps?.Animal != true || style != NameStyle.Full) return false;
            if (NamaeMod.Settings != null && !NamaeMod.Settings.translateAnimalNames) return false;

            List<string> candidates = AnimalNameCandidates(pawn,
                pawn.Faction == Faction.OfPlayer &&
                NamaeMod.Settings?.avoidDuplicateAnimalNames == true);
            if (candidates.Count == 0) return false;
            name = new NameSingle(candidates[Rand.Range(0, candidates.Count)]);
            return true;
        }

        public static void TryAutoNameColonyAnimal(Pawn pawn)
        {
            TryAutoNameColonyAnimal(pawn, AnimalNamingReason.Joined);
        }

        internal static void TryAutoNameColonyAnimal(Pawn pawn, AnimalNamingReason reason)
        {
            if (pawn?.RaceProps?.Animal != true || pawn.Faction != Faction.OfPlayer) return;
            if (pawn.Name == null || !pawn.Name.Numerical) return;
            if (NamaeMod.Settings == null || !NamaeMod.Settings.autoNameColonyAnimals) return;
            if (!NamaeMod.Settings.translateAnimalNames) return;
            if (reason == AnimalNamingReason.Generated && !NamaeMod.Settings.autoNameGeneratedAnimals) return;
            if (reason == AnimalNamingReason.Joined && !NamaeMod.Settings.autoNameJoiningAnimals) return;
            if (reason == AnimalNamingReason.Purchased && !NamaeMod.Settings.autoNamePurchasedAnimals) return;
            List<string> candidates = AnimalNameCandidates(pawn,
                NamaeMod.Settings.avoidDuplicateAnimalNames);
            if (candidates.Count > 0)
                pawn.Name = new NameSingle(candidates[Rand.Range(0, candidates.Count)]);
        }

        private static List<string> AnimalNameCandidates(Pawn pawn, bool avoidDuplicates)
        {
            NameSlot gendered = new NameSlot(NameCategory.Animal, GenderOf(pawn.gender == Gender.Female));
            NameSlot unisex = new NameSlot(NameCategory.Animal, NameGender.Unisex);
            List<string> candidates = EffectiveReadings(gendered).Concat(EffectiveReadings(unisex))
                .Distinct(StringComparer.Ordinal).ToList();
            if (!avoidDuplicates || candidates.Count == 0) return candidates;

            var used = new HashSet<string>(
                PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive
                    .Where(other => other != pawn && other.Faction == Faction.OfPlayer &&
                        other.def == pawn.def && other.Name != null && !other.Name.Numerical)
                    .Select(other => other.Name.ToStringFull),
                StringComparer.Ordinal);
            List<string> unused = candidates.Where(value => !used.Contains(value)).ToList();
            return unused.Count > 0 ? unused : candidates;
        }

        public static int RetranslateExisting()
        {
            return new RetranslationPlan(false).Apply(out _);
        }

        public static int RetranslateExistingAnimals()
        {
            return new RetranslationPlan(true).Apply(out _);
        }

        internal static List<NameChange> PreviewExisting(bool animals)
        {
            var rows = new List<NameChange>();
            foreach (Pawn p in PawnsFinder.All_AliveOrDead.Where(p => p?.Name != null).Distinct().OrderBy(p => p.thingIDNumber))
            {
                Name after = null;
                if (!animals)
                {
                    if (!(p.Name is NameTriple nt)) continue;
                    if (CanTranslate)
                    {
                        bool female = p.gender == Gender.Female;
                        string first = Lookup(new NameSlot(NameCategory.First, GenderOf(female)), nt.First);
                        string last = Lookup(new NameSlot(NameCategory.Last, NameGender.Unisex), nt.Last);
                        string nick = LookupNick(female, nt.Nick);
                        if (first != nt.First || last != nt.Last || nick != nt.Nick)
                            after = new NameTriple(first, nick, last);
                    }
                }
                else
                {
                    if (p.RaceProps?.Animal != true || !(p.Name is NameSingle ns)) continue;
                    if (CanTranslate && !ns.Numerical)
                    {
                        NameSlot gendered = new NameSlot(NameCategory.Animal, GenderOf(p.gender == Gender.Female));
                        if (!TryLookup(gendered, ns.Name, out string translated)
                            && !TryLookup(new NameSlot(NameCategory.Animal, NameGender.Unisex), ns.Name, out translated))
                            translated = LookupLocalizedAnimalName(p.gender, ns.Name);
                        if (translated != ns.Name) after = new NameSingle(translated);
                    }
                }
                rows.Add(new NameChange(p, after));
            }
            if (animals && CanTranslate)
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    NameChange row = rows[i];
                    Pawn p = row.Pawn;
                    if (!p.Name.Numerical || p.Faction != Faction.OfPlayer) continue;
                    List<string> candidates = AnimalNameCandidates(p, NamaeMod.Settings?.avoidDuplicateAnimalNames == true);
                    if (NamaeMod.Settings?.avoidDuplicateAnimalNames == true)
                    {
                        var reserved = new HashSet<string>(rows.Where(other => other.Pawn != p &&
                            other.Pawn.def == p.def && other.Pawn.Faction == Faction.OfPlayer)
                            .Select(other => other.After?.ToStringFull));
                        List<string> unused = candidates.Where(name => !reserved.Contains(name)).ToList();
                        if (unused.Count > 0) candidates = unused;
                    }
                    if (candidates.Count > 0)
                        rows[i] = new NameChange(p, new NameSingle(candidates.OrderBy(name => name, StringComparer.Ordinal).First()));
                }
            }
            return rows.OrderByDescending(row => row.Changes).ThenByDescending(row => row.Protected)
                .ThenByDescending(row => row.Pawn.Faction == Faction.OfPlayer).ToList();
        }

        private static string LookupLocalizedAnimalName(Gender gender, string value)
        {
            string genderedFile =
                gender == Gender.Female ? "Names/Animal_Female" : "Names/Animal_Male";
            NameSlot genderedSlot = gender == Gender.Female
                ? new NameSlot(NameCategory.Animal, NameGender.Female)
                : new NameSlot(NameCategory.Animal, NameGender.Male);
            string translated = LookupLocalizedAnimalFile(genderedFile, value, genderedSlot);
            return translated != value
                ? translated
                : LookupLocalizedAnimalFile("Names/Animal_Unisex", value,
                    new NameSlot(NameCategory.Animal, NameGender.Unisex));
        }

        private static string LookupLocalizedAnimalFile(
            string fileName,
            string value,
            NameSlot slot)
        {
            LoadedLanguage active = LanguageDatabase.activeLanguage;
            LoadedLanguage english = LanguageDatabase.defaultLanguage;
            if (active == null || english == null ||
                !active.TryGetStringsFromFile(fileName, out List<string> localized) ||
                !english.TryGetStringsFromFile(fileName, out List<string> originals))
            {
                return value;
            }

            int count = Math.Min(localized.Count, originals.Count);
            for (int i = 0; i < count; i++)
            {
                if (localized[i] != value) continue;
                string translated = Lookup(slot, originals[i]);
                if (translated != originals[i]) return translated;
            }
            return value;
        }

        private static NameGender GenderOf(bool female)
        {
            return female ? NameGender.Female : NameGender.Male;
        }

        internal static string TranslateSurname(string value)
        {
            return Lookup(new NameSlot(NameCategory.Last, NameGender.Unisex), value);
        }

        private static bool TryLookup(NameSlot slot, string value, out string translated)
        {
            return CustomReadings.TryLookup(slot, value, out translated)
                || SlotTable[slot].Translations.TryGetValue(value, out translated);
        }

        private static IEnumerable<string> EffectiveReadings(NameSlot slot)
        {
            var entries = new Dictionary<string, string>(SlotTable[slot].Translations, StringComparer.Ordinal);
            foreach (CustomReading row in CustomReadings.Current.Where(r => r.Category == slot.Category && r.Gender == slot.Gender))
                entries[row.Original] = row.Reading;
            return entries.Values;
        }

        private static string Lookup(NameSlot slot, string value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return TryLookup(slot, value, out string t) ? t : value;
        }

        private static string LookupNick(bool female, string value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            string t;
            if (TryLookup(new NameSlot(NameCategory.Nick, GenderOf(female)), value, out t)) return t;
            if (TryLookup(new NameSlot(NameCategory.Nick, NameGender.Unisex), value, out t)) return t;
            if (TryLookup(new NameSlot(NameCategory.Last, NameGender.Unisex), value, out t)) return t;
            if (TryLookup(new NameSlot(NameCategory.First, NameGender.Male), value, out t)) return t;
            if (TryLookup(new NameSlot(NameCategory.First, NameGender.Female), value, out t)) return t;
            return value;
        }
    }

    [HarmonyPatch]
    internal static class Patch_GeneratePawnName
    {
        static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(PawnBioAndNameGenerator), "GeneratePawnName");
        }

        static bool Prefix(Pawn pawn, NameStyle style, ref Name __result)
        {
            return !NameDictionaries.TryGenerateAnimalName(pawn, style, out __result);
        }

        static void Postfix(Pawn pawn, ref Name __result)
        {
            NameDictionaries.Translate(pawn, ref __result);
        }
    }

    [HarmonyPatch(typeof(PawnBioAndNameGenerator), "GiveAppropriateBioAndNameTo")]
    internal static class Patch_GiveAppropriateBioAndNameTo
    {
        static void Postfix(Pawn pawn)
        {
            if (pawn?.Name == null) return;
            Name name = pawn.Name;
            NameDictionaries.Translate(pawn, ref name);
            pawn.Name = name;
        }
    }

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn),
        new[] { typeof(PawnGenerationRequest) })]
    internal static class Patch_PawnGenerator_GeneratePawn
    {
        static void Postfix(Pawn __result, PawnGenerationRequest request)
        {
            NameDictionaries.TryAutoNameColonyAnimal(__result, AnimalNamingReason.Generated);
            BabyNaming.TryName(__result, request);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SetFaction),
        new[] { typeof(Faction), typeof(Pawn) })]
    internal static class Patch_Pawn_SetFaction
    {
        static void Prefix(Pawn __instance, out Faction __state)
        {
            __state = __instance.Faction;
        }

        static void Postfix(Pawn __instance, Faction __state)
        {
            if (__state == __instance.Faction) return;
            NameDictionaries.TryAutoNameColonyAnimal(__instance,
                Patch_Pawn_PreTraded.PurchasedPawn == __instance
                    ? AnimalNamingReason.Purchased : AnimalNamingReason.Joined);
        }
    }

    [HarmonyPatch(typeof(PlayDataLoader), nameof(PlayDataLoader.LoadAllPlayData))]
    internal static class Patch_PlayDataLoader_LoadAllPlayData
    {
        static void Postfix()
        {
            NameDictionaries.LoadFromDefs();
            LongEventHandler.ExecuteWhenFinished(MissingNames.ScanLoadedNames);
        }
    }
}
