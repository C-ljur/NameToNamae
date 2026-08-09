using System;
using System.Text;
using System.Reflection;

namespace Namae
{
    internal static class StableTranslationKey
    {
        internal static string ForDeveloperTooltip(string packageId, string tooltip)
        {
            if (string.IsNullOrWhiteSpace(tooltip)) return null;
            return "Namae_DevTooltip_" + SafePackageId(packageId) + "_"
                + Fnv1a(tooltip.Trim()).ToString("X16");
        }

        internal static string ForDeveloperCategory(string category)
        {
            if (string.IsNullOrWhiteSpace(category)) return null;
            var safe = new StringBuilder(category.Length);
            foreach (char character in category.Trim())
                if (char.IsLetterOrDigit(character)) safe.Append(character);
            return safe.Length == 0 ? null : "Namae_DevCategory_" + safe;
        }

        internal static string ForDeveloperNode(string label)
        {
            if (string.IsNullOrWhiteSpace(label)) return null;
            return "Namae_DevNode_" + Fnv1a(label.Trim()).ToString("X16");
        }

        internal static string ForDeveloperSetting(FieldInfo field)
        {
            if (field == null) return null;
            return "Namae_DevSetting_"
                + Safe(field.DeclaringType?.Assembly?.GetName().Name ?? "unknown") + "_"
                + Safe(field.DeclaringType?.FullName ?? "unknown") + "_"
                + Safe(field.Name);
        }

        internal static string ForDeveloperOutput(MethodInfo method)
        {
            if (method == null) return null;
            return "Namae_DevOutput_"
                + Safe(method.DeclaringType?.Assembly?.GetName().Name ?? "unknown") + "_"
                + Safe(method.DeclaringType?.FullName ?? "unknown") + "_"
                + Safe(method.Name);
        }

        private static ulong Fnv1a(string value)
        {
            ulong hash = 14695981039346656037;
            foreach (char character in value)
            {
                hash ^= character;
                hash *= 1099511628211;
            }
            return hash;
        }

        private static string Safe(string value)
        {
            var safe = new StringBuilder(value.Length);
            foreach (char character in value)
                safe.Append(char.IsLetterOrDigit(character) ? character : '_');
            return safe.ToString();
        }

        private static string SafePackageId(string packageId)
        {
            string normalized = string.IsNullOrWhiteSpace(packageId)
                ? "unknown"
                : packageId.Trim().ToLowerInvariant();
            var safe = new StringBuilder(normalized.Length);
            foreach (char character in normalized)
            {
                if ((character >= 'a' && character <= 'z')
                    || (character >= '0' && character <= '9'))
                {
                    safe.Append(character);
                }
                else
                {
                    safe.Append('_').Append(((int)character).ToString("X4"));
                }
            }
            return safe.ToString();
        }
    }
}
