using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using Verse;

namespace Namae
{
    // Tracks English names with no translation in the active pack. Observation
    // state only: what was seen where, never the pack data itself.
    public static class MissingNames
    {
        public enum Status
        {
            Untranslated,
            New,
            RulePackFragment,
            Skipped
        }

        private sealed class ObservedSlot
        {
            public readonly NameSlot Slot;
            public readonly HashSet<string>[] ByStatus =
            {
                new HashSet<string>(StringComparer.Ordinal),
                new HashSet<string>(StringComparer.Ordinal),
                new HashSet<string>(StringComparer.Ordinal),
                new HashSet<string>(StringComparer.Ordinal)
            };

            public ObservedSlot(NameSlot slot) { Slot = slot; }
        }

        private static readonly ObservedSlot[] HumanSlots =
        {
            new ObservedSlot(new NameSlot(NameCategory.First, NameGender.Male)),
            new ObservedSlot(new NameSlot(NameCategory.First, NameGender.Female)),
            new ObservedSlot(new NameSlot(NameCategory.Last, NameGender.Unisex)),
            new ObservedSlot(new NameSlot(NameCategory.Nick, NameGender.Male)),
            new ObservedSlot(new NameSlot(NameCategory.Nick, NameGender.Female)),
            new ObservedSlot(new NameSlot(NameCategory.Nick, NameGender.Unisex))
        };

        private static readonly ObservedSlot[] AnimalSlots =
        {
            new ObservedSlot(new NameSlot(NameCategory.Animal, NameGender.Male)),
            new ObservedSlot(new NameSlot(NameCategory.Animal, NameGender.Female)),
            new ObservedSlot(new NameSlot(NameCategory.Animal, NameGender.Unisex))
        };

        private static readonly Dictionary<NameSlot, ObservedSlot> SlotTable = BuildSlotTable();

        private static Dictionary<NameSlot, ObservedSlot> BuildSlotTable()
        {
            var table = new Dictionary<NameSlot, ObservedSlot>();
            foreach (ObservedSlot observed in HumanSlots) table[observed.Slot] = observed;
            foreach (ObservedSlot observed in AnimalSlots) table[observed.Slot] = observed;
            return table;
        }

        public static IReadOnlyCollection<string> Observed(Status status, NameSlot slot)
        {
            return SlotTable[slot].ByStatus[(int)status];
        }

        private static HashSet<string> Set(NameSlot slot, Status status)
        {
            return SlotTable[slot].ByStatus[(int)status];
        }

        private static int Sum(IEnumerable<ObservedSlot> slots, Status status)
        {
            int total = 0;
            foreach (ObservedSlot observed in slots) total += observed.ByStatus[(int)status].Count;
            return total;
        }

        public static HashSet<string> SkippedNames()
        {
            var all = new HashSet<string>(StringComparer.Ordinal);
            foreach (ObservedSlot observed in HumanSlots)
                all.UnionWith(observed.ByStatus[(int)Status.Skipped]);
            return all;
        }

        public static int SkippedTotal => Sum(HumanSlots, Status.Skipped);

        public static int Total => Sum(HumanSlots, Status.Untranslated);
        public static int NewTotal => Sum(HumanSlots, Status.New);
        public static int RulePackTotal => Sum(HumanSlots, Status.RulePackFragment);
        public static int AnimalTotal => Sum(AnimalSlots, Status.Untranslated);
        public static int NewAnimalTotal => Sum(AnimalSlots, Status.New);

        // NameBank.NamesFor is non-public; access it via reflection.
        private static readonly MethodInfo NamesForMethod =
            AccessTools.Method(typeof(NameBank), "NamesFor", new[] { typeof(PawnNameSlot), typeof(Gender) });

        // Config/Namae/ - keeps our dumps out of the shared Config folder.
        public static string OutputFolder()
        {
            string dir = Path.Combine(GenFilePaths.ConfigFolderPath, "Namae");
            try
            {
                Directory.CreateDirectory(dir);
            }
            catch (Exception e)
            {
                Log.Error("[Namae] could not create output folder: " + e);
                return GenFilePaths.ConfigFolderPath;
            }
            return dir;
        }

