using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Namae
{
    internal static class RichTextTruncator
    {
        private sealed class Token
        {
            internal string Raw;
            internal bool IsTag;
        }

        private sealed class OpenTag
        {
            internal string Name;
        }

        internal static string Truncate(string text, float width,
            Func<string, float> measure, Dictionary<string, string> cache = null)
        {
            if (text == null || measure == null) return text;
            if (cache != null && cache.TryGetValue(text, out string cached)) return cached;
            if (measure(text) <= width)
                return Cache(text, text, cache);

            string result = ContainsTags(text)
                ? TruncateRichText(text, width, measure)
                : TruncatePlainText(text, width, measure);
            return Cache(text, result, cache);
        }

        private static string TruncateRichText(string text, float width,
            Func<string, float> measure)
        {
            int suffixStart = FindProtectedSuffixStart(text);
            if (suffixStart > 0)
            {
                string suffix = text.Substring(suffixStart);
                float suffixWidth = measure(suffix);
                if (suffixWidth < width)
                {
                    string prefix = text.Substring(0, suffixStart);
                    string shortenedPrefix = TruncateRichTextCore(
                        prefix, width - suffixWidth, measure);
                    string combined = shortenedPrefix + suffix;
                    if (measure(combined) <= width) return combined;
                }
            }

            return TruncateRichTextCore(text, width, measure);
        }

        private static string TruncatePlainText(string text, float width,
            Func<string, float> measure)
        {
            if (measure(text) <= width) return text;

            string value = text;
            do
            {
                value = value.Substring(0, value.Length - 1);
            }
            while (value.Length > 0 && measure(value + "...") > width);
            return value + "...";
        }

        private static string TruncateRichTextCore(string text, float width,
            Func<string, float> measure)
        {
            List<Token> tokens = Tokenize(text);
            var accepted = new StringBuilder(text.Length);
            var pending = new List<Token>();
            var openTags = new List<OpenTag>();

            foreach (Token token in tokens)
            {
                if (token.IsTag)
                {
                    pending.Add(token);
                    continue;
                }

                var candidateOpenTags = Clone(openTags);
                string pendingRaw = RawOf(pending);
                foreach (Token pendingToken in pending)
                    ApplyTag(candidateOpenTags, pendingToken.Raw);

                string candidate = accepted + pendingRaw + token.Raw
                    + ClosingTags(candidateOpenTags) + "...";
                if (measure(candidate) > width)
                    return accepted + ClosingTags(openTags) + "...";

                accepted.Append(pendingRaw).Append(token.Raw);
                pending.Clear();
                openTags = candidateOpenTags;
            }

            return accepted + RawOf(pending) + ClosingTags(openTags);
        }

        private static List<Token> Tokenize(string text)
        {
            var tokens = new List<Token>();
            int index = 0;
            while (index < text.Length)
            {
                if (text[index] == '<')
                {
                    int end = text.IndexOf('>', index + 1);
                    if (end >= 0)
                    {
                        tokens.Add(new Token
                        {
                            Raw = text.Substring(index, end - index + 1),
                            IsTag = true
                        });
                        index = end + 1;
                        continue;
                    }
                }

                int nextTag = text.IndexOf('<', index);
                int endOfText = nextTag >= 0 ? nextTag : text.Length;
                string segment = text.Substring(index, endOfText - index);
                int[] starts = StringInfo.ParseCombiningCharacters(segment);
                for (int i = 0; i < starts.Length; i++)
                {
                    int end = i + 1 < starts.Length ? starts[i + 1] : segment.Length;
                    tokens.Add(new Token
                    {
                        Raw = segment.Substring(starts[i], end - starts[i]),
                        IsTag = false
                    });
                }
                index = endOfText;
            }
            return tokens;
        }

        private static int FindProtectedSuffixStart(string text)
        {
            const string colorPrefix = "<color=";
            const string colorSuffix = "</color>";
            int colorStart = text.LastIndexOf(colorPrefix, StringComparison.Ordinal);
            if (colorStart < 0 || !text.EndsWith(colorSuffix, StringComparison.Ordinal))
                return -1;

            int separator = text.LastIndexOf(", ", colorStart, StringComparison.Ordinal);
            if (separator >= 0)
                return separator;

            // Pawn.LabelNoCount colors ", title" together: name<color>, title</color>
            int tagEnd = text.IndexOf('>', colorStart);
            if (tagEnd >= 0 && tagEnd + 2 < text.Length
                && text[tagEnd + 1] == ',' && text[tagEnd + 2] == ' ')
                return colorStart;
            return -1;
        }

        internal static bool ContainsTags(string text)
        {
            return !string.IsNullOrEmpty(text)
                && text.IndexOf('<') >= 0 && text.IndexOf('>') >= 0;
        }

        private static List<OpenTag> Clone(List<OpenTag> source)
        {
            var result = new List<OpenTag>(source.Count);
            foreach (OpenTag tag in source)
                result.Add(new OpenTag { Name = tag.Name });
            return result;
        }

        private static void ApplyTag(List<OpenTag> openTags, string raw)
        {
            string value = raw.Substring(1, raw.Length - 2).Trim();
            if (value.Length == 0 || value.EndsWith("/", StringComparison.Ordinal)) return;

            if (value[0] == '/')
            {
                string closingName = TagName(value.Substring(1));
                for (int i = openTags.Count - 1; i >= 0; i--)
                {
                    if (!string.Equals(openTags[i].Name, closingName, StringComparison.OrdinalIgnoreCase))
                        continue;
                    openTags.RemoveAt(i);
                    break;
                }
                return;
            }

            string name = TagName(value);
            if (name == "br" || name == "quad") return;
            openTags.Add(new OpenTag { Name = name });
        }

        private static string TagName(string value)
        {
            int end = 0;
            while (end < value.Length && !char.IsWhiteSpace(value[end]) && value[end] != '=') end++;
            return value.Substring(0, end);
        }

        private static string ClosingTags(List<OpenTag> openTags)
        {
            var result = new StringBuilder();
            for (int i = openTags.Count - 1; i >= 0; i--)
                result.Append("</").Append(openTags[i].Name).Append('>');
            return result.ToString();
        }

        private static string RawOf(List<Token> tokens)
        {
            var result = new StringBuilder();
            foreach (Token token in tokens) result.Append(token.Raw);
            return result.ToString();
        }

        private static string Cache(string key, string value,
            Dictionary<string, string> cache)
        {
            cache?.Add(key, value);
            return value;
        }
    }
}
