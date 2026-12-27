using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Namae
{
    internal static class BabyNaming
    {
        private sealed class Marker { public bool Named; }
        private static readonly ConditionalWeakTable<Pawn, Marker> named = new();
        private static readonly ConditionalWeakTable<ChoiceLetter_BabyBirth, Marker> letters = new();

        internal static void TryName(Pawn pawn, PawnGenerationRequest request)
        {
            if (NamaeMod.Settings?.autoNameBabies != true || !ModsConfig.BiotechActive ||
                ModsConfig.IsActive("cruesoe.autonamebabies") || !request.AllowedDevelopmentalStages.Newborn() ||
                pawn?.Faction != Faction.OfPlayer || pawn.Dead || pawn.RaceProps?.Humanlike != true ||
                !(pawn.Name is NameTriple current) || current.First != "Baby".Translate().CapitalizeFirst()) return;
            Name name = PawnBioAndNameGenerator.GeneratePawnName(pawn, NameStyle.Full,
                current.Last, false, pawn.genes?.Xenotype);
            NameDictionaries.Translate(pawn, ref name);
            pawn.Name = name;
            named.GetOrCreateValue(pawn).Named = true;
        }

        [HarmonyPatch(typeof(ChoiceLetter_BabyBirth), nameof(ChoiceLetter_BabyBirth.Start))]
        private static class LetterStart
        {
            static void Postfix(ChoiceLetter_BabyBirth __instance, Pawn ___pawn)
            {
                if (___pawn == null || !named.TryGetValue(___pawn, out var marker) || !marker.Named) return;
                __instance.Text = __instance.Text.ToString().Replace(
                    "LetterPartTempBabyName".Translate(___pawn).ToString(),
                    "Namae_BabyNamed".Translate(___pawn.Named("PAWN")).ToString());
                letters.GetOrCreateValue(__instance).Named = true;
            }
        }

        [HarmonyPatch(typeof(ChoiceLetter_BabyBirth), nameof(ChoiceLetter_BabyBirth.ShouldAutomaticallyOpenLetter), MethodType.Getter)]
        private static class LetterOpen
        {
            static void Postfix(ChoiceLetter_BabyBirth __instance, ref bool __result)
            {
                if (letters.TryGetValue(__instance, out var marker) && marker.Named) __result = false;
            }
        }

        [HarmonyPatch(typeof(ChoiceLetter_BabyBirth), nameof(ChoiceLetter_BabyBirth.ExposeData))]
        private static class LetterSave
        {
            static void Postfix(ChoiceLetter_BabyBirth __instance)
            {
                Scribe_Values.Look(ref letters.GetOrCreateValue(__instance).Named, "namaeAutoNamed", false);
            }
        }
    }
}