        public static void ScanLoadedNames()
        {
            Clear();
            if (!NameDictionaries.Active) return;
            try
            {
                NameSourceIndex.Rebuild();
                foreach (PawnBio bio in SolidBioDatabase.allBios)
                {
                    NameSourceIndex.AddBio(bio);
                    NameTriple nt = bio?.name;
                    if (nt == null) continue;

                    bool male = bio.gender != GenderPossibility.Female;   // Male or Either
                    bool female = bio.gender != GenderPossibility.Male;   // Female or Either

                    if (male) NoteFirst(nt.First, false);
                    if (female) NoteFirst(nt.First, true);
                    NoteNick(nt.Nick, NickGenderOf(bio.gender));
                    NoteLast(nt.Last);
                }

                ScanBaseBank();
                ScanAnimalBanks();
                ScanNameFileCandidates();

                // A skip pattern can hide how much is still untranslated, so always show what it hid.
                if (SkippedTotal > 0)
                {
                    Log.Message($"[Namae] skipped {SkippedNames().Count} name(s) / {SkippedTotal} slot(s) "
                        + $"by {NameDictionaries.SkipRules.Count} pattern(s) and "
                        + $"{NameDictionaries.SkipNames.Count} item declaration(s).");
                    foreach (NameDictionaries.SkipRule rule in NameDictionaries.SkipRules)
                        Log.Message($"[Namae]   pattern '{rule.Pattern}' ({rule.DefName}) matched {rule.Matches} slot(s)");
                }

                if (NewTotal > 0)
                {
                    Log.Warning($"[Namae] {NewTotal} new name row(s) not present in XML "
                        + $"(FM={Count(new NameSlot(NameCategory.First, NameGender.Male), Status.New)} "
                        + $"FF={Count(new NameSlot(NameCategory.First, NameGender.Female), Status.New)} "
                        + $"Last={Count(new NameSlot(NameCategory.Last, NameGender.Unisex), Status.New)} "
                        + $"NM={Count(new NameSlot(NameCategory.Nick, NameGender.Male), Status.New)} "
                        + $"NF={Count(new NameSlot(NameCategory.Nick, NameGender.Female), Status.New)} "
                        + $"NU={Count(new NameSlot(NameCategory.Nick, NameGender.Unisex), Status.New)}).");
                }
                if (RulePackTotal > 0)
                {
                    Log.Message($"[Namae] {RulePackTotal} generated rule-pack fragment(s) are tracked separately "
                        + "from new full-name rows.");
                }

                if (Total > 0)
                {
                    Log.Warning($"[Namae] {Total} untranslated name(s) detected in loaded content "
                        + $"(FM={Count(new NameSlot(NameCategory.First, NameGender.Male), Status.Untranslated)} "
                        + $"FF={Count(new NameSlot(NameCategory.First, NameGender.Female), Status.Untranslated)} "
                        + $"Last={Count(new NameSlot(NameCategory.Last, NameGender.Unisex), Status.Untranslated)} "
                        + $"NM={Count(new NameSlot(NameCategory.Nick, NameGender.Male), Status.Untranslated)} "
                        + $"NF={Count(new NameSlot(NameCategory.Nick, NameGender.Female), Status.Untranslated)} "
                        + $"NU={Count(new NameSlot(NameCategory.Nick, NameGender.Unisex), Status.Untranslated)}). "
                        + "Mod settings > Name to Namae > 'Export untranslated names' to dump the list.");
                }
            }
            catch (Exception e)
            {
                Log.Error("[Namae] ScanLoadedNames failed: " + e);
            }
        }

        private static void ScanNameFileCandidates()
        {
            foreach (KeyValuePair<string, HashSet<string>> entry in NameSourceIndex.Candidates)
            {
                foreach (string name in entry.Value)
                {
                    switch (entry.Key)
                    {
                        case "FirstMale": NoteFirst(name, false); break;
                        case "FirstFemale": NoteFirst(name, true); break;
                        case "FirstUnisex": NoteFirst(name, false); NoteFirst(name, true); break;
                        case "Last": NoteLast(name); break;
                        case "NickMale": NoteNick(name, NickGender.Male); break;
                        case "NickFemale": NoteNick(name, NickGender.Female); break;
                        case "NickUnisex": NoteNick(name, NickGender.Unisex); break;
                    }
                }
            }
        }

        private static void Clear()
        {
            foreach (ObservedSlot observed in System.Linq.Enumerable.Concat(HumanSlots, AnimalSlots))
            {
                foreach (HashSet<string> set in observed.ByStatus) set.Clear();
            }
            foreach (NameDictionaries.SkipRule rule in NameDictionaries.SkipRules) rule.Matches = 0;
        }

        private static int Count(NameSlot slot, Status status)
        {
            return Set(slot, status).Count;
        }

        private static NickGender NickGenderOf(GenderPossibility g)
        {
            if (g == GenderPossibility.Male) return NickGender.Male;
            if (g == GenderPossibility.Female) return NickGender.Female;
            return NickGender.Unisex;
        }

        private static void ScanBaseBank()
        {
            NameBank bank = PawnNameDatabaseShuffled.BankOf(PawnNameCategory.HumanStandard);
            if (bank == null || NamesForMethod == null) return;
            foreach (string s in Names(bank, PawnNameSlot.First, Gender.Male)) { NameSourceIndex.AddBaseName("FirstMale", s); NoteFirst(s, false); }
            foreach (string s in Names(bank, PawnNameSlot.First, Gender.Female)) { NameSourceIndex.AddBaseName("FirstFemale", s); NoteFirst(s, true); }
            foreach (string s in Names(bank, PawnNameSlot.Nick, Gender.Male)) { NameSourceIndex.AddBaseName("NickMale", s); NoteNick(s, NickGender.Male); }
            foreach (string s in Names(bank, PawnNameSlot.Nick, Gender.Female)) { NameSourceIndex.AddBaseName("NickFemale", s); NoteNick(s, NickGender.Female); }
            foreach (string s in Names(bank, PawnNameSlot.Nick, Gender.None)) { NameSourceIndex.AddBaseName("NickUnisex", s); NoteNick(s, NickGender.Unisex); }
            foreach (string s in Names(bank, PawnNameSlot.Last, Gender.None)) { NameSourceIndex.AddBaseName("Last", s); NoteLast(s); }
        }

        private static List<string> Names(NameBank bank, PawnNameSlot slot, Gender gender)
        {
            return (List<string>)NamesForMethod.Invoke(bank, new object[] { slot, gender }) ?? new List<string>();
        }

        private static void ScanAnimalBanks()
        {
            LoadedLanguage english = LanguageDatabase.defaultLanguage;
            if (english == null) return;
            ScanAnimalFile(english, "Names/Animal_Male", new NameSlot(NameCategory.Animal, NameGender.Male));
            ScanAnimalFile(english, "Names/Animal_Female", new NameSlot(NameCategory.Animal, NameGender.Female));
            ScanAnimalFile(english, "Names/Animal_Unisex", new NameSlot(NameCategory.Animal, NameGender.Unisex));
        }

