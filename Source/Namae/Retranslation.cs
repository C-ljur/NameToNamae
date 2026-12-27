using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Namae
{
    internal static class NameProtection
    {
        private sealed class Flag { public bool Value; }
        private static readonly ConditionalWeakTable<Pawn, Flag> Flags = new ConditionalWeakTable<Pawn, Flag>();
        internal static bool IsProtected(Pawn pawn) => Flags.TryGetValue(pawn, out Flag flag) && flag.Value;
        internal static void Set(Pawn pawn, bool value)
        {
            if (value) Flags.GetValue(pawn, _ => new Flag()).Value = true;
            else Flags.Remove(pawn);
        }

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.ExposeData))]
        private static class Persistence
        {
            private static void Postfix(Pawn __instance)
            {
                bool value = IsProtected(__instance);
                Scribe_Values.Look(ref value, "namaeProtectName", false);
                if (Scribe.mode == LoadSaveMode.LoadingVars) Set(__instance, value);
            }
        }
    }

    internal sealed class NameChange
    {
        internal readonly Pawn Pawn;
        internal readonly Name Before;
        internal readonly string BeforeText;
        internal readonly Name After;
        internal readonly bool InitiallyProtected;
        internal bool Protected;
        internal bool Selected;
        internal bool Changes => After != null;
        internal NameChange(Pawn pawn, Name after)
        {
            Pawn = pawn;
            Before = pawn.Name;
            BeforeText = Before.ToStringFull;
            After = after;
            InitiallyProtected = Protected = NameProtection.IsProtected(pawn);
            Selected = Changes && !Protected;
        }
    }

    internal sealed class RetranslationPlan
    {
        internal readonly List<NameChange> Rows;
        private readonly Game game = Current.Game;
        private readonly LoadedLanguage language = LanguageDatabase.activeLanguage;
        private readonly int readingsRevision = CustomReadings.Revision;
        internal RetranslationPlan(bool animals)
        {
            Rows = NameDictionaries.PreviewExisting(animals);
        }

        internal List<NameChange> Filter(string query, bool colonistsOnly, bool currentMapOnly, bool protectedOnly, Map map)
        {
            query = query?.Trim() ?? "";
            var visible = Rows.Where(row =>
                (!colonistsOnly || row.Pawn.IsColonist)
                && (!currentMapOnly || row.Pawn.Map == map)
                && (!protectedOnly || row.InitiallyProtected)
                && (query.Length == 0 || row.BeforeText.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || (row.After?.ToStringFull.IndexOf(query, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0)).ToList();
            var shown = new HashSet<NameChange>(visible);
            foreach (NameChange row in Rows)
                if (!shown.Contains(row)) row.Selected = false;
            return visible;
        }

        internal int Apply(out int skipped)
        {
            skipped = 0;
            if (game != Current.Game || language != LanguageDatabase.activeLanguage || readingsRevision != CustomReadings.Revision)
            {
                skipped = Rows.Count;
                return 0;
            }
            int changed = 0;
            var batch = new List<NameUndoEntry>();
            foreach (NameChange row in Rows)
            {
                if (row.Pawn.Destroyed || row.Pawn.Name != row.Before
                    || row.Pawn.Name.ToStringFull != row.BeforeText
                    || NameProtection.IsProtected(row.Pawn) != row.InitiallyProtected)
                {
                    skipped++;
                    continue;
                }
                NameProtection.Set(row.Pawn, row.Protected);
                if (!row.Selected || row.Protected || !row.Changes || !NameDictionaries.CanTranslate) continue;
                batch.Add(new NameUndoEntry { Pawn = row.Pawn, Before = NameUndoEntry.Copy(row.Before), After = NameUndoEntry.Copy(row.After) });
                row.Pawn.Name = row.After;
                changed++;
            }
            game?.GetComponent<NameUndo>().Record(batch);
            return changed;
        }
    }

    internal sealed class Dialog_Retranslation : Window
    {
        private readonly RetranslationPlan plan;
        private readonly bool animals;
        private Vector2 scroll;
        private string query = "";
        private bool colonistsOnly, currentMapOnly, protectedOnly;
        public override Vector2 InitialSize => new Vector2(960f, 650f);

        internal Dialog_Retranslation(bool animals)
        {
            this.animals = animals;
            plan = new RetranslationPlan(animals);
            forcePause = true;
            absorbInputAroundWindow = true;
            doCloseX = true;
            closeOnClickedOutside = false;
        }

        public override void DoWindowContents(Rect rect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, rect.width - 40f, 36f),
                (animals ? "Namae_RetranslateAnimalsButton" : "Namae_RetranslateButton").Translate());
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(0f, 44f, rect.width, 64f), "Namae_PreviewHelp".Translate());
            Widgets.Label(new Rect(0f, 112f, 64f, 30f), "Namae_SearchNames".Translate());
            query = Widgets.TextField(new Rect(68f, 112f, 220f, 30f), query);
            Widgets.CheckboxLabeled(new Rect(304f, 112f, 190f, 30f), "Namae_FilterColonists".Translate(), ref colonistsOnly);
            Widgets.CheckboxLabeled(new Rect(510f, 112f, 190f, 30f), "Namae_FilterMap".Translate(), ref currentMapOnly);
            Widgets.CheckboxLabeled(new Rect(716f, 112f, 190f, 30f), "Namae_FilterProtected".Translate(), ref protectedOnly);
            List<NameChange> visible = plan.Filter(query, colonistsOnly, currentMapOnly, protectedOnly, Find.CurrentMap);
            if (Widgets.ButtonText(new Rect(0f, 152f, 150f, 30f), "Namae_SelectAll".Translate()))
                foreach (NameChange row in visible) row.Selected = row.Changes && !row.Protected;
            if (Widgets.ButtonText(new Rect(160f, 152f, 150f, 30f), "Namae_SelectNone".Translate()))
                foreach (NameChange row in visible) row.Selected = false;

            float nameWidth = (rect.width - 160f) / 2f;
            Widgets.Label(new Rect(0f, 192f, 52f, 30f), "Namae_Select".Translate());
            Widgets.Label(new Rect(58f, 192f, nameWidth, 30f), "Namae_NameBefore".Translate());
            Widgets.Label(new Rect(66f + nameWidth, 192f, nameWidth, 30f), "Namae_NameAfter".Translate());
            Widgets.Label(new Rect(rect.width - 72f, 192f, 60f, 30f), "Namae_Protect".Translate());
            Rect outer = new Rect(0f, 224f, rect.width, rect.height - 280f);
            Rect view = new Rect(0f, 0f, outer.width - 20f, Math.Max(outer.height, visible.Count * 48f));
            Widgets.BeginScrollView(outer, ref scroll, view);
            for (int i = 0; i < visible.Count; i++)
            {
                float y = i * 48f;
                if (y + 48f < scroll.y || y > scroll.y + outer.height) continue;
                NameChange row = visible[i];
                if ((i & 1) == 0) Widgets.DrawLightHighlight(new Rect(0f, y, view.width, 48f));
                if (row.Changes && !row.Protected) Widgets.Checkbox(8f, y + 12f, ref row.Selected);
                DrawName(new Rect(58f, y + 8f, nameWidth - 8f, 32f), row.BeforeText);
                DrawName(new Rect(66f + nameWidth, y + 8f, nameWidth - 8f, 32f),
                    row.After?.ToStringFull ?? "Namae_NoNameChange".Translate().ToString());
                Widgets.Checkbox(rect.width - 64f, y + 12f, ref row.Protected);
                if (row.Protected) row.Selected = false;
            }
            if (visible.Count == 0) Widgets.Label(new Rect(0f, 0f, view.width, 40f), "Namae_NoNames".Translate());
            Widgets.EndScrollView();
            int count = plan.Rows.Count(row => row.Selected && !row.Protected && row.Changes);
            if (Widgets.ButtonText(new Rect(0f, rect.height - 40f, rect.width - 180f, 36f),
                "Namae_ApplyNames".Translate(count)))
            {
                int changed = plan.Apply(out int skipped);
                string message = "Namae_PreviewResult".Translate(changed);
                if (skipped > 0) message += " " + "Namae_PreviewSkipped".Translate(skipped);
                Messages.Message(message, MessageTypeDefOf.TaskCompletion, false);
                Close();
            }
            if (Widgets.ButtonText(new Rect(rect.width - 160f, rect.height - 40f, 160f, 36f), "Namae_CancelPreview".Translate())) Close();
        }

        private static void DrawName(Rect rect, string value)
        {
            Widgets.Label(rect, value.Truncate(rect.width));
            TooltipHandler.TipRegion(rect, value);
        }
    }
}
