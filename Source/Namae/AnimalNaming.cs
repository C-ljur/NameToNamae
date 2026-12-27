using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Namae
{
    internal enum AnimalNamingReason
    {
        Generated,
        Joined,
        Purchased
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PreTraded))]
    internal static class Patch_Pawn_PreTraded
    {
        [ThreadStatic]
        internal static Pawn PurchasedPawn;

        static void Prefix(Pawn __instance, TradeAction action, out Pawn __state)
        {
            __state = PurchasedPawn;
            PurchasedPawn = action == TradeAction.PlayerBuys && __instance.RaceProps.Animal
                ? __instance : null;
        }

        static void Finalizer(Pawn __state)
        {
            PurchasedPawn = __state;
        }
    }
}