        private static void ScanAnimalFile(LoadedLanguage english, string file, NameSlot slot)
        {
            if (!english.TryGetStringsFromFile(file, out List<string> names)) return;
            foreach (string name in names)
            {
                if (!HasAsciiLetter(name)) continue;
                NameSourceIndex.AddBaseName(slot.Id, name);
                if (!NameDictionaries.HasRow(slot, name)) Set(slot, Status.New).Add(name);
                else if (!NameDictionaries.HasTranslation(slot.Category, slot.Gender, name))
                    Set(slot, Status.Untranslated).Add(name);
            }
        }

        public static void Observe(NameTriple nt, bool female, Pawn pawn = null)
        {
            if (nt == null) return;
            NoteFirst(nt.First, female);
            NoteNick(nt.Nick, female ? NickGender.Female : NickGender.Male);
            NoteLast(nt.Last);
        }

        private static void NoteFirst(string v, bool female)
        {
            if (!HasAsciiLetter(v) || NameDictionaries.IsHumanReading(v)) return;
            NameSlot slot = new NameSlot(NameCategory.First,
                female ? NameGender.Female : NameGender.Male);
            if (NameDictionaries.IsSkipped(v))
            {
                Set(slot, Status.Skipped).Add(v);
                return;
            }
            if (NameDictionaries.HasReading(slot.Category, slot.Gender, v)) return;
            Classify(slot, v);
        }

        private static void NoteNick(string v, NickGender g)
        {
            if (!HasAsciiLetter(v) || NameDictionaries.IsHumanReading(v)) return;
            if (g == NickGender.Male && NameDictionaries.HasReading(NameCategory.Nick, NameGender.Male, v)) return;
            if (g == NickGender.Female && NameDictionaries.HasReading(NameCategory.Nick, NameGender.Female, v)) return;
            if (NickCoveredCommon(v)) return;
            NameSlot slot = NickSlot(g);
            if (NameDictionaries.IsSkipped(v))
            {
                Set(slot, Status.Skipped).Add(v);
                return;
            }
            if (g != NickGender.Unisex)
            {
                Classify(slot, v);
                return;
            }
            // Unisex nicks count as untranslated whenever the pack has the row,
            // even when a translation is already present.
            if (!NameDictionaries.HasRow(slot, v)) AddNew(slot, v);
            else Set(slot, Status.Untranslated).Add(v);
        }

        private static NameSlot NickSlot(NickGender g)
        {
            switch (g)
            {
                case NickGender.Male: return new NameSlot(NameCategory.Nick, NameGender.Male);
                case NickGender.Female: return new NameSlot(NameCategory.Nick, NameGender.Female);
                default: return new NameSlot(NameCategory.Nick, NameGender.Unisex);
            }
        }

        // Covered without a gendered nick entry.
        private static bool NickCoveredCommon(string v)
        {
            return NameDictionaries.HasTranslation(NameCategory.Nick, NameGender.Unisex, v)
                || NameDictionaries.HasTranslation(NameCategory.Last, NameGender.Unisex, v)
                || NameDictionaries.HasTranslation(NameCategory.First, NameGender.Male, v)
                || NameDictionaries.HasTranslation(NameCategory.First, NameGender.Female, v);
        }

        private static void NoteLast(string v)
        {
            if (!HasAsciiLetter(v) || NameDictionaries.IsHumanReading(v)) return;
            var slot = new NameSlot(NameCategory.Last, NameGender.Unisex);
            if (NameDictionaries.IsSkipped(v)) { Set(slot, Status.Skipped).Add(v); return; }
            Classify(slot, v);
        }

        private static void Classify(NameSlot slot, string value)
        {
            if (!NameDictionaries.HasRow(slot, value)) AddNew(slot, value);
            else if (!NameDictionaries.HasTranslation(slot.Category, slot.Gender, value))
                Set(slot, Status.Untranslated).Add(value);
        }

        private static void AddNew(NameSlot slot, string value)
        {
            if (NameSourceIndex.IsRulePackPart(slot.Id, value)) Set(slot, Status.RulePackFragment).Add(value);
            else Set(slot, Status.New).Add(value);
        }

        public static string Export()
        {
            var sb = new StringBuilder();
            AppendReportHeader(sb);
            var folder = new RowFolder();
            folder.Add("FirstMale", Set(new NameSlot(NameCategory.First, NameGender.Male), Status.Untranslated), "untranslated");
            folder.Add("FirstFemale", Set(new NameSlot(NameCategory.First, NameGender.Female), Status.Untranslated), "untranslated");
            folder.Add("Last", Set(new NameSlot(NameCategory.Last, NameGender.Unisex), Status.Untranslated), "untranslated");
            folder.Add("NickMale", Set(new NameSlot(NameCategory.Nick, NameGender.Male), Status.Untranslated), "untranslated");
            folder.Add("NickFemale", Set(new NameSlot(NameCategory.Nick, NameGender.Female), Status.Untranslated), "untranslated");
            folder.Add("NickUnisex", Set(new NameSlot(NameCategory.Nick, NameGender.Unisex), Status.Untranslated), "untranslated");
            folder.Write(sb);

            string path = Path.Combine(OutputFolder(), "UntranslatedNames.csv");
            try
            {
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
                Log.Message($"[Namae] exported {Total} untranslated names as {folder.RowCount} folded rows to {path}");
            }
            catch (Exception e)
            {
                Log.Error("[Namae] export failed: " + e);
            }
            return path;
        }

