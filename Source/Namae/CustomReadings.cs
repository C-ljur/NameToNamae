using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Namae
{
    public sealed class CustomReading : IExposable
    {
        public string Language;
        public NameCategory Category;
        public NameGender Gender;
        public string Original;
        public string Reading;
        public void ExposeData()
        {
            Scribe_Values.Look(ref Language, "language");
            Scribe_Values.Look(ref Category, "category");
            Scribe_Values.Look(ref Gender, "gender");
            Scribe_Values.Look(ref Original, "original");
            Scribe_Values.Look(ref Reading, "reading");
        }
    }

    internal static class CustomReadings
    {
        internal static int Revision { get; private set; }
        internal static string Language => LanguageDatabase.activeLanguage?.folderName;
        internal static IEnumerable<CustomReading> Current =>
            (NamaeMod.Settings?.customReadings ?? Enumerable.Empty<CustomReading>())
                .Where(r => r != null && r.Language == Language && Valid(r.Original) && Valid(r.Reading));
        internal static bool HasEntries => Current.Any();
        internal static bool Valid(string text) => !string.IsNullOrWhiteSpace(text) && text.Length <= 128
            && !text.Any(c => char.IsControl(c) || c == '<' || c == '>');

        internal static bool TryLookup(NameSlot slot, string original, out string value)
        {
            CustomReading row = Current.LastOrDefault(r => r.Category == slot.Category && r.Gender == slot.Gender && r.Original == original);
            value = row?.Reading;
            return row != null;
        }
        internal static bool Set(NameSlot slot, string original, string reading)
        {
            original = original?.Trim(); reading = reading?.Trim();
            if (NamaeMod.Settings == null || string.IsNullOrEmpty(Language) || !Valid(original) || !Valid(reading)) return false;
            var rows = NamaeMod.Settings.customReadings;
            rows.RemoveAll(r => r != null && r.Language == Language && r.Category == slot.Category && r.Gender == slot.Gender && r.Original == original);
            rows.Add(new CustomReading { Language = Language, Category = slot.Category, Gender = slot.Gender, Original = original, Reading = reading });
            Revision++;
            return true;
        }
        internal static void Remove(CustomReading row)
        {
            if (NamaeMod.Settings.customReadings.Remove(row)) Revision++;
        }
    }

    internal sealed class Dialog_CustomReadings : Window
    {
        private NameSlot slot = new NameSlot(NameCategory.Last, NameGender.Unisex);
        private string original = "";
        private string reading = "";
        private Vector2 scroll;
        private readonly Action save;
        public override Vector2 InitialSize => new Vector2(900f, 650f);
        internal Dialog_CustomReadings(Action save)
        {
            this.save = save;
            forcePause = true; absorbInputAroundWindow = true; doCloseX = true;
        }
        private static string Label(NameSlot slot) => ("Namae_Slot_" + slot.Id).Translate();
        public override void DoWindowContents(Rect rect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, rect.width - 40f, 36f), "Namae_CustomReadings".Translate());
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(0f, 42f, rect.width, 72f), "Namae_ReadingsHelp".Translate(CustomReadings.Language));
            if (Widgets.ButtonText(new Rect(0f, 120f, 200f, 32f), Label(slot)))
                Find.WindowStack.Add(new FloatMenu(NameDictionaries.AllSlots.Select(s =>
                    new FloatMenuOption(Label(s), () => slot = s)).ToList()));
            Widgets.Label(new Rect(212f, 118f, 110f, 30f), "Namae_OriginalName".Translate());
            original = Widgets.TextField(new Rect(324f, 118f, rect.width - 324f, 32f), original, 128);
            Widgets.Label(new Rect(212f, 158f, 110f, 30f), "Namae_CustomReading".Translate());
            reading = Widgets.TextField(new Rect(324f, 158f, rect.width - 324f, 32f), reading, 128);
            if (Widgets.ButtonText(new Rect(0f, 160f, 200f, 32f), "Namae_SaveReading".Translate()))
            {
                if (CustomReadings.Set(slot, original, reading))
                {
                    save(); original = reading = "";
                }
                else Messages.Message("Namae_InvalidReading".Translate(), MessageTypeDefOf.RejectInput, false);
            }
            var rows = CustomReadings.Current.OrderBy(r => r.Category).ThenBy(r => r.Gender).ThenBy(r => r.Original, StringComparer.Ordinal).ToList();
            Rect outer = new Rect(0f, 212f, rect.width, rect.height - 260f);
            Rect view = new Rect(0f, 0f, outer.width - 20f, Math.Max(outer.height, rows.Count * 44f));
            Widgets.BeginScrollView(outer, ref scroll, view);
            for (int i = 0; i < rows.Count; i++)
            {
                float y = i * 44f;
                if (y + 44f < scroll.y || y > scroll.y + outer.height) continue;
                CustomReading row = rows[i];
                string label = Label(new NameSlot(row.Category, row.Gender)) + ": " + row.Original + " → " + row.Reading;
                Rect nameRect = new Rect(0f, y + 4f, view.width - 170f, 32f);
                Widgets.Label(nameRect, label.Truncate(nameRect.width)); TooltipHandler.TipRegion(nameRect, label);
                if (Widgets.ButtonText(new Rect(view.width - 160f, y + 4f, 74f, 30f), "Namae_EditReading".Translate()))
                {
                    slot = new NameSlot(row.Category, row.Gender); original = row.Original; reading = row.Reading;
                }
                if (Widgets.ButtonText(new Rect(view.width - 78f, y + 4f, 74f, 30f), "Namae_DeleteReading".Translate()))
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("Namae_DeleteReadingConfirm".Translate(row.Original), () => { CustomReadings.Remove(row); save(); }));
            }
            if (rows.Count == 0) Widgets.Label(new Rect(0f, 0f, view.width, 32f), "Namae_NoReadings".Translate());
            Widgets.EndScrollView();
            if (Widgets.ButtonText(new Rect(rect.width - 160f, rect.height - 36f, 160f, 32f), "CloseButton".Translate())) Close();
        }
    }
}
