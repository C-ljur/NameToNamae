using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Verse;

namespace Namae
{
    public static class DeveloperTranslationReport
    {
        private sealed class Entry
        {
            public string Kind;
            public string Key;
            public string SourceText;
            public string Category;
            public readonly SortedSet<string> PackageIds = new SortedSet<string>(StringComparer.Ordinal);
            public readonly SortedSet<string> ModNames = new SortedSet<string>(StringComparer.Ordinal);
            public readonly SortedSet<string> AssemblyNames = new SortedSet<string>(StringComparer.Ordinal);
            public readonly SortedSet<string> TypeNames = new SortedSet<string>(StringComparer.Ordinal);
            public readonly SortedSet<string> MemberNames = new SortedSet<string>(StringComparer.Ordinal);
            public readonly SortedSet<string> SourceIdentities = new SortedSet<string>(StringComparer.Ordinal);
        }

        private static readonly Dictionary<string, Entry> Entries =
            new Dictionary<string, Entry>(StringComparer.Ordinal);

        public static int UntranslatedCount
        {
            get
            {
                int count = 0;
                foreach (Entry entry in Entries.Values)
                    if (!entry.Key.CanTranslate()) count++;
                return count;
            }
        }

        public static void Observe(string kind, string sourceText, string key,
            MethodInfo method, string category)
        {
            Observe(kind, sourceText, key, (MemberInfo)method, category);
        }

        public static void Observe(string kind, string sourceText, string key,
            MemberInfo member, string category)
        {
            Observe(kind, sourceText, key,
                member?.DeclaringType?.Assembly, member?.DeclaringType?.FullName,
                member?.Name, category);
        }

        public static void Observe(string kind, string sourceText, string key,
            IEnumerable<MemberInfo> members, string category)
        {
            Entry entry = GetOrCreate(kind, sourceText, key, category);
            if (entry == null || members == null) return;
            foreach (MemberInfo member in members)
            {
                AddSource(entry, member?.DeclaringType?.Assembly,
                    member?.DeclaringType?.FullName, member?.Name);
            }
        }

        public static void Observe(string kind, string sourceText, string key,
            Assembly assembly, string typeName, string memberName, string category)
        {
            Entry entry = GetOrCreate(kind, sourceText, key, category);
            if (entry == null) return;
            AddSource(entry, assembly, typeName, memberName);
        }

        internal static void Observe(string kind, DeveloperActionMetadata metadata)
        {
            if (metadata == null) return;
            Observe(kind, metadata.OriginalLabel, metadata.TranslationKey,
                metadata.SourceMembers, metadata.Category);
        }

        internal static void ObserveCategory(DeveloperActionMetadata metadata)
        {
            if (metadata == null) return;
            Observe("category", metadata.Category, metadata.CategoryKey,
                metadata.SourceMembers, metadata.Category);
        }

        public static string Export()
        {
            var rows = new List<Entry>(Entries.Values);
            rows.Sort((left, right) =>
            {
                int result = string.Compare(left.Kind, right.Kind, StringComparison.OrdinalIgnoreCase);
                if (result != 0) return result;
                result = string.Compare(left.SourceText, right.SourceText, StringComparison.OrdinalIgnoreCase);
                return result != 0 ? result : string.Compare(left.Key, right.Key, StringComparison.Ordinal);
            });

            var output = new StringBuilder();
            output.AppendLine("kind,packageId,modName,assembly,type,member,sourceCount,key,sourceText,category,status,translation");
            foreach (Entry entry in rows)
            {
                bool translated = entry.Key.CanTranslate();
                output.Append(CsvField.Quote(entry.Kind)).Append(',')
                    .Append(CsvField.Quote(JoinedOrUnknown(entry.PackageIds))).Append(',')
                    .Append(CsvField.Quote(JoinedOrUnknown(entry.ModNames))).Append(',')
                    .Append(CsvField.Quote(JoinedOrUnknown(entry.AssemblyNames))).Append(',')
                    .Append(CsvField.Quote(JoinedOrSummary(entry.TypeNames))).Append(',')
                    .Append(CsvField.Quote(JoinedOrSummary(entry.MemberNames))).Append(',')
                    .Append(entry.SourceIdentities.Count).Append(',')
                    .Append(CsvField.Quote(entry.Key)).Append(',')
                    .Append(CsvField.Quote(entry.SourceText)).Append(',')
                    .Append(CsvField.Quote(entry.Category)).Append(',')
                    .Append(CsvField.Quote(translated ? "translated" : "untranslated")).Append(',')
                    .AppendLine(CsvField.Quote(translated ? entry.Key.TranslateSimple() : string.Empty));
            }

            string path = Path.Combine(MissingNames.OutputFolder(), "DeveloperTranslations.csv");
            try
            {
                File.WriteAllText(path, output.ToString(), new UTF8Encoding(true));
                Log.Message($"[Namae] exported {rows.Count} developer UI translation candidates "
                    + $"({UntranslatedCount} untranslated) to {path}");
            }
            catch (Exception exception)
            {
                Log.Error("[Namae] developer UI translation export failed: " + exception);
            }
            return path;
        }

        internal static string PackageIdFor(Assembly assembly)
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

        private static Entry GetOrCreate(string kind, string sourceText, string key,
            string category)
        {
            if (string.IsNullOrWhiteSpace(kind) || string.IsNullOrWhiteSpace(sourceText)
                || string.IsNullOrWhiteSpace(key)) return null;

            string normalizedText = sourceText.Trim();
            string identity = kind + "\n" + key + "\n" + normalizedText;
            if (Entries.TryGetValue(identity, out Entry existing)) return existing;

            var entry = new Entry
            {
                Kind = kind,
                Key = key,
                SourceText = normalizedText,
                Category = category ?? string.Empty
            };
            Entries.Add(identity, entry);
            return entry;
        }

        private static void AddSource(Entry entry, Assembly assembly, string typeName,
            string memberName)
        {
            if (entry == null || assembly == null) return;
            entry.PackageIds.Add(PackageIdFor(assembly));
            entry.ModNames.Add(ModNameFor(assembly));
            string assemblyName = assembly.GetName().Name ?? "unknown";
            entry.AssemblyNames.Add(assemblyName);
            if (!string.IsNullOrEmpty(typeName)) entry.TypeNames.Add(typeName);
            if (!string.IsNullOrEmpty(memberName)) entry.MemberNames.Add(memberName);
            entry.SourceIdentities.Add(assemblyName + "\n" + (typeName ?? string.Empty)
                + "\n" + (memberName ?? string.Empty));
        }

        private static string JoinedOrUnknown(IEnumerable<string> values)
        {
            string joined = string.Join(" | ", values);
            return string.IsNullOrEmpty(joined) ? "unknown" : joined;
        }

        private static string JoinedOrSummary(ICollection<string> values)
        {
            if (values.Count == 0) return "unknown";
            return values.Count <= 4 ? string.Join(" | ", values) : $"multiple ({values.Count})";
        }

        private static string ModNameFor(Assembly assembly)
        {
            if (assembly == null) return "unknown";
            if (assembly.GetName().Name == "Assembly-CSharp")
                return "RimWorld official code (Core/DLC shared assembly)";
            foreach (ModContentPack mod in LoadedModManager.RunningMods)
            {
                if (mod?.assemblies?.loadedAssemblies != null
                    && mod.assemblies.loadedAssemblies.Contains(assembly))
                {
                    return mod.Name ?? mod.PackageId;
                }
            }
            return "unknown";
        }

    }
}