        public static string ExportNewNames()
        {
            var sb = new StringBuilder();
            AppendReportHeader(sb);
            var folder = new RowFolder();
            folder.Add("FirstMale", Set(new NameSlot(NameCategory.First, NameGender.Male), Status.New), "new");
            folder.Add("FirstFemale", Set(new NameSlot(NameCategory.First, NameGender.Female), Status.New), "new");
            folder.Add("Last", Set(new NameSlot(NameCategory.Last, NameGender.Unisex), Status.New), "new");
            folder.Add("NickMale", Set(new NameSlot(NameCategory.Nick, NameGender.Male), Status.New), "new");
            folder.Add("NickFemale", Set(new NameSlot(NameCategory.Nick, NameGender.Female), Status.New), "new");
            folder.Add("NickUnisex", Set(new NameSlot(NameCategory.Nick, NameGender.Unisex), Status.New), "new");
            folder.Add("FirstMale", Set(new NameSlot(NameCategory.First, NameGender.Male), Status.RulePackFragment), "generated-fragment");
            folder.Add("FirstFemale", Set(new NameSlot(NameCategory.First, NameGender.Female), Status.RulePackFragment), "generated-fragment");
            folder.Add("Last", Set(new NameSlot(NameCategory.Last, NameGender.Unisex), Status.RulePackFragment), "generated-fragment");
            folder.Add("NickMale", Set(new NameSlot(NameCategory.Nick, NameGender.Male), Status.RulePackFragment), "generated-fragment");
            folder.Add("NickFemale", Set(new NameSlot(NameCategory.Nick, NameGender.Female), Status.RulePackFragment), "generated-fragment");
            folder.Add("NickUnisex", Set(new NameSlot(NameCategory.Nick, NameGender.Unisex), Status.RulePackFragment), "generated-fragment");
            folder.Add("FirstMale", Set(new NameSlot(NameCategory.First, NameGender.Male), Status.Skipped), "skipped-by-pack");
            folder.Add("FirstFemale", Set(new NameSlot(NameCategory.First, NameGender.Female), Status.Skipped), "skipped-by-pack");
            folder.Add("Last", Set(new NameSlot(NameCategory.Last, NameGender.Unisex), Status.Skipped), "skipped-by-pack");
            folder.Add("NickMale", Set(new NameSlot(NameCategory.Nick, NameGender.Male), Status.Skipped), "skipped-by-pack");
            folder.Add("NickFemale", Set(new NameSlot(NameCategory.Nick, NameGender.Female), Status.Skipped), "skipped-by-pack");
            folder.Add("NickUnisex", Set(new NameSlot(NameCategory.Nick, NameGender.Unisex), Status.Skipped), "skipped-by-pack");
            folder.Write(sb);

            string path = Path.Combine(OutputFolder(), "NewNames.csv");
            try
            {
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
                Log.Message($"[Namae] exported {NewTotal} new names as {folder.RowCount} folded rows to {path}");
            }
            catch (Exception e)
            {
                Log.Error("[Namae] new-name export failed: " + e);
            }
            return path;
        }

        public static string ExportAnimalNames(bool untranslated)
        {
            var sb = new StringBuilder();
            AppendReportHeader(sb);
            string status = untranslated ? "untranslated" : "new";
            var folder = new RowFolder();
            folder.Add("AnimalMale", Set(new NameSlot(NameCategory.Animal, NameGender.Male),
                untranslated ? Status.Untranslated : Status.New), status);
            folder.Add("AnimalFemale", Set(new NameSlot(NameCategory.Animal, NameGender.Female),
                untranslated ? Status.Untranslated : Status.New), status);
            folder.Add("AnimalUnisex", Set(new NameSlot(NameCategory.Animal, NameGender.Unisex),
                untranslated ? Status.Untranslated : Status.New), status);
            folder.Write(sb);
            string file = untranslated ? "UntranslatedAnimalNames.csv" : "NewAnimalNames.csv";
            string path = Path.Combine(OutputFolder(), file);
            try
            {
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
                Log.Message($"[Namae] exported animal name report to {path}");
            }
            catch (Exception e)
            {
                Log.Error("[Namae] animal-name export failed: " + e);
            }
            return path;
        }


        public static string ExportNickAudit()
        {
            var male = new HashSet<string>(StringComparer.Ordinal);
            var female = new HashSet<string>(StringComparer.Ordinal);
            var none = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                NameSourceIndex.Rebuild();
                foreach (PawnBio bio in SolidBioDatabase.allBios)
                {
                    NameSourceIndex.AddBio(bio);
                    string nick = bio?.name?.Nick;
                    if (string.IsNullOrEmpty(nick)) continue;
                    if (bio.gender == GenderPossibility.Male) male.Add(nick);
                    else if (bio.gender == GenderPossibility.Female) female.Add(nick);
                    else none.Add(nick);
                }

                NameBank bank = PawnNameDatabaseShuffled.BankOf(PawnNameCategory.HumanStandard);
                if (bank != null && NamesForMethod != null)
                {
                    foreach (string s in Names(bank, PawnNameSlot.Nick, Gender.Male))
                    {
                        male.Add(s);
                        NameSourceIndex.AddBaseName("NickMale", s);
                    }
                    foreach (string s in Names(bank, PawnNameSlot.Nick, Gender.Female))
                    {
                        female.Add(s);
                        NameSourceIndex.AddBaseName("NickFemale", s);
                    }
                    foreach (string s in Names(bank, PawnNameSlot.Nick, Gender.None))
                    {
                        none.Add(s);
                        NameSourceIndex.AddBaseName("NickUnisex", s);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("[Namae] nick audit scan failed: " + e);
            }

            var unisex = new HashSet<string>(none, StringComparer.Ordinal);
            foreach (string m in male) if (female.Contains(m)) unisex.Add(m);

            var onlyMale = new HashSet<string>(StringComparer.Ordinal);
            foreach (string m in male) if (!unisex.Contains(m)) onlyMale.Add(m);
            var onlyFemale = new HashSet<string>(StringComparer.Ordinal);
            foreach (string f in female) if (!unisex.Contains(f)) onlyFemale.Add(f);

            var sb = new StringBuilder();
            AppendReportHeader(sb);
            var folder = new RowFolder();
            folder.Add("NickMale", onlyMale, "audit");
            folder.Add("NickFemale", onlyFemale, "audit");
            folder.Add("NickUnisex", unisex, "audit");
            folder.Write(sb);

            string path = Path.Combine(OutputFolder(), "NickAudit.csv");
            try
            {
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
                Log.Message($"[Namae] wrote nick audit to {path}");
            }
            catch (Exception e)
            {
                Log.Error("[Namae] nick audit write failed: " + e);
            }
            return path;
        }

        private static void AppendSection(StringBuilder sb, string title, HashSet<string> set)
        {
            sb.AppendLine();
            sb.AppendLine($"[{title}] ({set.Count})");
            var list = new List<string>(set);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string s in list) sb.AppendLine(s);
        }

