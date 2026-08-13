using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;

namespace Namae
{
    internal sealed class DeveloperActionMetadata
    {
        internal readonly string OriginalLabel;
        internal readonly string Category;
        internal readonly string TranslationKey;
        internal readonly string TranslatedLabel;
        internal readonly string DescriptionKey;
        internal readonly string CategoryKey;
        internal readonly IReadOnlyList<MemberInfo> SourceMembers;

        internal DeveloperActionMetadata(string originalLabel, string category,
            string translationKey, string translatedLabel)
            : this(originalLabel, category, translationKey, translatedLabel,
                null, null, null)
        {
        }

        internal DeveloperActionMetadata(string originalLabel, string category,
            string translationKey, string translatedLabel,
            IEnumerable<MemberInfo> sourceMembers, string descriptionKey,
            string categoryKey)
        {
            OriginalLabel = originalLabel ?? string.Empty;
            Category = category ?? string.Empty;
            TranslationKey = translationKey;
            TranslatedLabel = translatedLabel;
            DescriptionKey = descriptionKey;
            CategoryKey = categoryKey;

            var members = new List<MemberInfo>();
            if (sourceMembers != null)
            {
                foreach (MemberInfo member in sourceMembers)
                    if (member != null && !members.Contains(member)) members.Add(member);
            }
            SourceMembers = new ReadOnlyCollection<MemberInfo>(members);
        }
    }
}
