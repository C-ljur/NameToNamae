namespace Namae
{
    internal sealed class DeveloperActionMetadata
    {
        internal readonly string OriginalLabel;
        internal readonly string Category;
        internal readonly string TranslationKey;
        internal readonly string TranslatedLabel;

        internal DeveloperActionMetadata(string originalLabel, string category,
            string translationKey, string translatedLabel)
        {
            OriginalLabel = originalLabel ?? string.Empty;
            Category = category ?? string.Empty;
            TranslationKey = translationKey;
            TranslatedLabel = translatedLabel;
        }
    }
}