        // Column order doubles as the display order inside the folded "categories" cell.
        private static readonly string[] CategoryOrder =
        {
            "FirstMale", "FirstFemale", "Last",
            "NickMale", "NickFemale", "NickUnisex",
            "AnimalMale", "AnimalFemale", "AnimalUnisex"
        };

        private sealed class ReportRow
        {
            public string Name;
            public NameSourceIndex.Source Source;
            public string Status;
            public readonly List<string> Categories = new List<string>();
        }

        // Collects rows and folds one name shared by several slots into a single row.
        private sealed class RowFolder
        {
            private readonly Dictionary<string, ReportRow> rows = new Dictionary<string, ReportRow>(StringComparer.Ordinal);
            private readonly List<ReportRow> order = new List<ReportRow>();

            public int RowCount => order.Count;

            public void Add(string category, HashSet<string> set, string status)
            {
                foreach (string name in set)
                {
                    IReadOnlyList<NameSourceIndex.Source> sources = NameSourceIndex.Find(category, name);
                    foreach (NameSourceIndex.Source source in sources)
                    {
                        string key = string.Join("", new[]
                        {
                            name, status,
                            source.PackageId, source.ModName, source.Origin, source.SourceKind,
                            source.ExpandedFrom,
                            source.ExpandedCount.ToString(CultureInfo.InvariantCulture)
                        });
                        if (!rows.TryGetValue(key, out ReportRow row))
                        {
                            row = new ReportRow { Name = name, Source = source, Status = status };
                            rows[key] = row;
                            order.Add(row);
                        }
                        if (!row.Categories.Contains(category)) row.Categories.Add(category);
                    }
                }
            }

            public void Write(StringBuilder sb)
            {
                foreach (ReportRow row in order)
                    row.Categories.Sort(CompareCategory);
                order.Sort(CompareRow);

                foreach (ReportRow row in order)
                {
                    sb.Append(CsvField.Quote(string.Join("|", row.Categories.ToArray()))).Append(',')
                        .Append(CsvField.Quote(row.Categories.Count.ToString(CultureInfo.InvariantCulture))).Append(',')
                        .Append(CsvField.Quote(row.Name)).Append(',')
                        .Append(CsvField.Quote(NameSourceIndex.ScriptOf(row.Name))).Append(',')
                        .Append(CsvField.Quote(NameSourceIndex.FormOf(row.Name))).Append(',')
                        .Append(CsvField.Quote(row.Source.PackageId)).Append(',')
                        .Append(CsvField.Quote(row.Source.ModName)).Append(',')
                        .Append(CsvField.Quote(row.Source.Origin)).Append(',')
                        .Append(CsvField.Quote(row.Source.SourceKind)).Append(',')
                        .Append(CsvField.Quote(row.Source.ExpandedFrom)).Append(',')
                        .Append(CsvField.Quote(row.Source.ExpandedCount.ToString(CultureInfo.InvariantCulture))).Append(',')
                        .AppendLine(CsvField.Quote(row.Status));
                }
            }

            private static int CompareCategory(string a, string b)
            {
                int ia = Array.IndexOf(CategoryOrder, a);
                int ib = Array.IndexOf(CategoryOrder, b);
                if (ia < 0) ia = int.MaxValue;
                if (ib < 0) ib = int.MaxValue;
                if (ia != ib) return ia.CompareTo(ib);
                return string.CompareOrdinal(a, b);
            }

            private static int CompareRow(ReportRow a, ReportRow b)
            {
                int c = CompareCategory(a.Categories[0], b.Categories[0]);
                if (c != 0) return c;
                c = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                if (c != 0) return c;
                return string.CompareOrdinal(a.Source.PackageId, b.Source.PackageId);
            }
        }

        private static void AppendReportHeader(StringBuilder sb)
        {
            sb.AppendLine("categories,categoryCount,name,script,form,packageId,modName,origin,sourceKind,expandedFrom,expandedCount,status");
        }

        private static bool HasAsciiLetter(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            foreach (char c in value)
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')) return true;
            return false;
        }

        private enum NickGender { Male, Female, Unisex }
    }

    public static class MissingDevActions
    {
        private sealed class ReferenceComparer<T> : IEqualityComparer<T> where T : class
        {
            public static readonly ReferenceComparer<T> Instance = new ReferenceComparer<T>();

            public bool Equals(T x, T y) => ReferenceEquals(x, y);

            public int GetHashCode(T obj) => RuntimeHelpers.GetHashCode(obj);
        }

