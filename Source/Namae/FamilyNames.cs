using HarmonyLib;
using RimWorld;
using Verse;

namespace Namae
{
    [HarmonyPatch(typeof(PawnGenerator), "GeneratePawnRelations")]
    internal static class FamilyNames
    {
        static void Prefix(PawnGenerationRequest request, out string __state)
        {
            __state = request.FixedLastName;
        }

        static void Postfix(Pawn pawn, PawnGenerationRequest request, string __state)
        {
            if (!NameDictionaries.CanTranslate || NamaeMod.Settings?.translateNames != true ||
                request.FixedLastName == null || request.FixedLastName == __state ||
                !(pawn.Name is NameTriple name)) return;
            string last = NameDictionaries.TranslateSurname(request.FixedLastName);
            pawn.Name = new NameTriple(name.First, name.NickSet ? name.Nick : null, last);
            if (pawn.story == null) return;
            if (request.FixedBirthName != null)
                pawn.story.birthLastName = NameDictionaries.TranslateSurname(request.FixedBirthName);
            else if (pawn.story.birthLastName == name.Last)
                pawn.story.birthLastName = last;
        }
    }
}
