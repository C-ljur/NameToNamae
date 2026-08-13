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
    // Tracks English names with no translation in the active pack.
    public static class MissingNames
    {
        public static readonly HashSet<string> FirstMale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> FirstFemale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> Last = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> NickMale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> NickFemale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> NickUnisex = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> NewFirstMale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> NewFirstFemale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> NewLast = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> NewNickMale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> NewNickFemale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> NewNickUnisex = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> RulePackFirstMale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> RulePackFirstFemale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> RulePackLast = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> RulePackNickMale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> RulePackNickFemale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> RulePackNickUnisex = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> AnimalMale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> AnimalFemale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> AnimalUnisex = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> NewAnimalMale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> NewAnimalFemale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> NewAnimalUnisex = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> SkippedFirstMale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> SkippedFirstFemale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> SkippedLast = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> SkippedNickMale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> SkippedNickFemale = new HashSet<string>(StringComparer.Ordinal);
        public static readonly HashSet<string> SkippedNickUnisex = new HashSet<string>(StringComparer.Ordinal);

        public static HashSet<string> SkippedNames()
        {
            var all = new HashSet<string>(StringComparer.Ordinal);
            all.UnionWith(SkippedFirstMale); all.UnionWith(SkippedFirstFemale); all.UnionWith(SkippedLast);
            all.UnionWith(SkippedNickMale); all.UnionWith(SkippedNickFemale); all.UnionWith(SkippedNickUnisex);
            return all;
        }

        public static int SkippedTotal =>
            SkippedFirstMale.Count + SkippedFirstFemale.Count + SkippedLast.Count
            + SkippedNickMale.Count + SkippedNickFemale.Count + SkippedNickUnisex.Count;

        public static int Total =>
            FirstMale.Count + FirstFemale.Count + Last.Count + NickMale.Count + NickFemale.Count + NickUnisex.Count;
        public static int NewTotal =>
            NewFirstMale.Count + NewFirstFemale.Count + NewLast.Count + NewNickMale.Count + NewNickFemale.Count + NewNickUnisex.Count;
        public static int RulePackTotal =>
            RulePackFirstMale.Count + RulePackFirstFemale.Count + RulePackLast.Count
            + RulePackNickMale.Count + RulePackNickFemale.Count + RulePackNickUnisex.Count;
        public static int AnimalTotal => AnimalMale.Count + AnimalFemale.Count + AnimalUnisex.Count;
        public static int NewAnimalTotal => NewAnimalMale.Count + NewAnimalFemale.Count + NewAnimalUnisex.Count;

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
                        + $"(FM={NewFirstMale.Count} FF={NewFirstFemale.Count} Last={NewLast.Count} "
                        + $"NM={NewNickMale.Count} NF={NewNickFemale.Count} NU={NewNickUnisex.Count}).");
                }
                if (RulePackTotal > 0)
                {
                    Log.Message($"[Namae] {RulePackTotal} generated rule-pack fragment(s) are tracked separately "
                        + "from new full-name rows.");
                }

                if (Total > 0)
                {
                    Log.Warning($"[Namae] {Total} untranslated name(s) detected in loaded content "
                        + $"(FM={FirstMale.Count} FF={FirstFemale.Count} Last={Last.Count} "
                        + $"NM={NickMale.Count} NF={NickFemale.Count} NU={NickUnisex.Count}). "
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
            FirstMale.Clear(); FirstFemale.Clear(); Last.Clear(); NickMale.Clear(); NickFemale.Clear(); NickUnisex.Clear();
            NewFirstMale.Clear(); NewFirstFemale.Clear(); NewLast.Clear(); NewNickMale.Clear(); NewNickFemale.Clear(); NewNickUnisex.Clear();
            RulePackFirstMale.Clear(); RulePackFirstFemale.Clear(); RulePackLast.Clear();
            RulePackNickMale.Clear(); RulePackNickFemale.Clear(); RulePackNickUnisex.Clear();
            AnimalMale.Clear(); AnimalFemale.Clear(); AnimalUnisex.Clear();
            NewAnimalMale.Clear(); NewAnimalFemale.Clear(); NewAnimalUnisex.Clear();
            SkippedFirstMale.Clear(); SkippedFirstFemale.Clear(); SkippedLast.Clear();
            SkippedNickMale.Clear(); SkippedNickFemale.Clear(); SkippedNickUnisex.Clear();
            foreach (NameDictionaries.SkipRule rule in NameDictionaries.SkipRules) rule.Matches = 0;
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
            ScanAnimalFile(english, "Names/Animal_Male", "AnimalMale", NameDictionaries.AnimalMale,
                NameDictionaries.AnimalMaleRows, AnimalMale, NewAnimalMale);
            ScanAnimalFile(english, "Names/Animal_Female", "AnimalFemale", NameDictionaries.AnimalFemale,
                NameDictionaries.AnimalFemaleRows, AnimalFemale, NewAnimalFemale);
            ScanAnimalFile(english, "Names/Animal_Unisex", "AnimalUnisex", NameDictionaries.AnimalUnisex,
                NameDictionaries.AnimalUnisexRows, AnimalUnisex, NewAnimalUnisex);
        }

        private static void ScanAnimalFile(LoadedLanguage english, string file, string category,
            Dictionary<string, string> translated, HashSet<string> rows,
            HashSet<string> untranslated, HashSet<string> newNames)
        {
            if (!english.TryGetStringsFromFile(file, out List<string> names)) return;
            foreach (string name in names)
            {
                if (!HasAsciiLetter(name)) continue;
                NameSourceIndex.AddBaseName(category, name);
                if (!rows.Contains(name)) newNames.Add(name);
                else if (!translated.ContainsKey(name)) untranslated.Add(name);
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
            if (!HasAsciiLetter(v) || NameDictionaries.HumanTranslationValues.Contains(v)) return;
            if (NameDictionaries.IsSkipped(v))
            {
                (female ? SkippedFirstFemale : SkippedFirstMale).Add(v);
                return;
            }
            if (female)
            {
                if (NameDictionaries.FirstFemaleValues.Contains(v)) return;
                if (!NameDictionaries.FirstFemaleRows.Contains(v)) AddNew("FirstFemale", v, NewFirstFemale, RulePackFirstFemale);
                else if (!NameDictionaries.FirstFemale.ContainsKey(v)) FirstFemale.Add(v);
            }
            else
            {
                if (NameDictionaries.FirstMaleValues.Contains(v)) return;
                if (!NameDictionaries.FirstMaleRows.Contains(v)) AddNew("FirstMale", v, NewFirstMale, RulePackFirstMale);
                else if (!NameDictionaries.FirstMale.ContainsKey(v)) FirstMale.Add(v);
            }
        }

        private static void NoteNick(string v, NickGender g)
        {
            if (!HasAsciiLetter(v) || NameDictionaries.HumanTranslationValues.Contains(v)) return;
            if (g == NickGender.Male && NameDictionaries.NickMaleValues.Contains(v)) return;
            if (g == NickGender.Female && NameDictionaries.NickFemaleValues.Contains(v)) return;
            if (NickCoveredCommon(v)) return;
            if (NameDictionaries.IsSkipped(v))
            {
                if (g == NickGender.Male) SkippedNickMale.Add(v);
                else if (g == NickGender.Female) SkippedNickFemale.Add(v);
                else SkippedNickUnisex.Add(v);
                return;
            }
            switch (g)
            {
                case NickGender.Male:
                    if (!NameDictionaries.NickMaleRows.Contains(v)) AddNew("NickMale", v, NewNickMale, RulePackNickMale);
                    else if (!NameDictionaries.NickMale.ContainsKey(v)) NickMale.Add(v);
                    break;
                case NickGender.Female:
                    if (!NameDictionaries.NickFemaleRows.Contains(v)) AddNew("NickFemale", v, NewNickFemale, RulePackNickFemale);
                    else if (!NameDictionaries.NickFemale.ContainsKey(v)) NickFemale.Add(v);
                    break;
                default:
                    if (!NameDictionaries.NickUnisexRows.Contains(v)) AddNew("NickUnisex", v, NewNickUnisex, RulePackNickUnisex);
                    else NickUnisex.Add(v);
                    break;
            }
        }

        // Covered without a gendered nick entry.
        private static bool NickCoveredCommon(string v)
        {
            return NameDictionaries.NickUnisex.ContainsKey(v)
                || NameDictionaries.Last.ContainsKey(v)
                || NameDictionaries.FirstMale.ContainsKey(v)
                || NameDictionaries.FirstFemale.ContainsKey(v);
        }

        private static void NoteLast(string v)
        {
            if (!HasAsciiLetter(v) || NameDictionaries.HumanTranslationValues.Contains(v)) return;
            if (NameDictionaries.IsSkipped(v)) { SkippedLast.Add(v); return; }
            if (!NameDictionaries.LastRows.Contains(v)) AddNew("Last", v, NewLast, RulePackLast);
            else if (!NameDictionaries.Last.ContainsKey(v)) Last.Add(v);
        }

        private static void AddNew(string category, string value, HashSet<string> fullNames,
            HashSet<string> rulePackParts)
        {
            if (NameSourceIndex.IsRulePackPart(category, value)) rulePackParts.Add(value);
            else fullNames.Add(value);
        }

        public static string Export()
        {
            var sb = new StringBuilder();
            AppendReportHeader(sb);
            var folder = new RowFolder();
            folder.Add("FirstMale", FirstMale, "untranslated");
            folder.Add("FirstFemale", FirstFemale, "untranslated");
            folder.Add("Last", Last, "untranslated");
            folder.Add("NickMale", NickMale, "untranslated");
            folder.Add("NickFemale", NickFemale, "untranslated");
            folder.Add("NickUnisex", NickUnisex, "untranslated");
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
            folder.Add("FirstMale", NewFirstMale, "new");
            folder.Add("FirstFemale", NewFirstFemale, "new");
            folder.Add("Last", NewLast, "new");
            folder.Add("NickMale", NewNickMale, "new");
            folder.Add("NickFemale", NewNickFemale, "new");
            folder.Add("NickUnisex", NewNickUnisex, "new");
            folder.Add("FirstMale", RulePackFirstMale, "generated-fragment");
            folder.Add("FirstFemale", RulePackFirstFemale, "generated-fragment");
            folder.Add("Last", RulePackLast, "generated-fragment");
            folder.Add("NickMale", RulePackNickMale, "generated-fragment");
            folder.Add("NickFemale", RulePackNickFemale, "generated-fragment");
            folder.Add("NickUnisex", RulePackNickUnisex, "generated-fragment");
            folder.Add("FirstMale", SkippedFirstMale, "skipped-by-pack");
            folder.Add("FirstFemale", SkippedFirstFemale, "skipped-by-pack");
            folder.Add("Last", SkippedLast, "skipped-by-pack");
            folder.Add("NickMale", SkippedNickMale, "skipped-by-pack");
            folder.Add("NickFemale", SkippedNickFemale, "skipped-by-pack");
            folder.Add("NickUnisex", SkippedNickUnisex, "skipped-by-pack");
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
            folder.Add("AnimalMale", untranslated ? AnimalMale : NewAnimalMale, status);
            folder.Add("AnimalFemale", untranslated ? AnimalFemale : NewAnimalFemale, status);
            folder.Add("AnimalUnisex", untranslated ? AnimalUnisex : NewAnimalUnisex, status);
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
        private sealed class Entry
        {
            public string PackageId;
            public string AssemblyName;
            public string TypeName;
            public string MethodName;
            public string Key;
            public string Label;
            public string Category;
        }

        private static readonly Dictionary<string, Entry> Entries =
            new Dictionary<string, Entry>(StringComparer.Ordinal);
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

        public static int Count => Entries.Count;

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

            if (!Entries.ContainsKey(specificKey))
            {
                Assembly assembly = method.DeclaringType?.Assembly;
                Entries.Add(specificKey, new Entry
                {
                    PackageId = PackageIdFor(assembly),
                    AssemblyName = assembly?.GetName().Name ?? "unknown",
                    TypeName = method.DeclaringType?.FullName ?? "unknown",
                    MethodName = method.Name,
                    Key = specificKey,
                    Label = originalLabel,
                    Category = attribute.category ?? "General"
                });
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

            if (!Entries.ContainsKey(key))
            {
                Assembly assembly = method.DeclaringType?.Assembly;
                Entries.Add(key, new Entry
                {
                    PackageId = PackageIdFor(assembly),
                    AssemblyName = assembly?.GetName().Name ?? "unknown",
                    TypeName = method.DeclaringType?.FullName ?? "unknown",
                    MethodName = method.Name,
                    Key = key,
                    Label = node.label,
                    Category = node.category ?? "Dynamic"
                });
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

        public static string Export()
        {
            var rows = new List<Entry>(Entries.Values);
            rows.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));

            var sb = new StringBuilder();
            sb.AppendLine("packageId,assembly,type,method,key,englishLabel,category,translation");
            foreach (Entry e in rows)
            {
                sb.Append(CsvField.Quote(e.PackageId)).Append(',')
                    .Append(CsvField.Quote(e.AssemblyName)).Append(',')
                    .Append(CsvField.Quote(e.TypeName)).Append(',')
                    .Append(CsvField.Quote(e.MethodName)).Append(',')
                    .Append(CsvField.Quote(e.Key)).Append(',')
                    .Append(CsvField.Quote(e.Label)).Append(',')
                    .Append(CsvField.Quote(e.Category)).Append(',')
                    .AppendLine(CsvField.Quote(string.Empty));
            }

            string path = Path.Combine(MissingNames.OutputFolder(), "NewDevActions.csv");
            try
            {
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
                Log.Message($"[Namae] exported {rows.Count} untranslated developer actions to {path}");
            }
            catch (Exception e)
            {
                Log.Error("[Namae] developer-action export failed: " + e);
            }
            return path;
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

        private static string PackageIdFor(Assembly assembly)
        {
            if (assembly == null) return "unknown";
            if (assembly.GetName().Name == "Assembly-CSharp") return "ludeon.rimworld";
            foreach (ModContentPack mod in LoadedModManager.RunningMods)
            {
                if (mod?.assemblies?.loadedAssemblies != null
                    && mod.assemblies.loadedAssemblies.Contains(assembly))
                {
                    return mod.PackageId;
                }
            }
            return "unknown";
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
        private sealed class Entry
        {
            public string Tooltip;
            public string TranslationKey;
            public bool Translated;
        }

        private static readonly Dictionary<string, Entry> Entries =
            new Dictionary<string, Entry>(StringComparer.Ordinal);

        public static int Count => Entries.Count;

        public static int UntranslatedCount
        {
            get
            {
                int count = 0;
                foreach (Entry entry in Entries.Values)
                    if (!entry.Translated) count++;
                return count;
            }
        }

        public static void Observe(string tooltip, string translationKey, MethodInfo sourceMethod)
        {
            if (string.IsNullOrWhiteSpace(tooltip)) return;

            string normalized = tooltip.Trim();
            DeveloperTranslationReport.Observe("toolbar-tooltip", normalized, translationKey,
                sourceMethod, null);
            if (Entries.ContainsKey(normalized)) return;

            Entries.Add(normalized, new Entry
            {
                Tooltip = normalized,
                TranslationKey = translationKey ?? string.Empty,
                Translated = !string.IsNullOrEmpty(translationKey) && translationKey.CanTranslate()
            });
        }

        public static string Export()
        {
            var rows = new List<Entry>(Entries.Values);
            rows.Sort((a, b) => string.Compare(a.Tooltip, b.Tooltip, StringComparison.OrdinalIgnoreCase));

            var sb = new StringBuilder();
            sb.AppendLine("tooltip,translationKey,status");
            foreach (Entry entry in rows)
            {
                sb.Append(CsvField.Quote(entry.Tooltip)).Append(',')
                    .Append(CsvField.Quote(entry.TranslationKey)).Append(',')
                    .AppendLine(CsvField.Quote(entry.Translated ? "translated" : "untranslated"));
            }

            string path = Path.Combine(MissingNames.OutputFolder(), "DevTooltips.csv");
            try
            {
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
                Log.Message($"[Namae] exported {rows.Count} developer tooltip(s) "
                    + $"({UntranslatedCount} untranslated) to {path}");
            }
            catch (Exception e)
            {
                Log.Error("[Namae] developer-tooltip export failed: " + e);
            }
            return path;
        }

    }
}