        private static readonly Dictionary<DebugActionAttribute, DeveloperActionMetadata> MetadataByAttribute =
            new Dictionary<DebugActionAttribute, DeveloperActionMetadata>(
                ReferenceComparer<DebugActionAttribute>.Instance);
        private static readonly Dictionary<DebugActionNode, DeveloperActionMetadata> MetadataByNode =
            new Dictionary<DebugActionNode, DeveloperActionMetadata>();
        private static readonly Dictionary<string, string> LabelKeys =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> DynamicDescriptions =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public static string Observe(MethodInfo method, DebugActionAttribute attribute)
        {
            if (method == null || attribute == null) return null;

            string originalLabel = string.IsNullOrEmpty(attribute.name)
                ? GenText.SplitCamelCase(method.Name)
                : attribute.name;
            string specificKey = MakeKey(method);
            string legacyKey = "Namae_DevAction_" + method.Name;
            string effectiveKey = specificKey;
            if (!specificKey.CanTranslate()
                && method.DeclaringType?.Assembly?.GetName().Name == "Assembly-CSharp"
                && legacyKey.CanTranslate())
            {
                effectiveKey = legacyKey;
            }

            string category = attribute.category ?? "General";
            bool translated = effectiveKey.CanTranslate();
            string translatedLabel = translated
                ? effectiveKey.TranslateSimple()
                : null;
            var metadata = new DeveloperActionMetadata(originalLabel, category, effectiveKey,
                translatedLabel, new[] { method }, DescriptionKeyFor(effectiveKey),
                StableTranslationKey.ForDeveloperCategory(category));
            MetadataByAttribute[attribute] = metadata;
DeveloperTranslationReport.Observe("action", metadata);
            DeveloperTranslationReport.ObserveCategory(metadata);

            if (translated)
            {
                RegisterLabelKey(originalLabel, metadata.TranslatedLabel, effectiveKey);
                return metadata.TranslatedLabel;
            }

            return null;
        }

        public static string ObserveOutput(MethodInfo method, DebugOutputAttribute attribute)
        {
            if (method == null || attribute == null) return null;
            string original = string.IsNullOrEmpty(attribute.name)
                ? GenText.SplitCamelCase(method.Name)
                : attribute.name;
            string specificKey = MakeOutputKey(method);
            string legacyKey = "Namae_DevOutput_" + method.Name;
            string effectiveKey = specificKey.CanTranslate() || !legacyKey.CanTranslate()
                ? specificKey
                : legacyKey;

            string category = attribute.category ?? "Outputs";
            bool translated = effectiveKey.CanTranslate();
            string translatedLabel = translated ? effectiveKey.TranslateSimple() : null;
            var metadata = new DeveloperActionMetadata(original, category, effectiveKey,
                translatedLabel, new[] { method }, DescriptionKeyFor(effectiveKey),
                StableTranslationKey.ForDeveloperCategory(category));
            DeveloperTranslationReport.Observe("output", metadata);
            DeveloperTranslationReport.ObserveCategory(metadata);
            DevMenuDescriptions.Register(original, translated ? translatedLabel : original, effectiveKey);
            return translated ? translatedLabel : null;
        }

        public static string ObserveDynamic(DebugActionNode node)
        {
            if (node == null || string.IsNullOrEmpty(node.label)) return null;
            if (!HasAsciiLetter(node.label)) return null;

            if (node.settingsField != null)
            {
                string specificSettingKey = StableTranslationKey.ForDeveloperSetting(node.settingsField);
                string legacySettingKey = "Namae_DevSetting_" + node.settingsField.DeclaringType.Name
                    + "_" + node.settingsField.Name;
                string settingKey = specificSettingKey.CanTranslate() || !legacySettingKey.CanTranslate()
                    ? specificSettingKey
                    : legacySettingKey;
                bool settingTranslated = settingKey.CanTranslate();
                string settingLabel = settingTranslated ? settingKey.TranslateSimple() : null;
                SetMetadata(node, settingKey, settingLabel, new[] { node.settingsField });
                DeveloperActionMetadata metadata = MetadataByNode[node];
                DeveloperTranslationReport.Observe("setting", metadata);
                if (settingTranslated)
                {
                    RegisterLabelKey(node.label, settingLabel, settingKey);
                    RegisterDynamicDescription(node, settingLabel);
                    return settingLabel;
                }
                return null;
            }

            if (node.action?.Method != null && IsUnderTab(node, "Outputs"))
            {
                MethodInfo outputMethod = node.action.Method;
                string specificOutputKey = MakeOutputKey(outputMethod);
                string legacyOutputKey = "Namae_DevOutput_" + outputMethod.Name;
                string outputKey = specificOutputKey.CanTranslate() || !legacyOutputKey.CanTranslate()
                    ? specificOutputKey
                    : legacyOutputKey;
                bool outputTranslated = outputKey.CanTranslate();
                string outputLabel = outputTranslated ? outputKey.TranslateSimple() : null;
                SetMetadata(node, outputKey, outputLabel, new[] { outputMethod });
                DeveloperActionMetadata metadata = MetadataByNode[node];
                DeveloperTranslationReport.Observe("output", metadata);
                if (outputTranslated)
                {
                    RegisterLabelKey(node.label, outputLabel, outputKey);
                    RegisterDynamicDescription(node, outputLabel);
                    return outputLabel;
                }
                return null;
            }

            string translatedDef = TranslateDynamicDefLabel(node.label);
            if (!string.IsNullOrEmpty(translatedDef) && translatedDef != node.label)
            {
                SetMetadata(node, null, translatedDef, null);
                RegisterLabelKey(node.label, translatedDef, string.Empty);
                RegisterDynamicDescription(node, translatedDef);
                return translatedDef;
            }

            if (node.children != null && node.children.Count > 0
                && node.action == null && node.pawnAction == null && node.childGetter == null)
            {
                string nodeKey = StableTranslationKey.ForDeveloperNode(node.label);
                if (string.IsNullOrEmpty(nodeKey)) return null;
                bool nodeTranslated = nodeKey.CanTranslate();
                string nodeLabel = nodeTranslated ? nodeKey.TranslateSimple() : null;
                SetMetadata(node, nodeKey, nodeLabel, SourceMembersFor(node));
                DeveloperActionMetadata metadata = MetadataByNode[node];
                DeveloperTranslationReport.Observe("submenu", metadata);
                if (nodeTranslated)
                {
                    RegisterLabelKey(node.label, nodeLabel, nodeKey);
                    return nodeLabel;
                }
                return null;
            }

            MethodInfo method = node.action?.Method
                ?? node.pawnAction?.Method
                ?? node.childGetter?.Method;
            if (method == null) return null;

            string key = MakeKey(method) + "_Label_" + StableHash(node.label).ToString("X8");
            bool dynamicTranslated = key.CanTranslate();
            string dynamicLabel = dynamicTranslated ? key.TranslateSimple() : null;
            SetMetadata(node, key, dynamicLabel, new[] { method }, node.category ?? "Dynamic");
            DeveloperActionMetadata dynamicMetadata = MetadataByNode[node];
DeveloperTranslationReport.Observe("dynamic-node", dynamicMetadata);
            if (dynamicTranslated)
            {
                RegisterLabelKey(node.label, dynamicLabel, key);
                return dynamicLabel;
            }

            return null;
        }

