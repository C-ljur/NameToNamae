using System;

namespace Namae
{
    internal static class DeveloperSearchPolicy
    {
        internal static bool Matches(string filter, string displayedLabel, string originalLabel,
            string actionDescription, string menuDescription = null)
        {
            if (string.IsNullOrEmpty(filter)) return true;
            if (Contains(displayedLabel, filter) || Contains(originalLabel, filter)) return true;
            return Contains(actionDescription, filter) || Contains(menuDescription, filter);
        }

        private static bool Contains(string value, string filter)
        {
            return !string.IsNullOrEmpty(value)
                && value.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
