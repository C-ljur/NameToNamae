using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Namae
{
    internal static class LongNameTooltips
    {
        internal static bool Enabled =>
            NamaeMod.Settings != null && NamaeMod.Settings.inspectLongNameTooltips;

        internal static string FullLabel;

        internal static string CaptureAndTruncate(string text, float width,
            Dictionary<string, string> cache)
        {
            FullLabel = text;
            return RichTextTruncator.Truncate(text, width,
                value => Text.CalcSize(value).x, cache);
        }
    }

    [HarmonyPatch(typeof(GenText), nameof(GenText.Truncate),
        new[] { typeof(string), typeof(float), typeof(Dictionary<string, string>) })]
    internal static class Patch_GenText_Truncate_RichText
    {
        static IEnumerable<CodeInstruction> Transpiler(
            IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var list = instructions.ToList();
            Label plainText = generator.DefineLabel();
            list[0].labels.Add(plainText);

            // Keep other mods' prefix/postfix state intact by branching inside the body.
            return new[]
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(
                    typeof(RichTextTruncator), nameof(RichTextTruncator.ContainsTags))),
                new CodeInstruction(OpCodes.Brfalse, plainText),
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Ldarg_2),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(
                    typeof(Patch_GenText_Truncate_RichText), nameof(Truncate))),
                new CodeInstruction(OpCodes.Ret)
            }.Concat(list);
        }

        static string Truncate(string str, float width, Dictionary<string, string> cache)
        {
            return RichTextTruncator.Truncate(str, width,
                value => Text.CalcSize(value).x, cache);
        }
    }

    [HarmonyPatch(typeof(InspectPaneUtility), "AdjustedLabelFor")]
    internal static class Patch_InspectPaneUtility_AdjustedLabelFor_LongNameTooltips
    {
        private static readonly MethodInfo Truncate = AccessTools.Method(
            typeof(GenText), nameof(GenText.Truncate),
            new[] { typeof(string), typeof(float), typeof(Dictionary<string, string>) });
        private static readonly FieldInfo TruncatedLabelsCache = AccessTools.Field(
            typeof(InspectPaneUtility), "truncatedLabelsCached");
        private static readonly MethodInfo Capture = AccessTools.Method(
            typeof(LongNameTooltips), nameof(LongNameTooltips.CaptureAndTruncate));

        static IEnumerable<CodeInstruction> Transpiler(
            IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            for (int i = 1; i < list.Count; i++)
            {
                if (ReferenceEquals(list[i].operand, Truncate)
                    && ReferenceEquals(list[i - 1].operand, TruncatedLabelsCache))
                    list[i].operand = Capture;
            }
            return list;
        }
    }

    [HarmonyPatch(typeof(MainTabWindow_Inspect), "GetLabel")]
    internal static class Patch_MainTabWindow_Inspect_GetLabel_LongNameTooltips
    {
        static void Postfix(Rect rect, string __result)
        {
            string fullLabel = LongNameTooltips.FullLabel;
            LongNameTooltips.FullLabel = null;
            if (!LongNameTooltips.Enabled || string.IsNullOrEmpty(fullLabel)
                || string.IsNullOrEmpty(__result)
                || string.Equals(fullLabel, __result, StringComparison.Ordinal))
                return;

            rect.height = rect.yMax / 1.75f;
            if (Mouse.IsOver(rect)) TooltipHandler.TipRegion(rect, fullLabel);
        }
    }
}