        internal static IEnumerable<MemberInfo> SourceMembersFor(DebugActionNode node)
        {
            var members = new HashSet<MemberInfo>();
            CollectSourceMembers(node, members);
            return members;
        }

        private static void CollectSourceMembers(DebugActionNode node, ISet<MemberInfo> members)
        {
            if (node == null) return;
            if (node.sourceAttribute != null
                && MetadataByAttribute.TryGetValue(node.sourceAttribute,
                    out DeveloperActionMetadata attributeMetadata))
            {
                foreach (MemberInfo member in attributeMetadata.SourceMembers)
                    members.Add(member);
            }
            if (node.settingsField != null) members.Add(node.settingsField);
            if (node.action?.Method != null) members.Add(node.action.Method);
            if (node.pawnAction?.Method != null) members.Add(node.pawnAction.Method);
            if (node.childGetter?.Method != null) members.Add(node.childGetter.Method);
            if (node.children == null) return;
            foreach (DebugActionNode child in node.children) CollectSourceMembers(child, members);
        }

        public static string DescriptionForLabel(string label)
        {
            if (string.IsNullOrEmpty(label)) return null;

            string normalized = label.Trim();
            if (normalized.StartsWith("T: ", StringComparison.Ordinal)) normalized = normalized.Substring(3);
            if (normalized.EndsWith("...", StringComparison.Ordinal))
                normalized = normalized.Substring(0, normalized.Length - 3);
            int separator = normalized.LastIndexOf('\\');
            if (separator >= 0 && separator + 1 < normalized.Length)
                normalized = normalized.Substring(separator + 1);

            if (DynamicDescriptions.TryGetValue(normalized, out string dynamicDescription))
                return dynamicDescription;

            if (!LabelKeys.TryGetValue(normalized, out string key)) return null;
            string descriptionKey = DescriptionKeyFor(key);
            if (string.IsNullOrEmpty(descriptionKey)) return null;
            return descriptionKey.CanTranslate() ? descriptionKey.TranslateSimple() : null;
        }

        private static void RegisterLabelKey(string original, string translated, string key)
        {
            if (!string.IsNullOrEmpty(original)) LabelKeys[original] = key;
            if (!string.IsNullOrEmpty(translated)) LabelKeys[translated] = key;
        }

        public static string TranslationFor(DebugActionNode node)
        {
            if (node == null) return null;
            if (MetadataByNode.TryGetValue(node, out DeveloperActionMetadata metadata))
                return metadata.TranslatedLabel;
            if (node.sourceAttribute != null
                && MetadataByAttribute.TryGetValue(node.sourceAttribute,
                    out DeveloperActionMetadata attributeMetadata))
                return attributeMetadata.TranslatedLabel;
            string key = null;
            if (string.IsNullOrEmpty(key) && node.parent != null && node.parent.IsRoot)
            {
                if (node.label == "Settings") key = "Namae_DevTab_Settings";
                else if (node.label == "Outputs") key = "Namae_DevTab_Outputs";
            }
            if (string.IsNullOrEmpty(key) && node.settingsField != null)
            {
                string specificSettingKey = StableTranslationKey.ForDeveloperSetting(node.settingsField);
                string legacySettingKey = "Namae_DevSetting_" + node.settingsField.DeclaringType.Name
                    + "_" + node.settingsField.Name;
                key = specificSettingKey.CanTranslate() || !legacySettingKey.CanTranslate()
                    ? specificSettingKey
                    : legacySettingKey;
            }
            if (string.IsNullOrEmpty(key) && node.action?.Method != null
                && IsUnderTab(node, "Outputs"))
            {
                string specificOutputKey = MakeOutputKey(node.action.Method);
                string legacyOutputKey = "Namae_DevOutput_" + node.action.Method.Name;
                if (specificOutputKey.CanTranslate()) key = specificOutputKey;
                else if (legacyOutputKey.CanTranslate()) key = legacyOutputKey;
            }
            return !string.IsNullOrEmpty(key) && key.CanTranslate() ? key.TranslateSimple() : null;
        }

