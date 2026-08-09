using System;

namespace Namae
{
    internal static class DeveloperTooltipPolicy
    {
        internal static string Select(string label, string description, bool actionRow, bool truncated)
        {
            if (string.IsNullOrWhiteSpace(label)) return null;
            if (!string.IsNullOrEmpty(description))
                return truncated ? label.Trim() + "\n\n" + description : description;
            return actionRow || truncated ? label.Trim() : null;
        }
    }
}