        public static string DescriptionFor(DebugActionNode node)
        {
            if (node == null) return null;
            string key = null;
            string descriptionKey = null;
            if (node.sourceAttribute != null
                && MetadataByAttribute.TryGetValue(node.sourceAttribute,
                    out DeveloperActionMetadata attributeMetadata))
            {
                key = attributeMetadata.TranslationKey;
                descriptionKey = attributeMetadata.DescriptionKey;
            }
            if (string.IsNullOrEmpty(key)
                && MetadataByNode.TryGetValue(node, out DeveloperActionMetadata metadata))
            {
                key = metadata.TranslationKey;
                descriptionKey = metadata.DescriptionKey;
            }
            if (string.IsNullOrEmpty(key)) return InteractionDescriptionFor(node);

            string specific = null;
            descriptionKey ??= DescriptionKeyFor(key);
            if (!string.IsNullOrEmpty(descriptionKey))
            {
                if (descriptionKey.CanTranslate()) specific = descriptionKey.TranslateSimple();
            }

            string interaction = InteractionDescriptionFor(node);
            if (string.IsNullOrEmpty(specific)) return interaction;
            return string.IsNullOrEmpty(interaction) ? specific : specific + "\n\n" + interaction;
        }

        private static string InteractionDescriptionFor(DebugActionNode node)
        {
            if (node.settingsField != null) return "Namae_DevActionHelp_Toggle".TranslateSimple();
            if (node.childGetter != null || (node.children != null && node.children.Count > 0))
                return "Namae_DevActionHelp_Submenu".TranslateSimple();
            if (node.pawnAction != null || node.actionType == DebugActionType.ToolMapForPawns)
                return "Namae_DevActionHelp_SelectPawn".TranslateSimple();

            switch (node.actionType)
            {
                case DebugActionType.ToolMap:
                    return "Namae_DevActionHelp_SelectMap".TranslateSimple();
                case DebugActionType.ToolWorld:
                    return "Namae_DevActionHelp_SelectWorld".TranslateSimple();
                default:
                    return "Namae_DevActionHelp_Immediate".TranslateSimple();
            }
        }

        private static void RegisterDynamicDescription(DebugActionNode node, string translated)
        {
            string description = InteractionDescriptionFor(node);
            if (string.IsNullOrEmpty(description)) return;
            if (!string.IsNullOrEmpty(node.label)) DynamicDescriptions[node.label.Trim()] = description;
            if (!string.IsNullOrEmpty(translated)) DynamicDescriptions[translated.Trim()] = description;
        }

        private static void SetMetadata(DebugActionNode node, string key, string translated,
            IEnumerable<MemberInfo> sourceMembers, string category = null)
        {
            if (node == null) return;
            string effectiveCategory = category ?? node.category ?? string.Empty;
            MetadataByNode[node] = new DeveloperActionMetadata(node.label, effectiveCategory,
                key, translated, sourceMembers, DescriptionKeyFor(key),
                StableTranslationKey.ForDeveloperCategory(effectiveCategory));
        }

        private static string DescriptionKeyFor(string key)
        {
            const string prefix = "Namae_DevAction_";
            if (string.IsNullOrEmpty(key) || !key.StartsWith(prefix, StringComparison.Ordinal))
                return null;
            return "Namae_DevActionDesc_" + key.Substring(prefix.Length);
        }

        private static bool IsUnderTab(DebugActionNode node, string tabLabel)
        {
            for (DebugActionNode current = node?.parent; current != null; current = current.parent)
            {
                if (current.parent != null && current.parent.IsRoot
                    && string.Equals(current.label, tabLabel, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static string TranslateDynamicDefLabel(string label)
        {
            string suffix = string.Empty;
            string name = label;
            if (name.EndsWith(" (minified)", StringComparison.Ordinal))
            {
                suffix = " (minified)";
                name = name.Substring(0, name.Length - suffix.Length);
            }
            else if (name.EndsWith(" [NO]", StringComparison.Ordinal))
            {
                suffix = " [NO]";
                name = name.Substring(0, name.Length - suffix.Length);
            }

            string translated = FindDefLabel(DefDatabase<ThingDef>.GetNamedSilentFail(name));
            if (translated == null) translated = FindDefLabel(DefDatabase<MentalStateDef>.GetNamedSilentFail(name));
            if (translated == null) translated = FindDefLabel(DefDatabase<InspirationDef>.GetNamedSilentFail(name));
            return translated == null ? null : translated + suffix;
        }

        private static string FindDefLabel(Def def)
        {
            return def == null ? null : def.LabelCap.ToString();
        }

        private static string MakeKey(MethodInfo method)
        {
            Assembly assembly = method.DeclaringType?.Assembly;
            return "Namae_DevAction_"
                + Safe(assembly?.GetName().Name ?? "unknown") + "_"
                + Safe(method.DeclaringType?.FullName ?? "unknown") + "_"
                + Safe(method.Name);
        }

        private static string MakeOutputKey(MethodInfo method)
        {
            return StableTranslationKey.ForDeveloperOutput(method);
        }

        private static string Safe(string value)
        {
            var sb = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            }
            return sb.ToString();
        }

        private static uint StableHash(string value)
        {
            uint hash = 2166136261;
            foreach (char c in value)
            {
                hash ^= c;
                hash *= 16777619;
            }
            return hash;
        }

        private static bool HasAsciiLetter(string value)
        {
            foreach (char c in value)
            {
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')) return true;
            }
            return false;
        }

    }

    public static class MissingDevTooltips
    {
        public static void Observe(string tooltip, string translationKey, MethodInfo sourceMethod)
        {
            if (string.IsNullOrWhiteSpace(tooltip)) return;
            DeveloperTranslationReport.Observe("toolbar-tooltip", tooltip.Trim(),
                translationKey, sourceMethod, null);
        }

    }
}
