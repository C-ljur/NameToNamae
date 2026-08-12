namespace Namae
{
    internal static class CsvField
    {
        internal static string Quote(string value)
        {
            string sanitized = (value ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');
            return "\"" + sanitized.Replace("\"", "\"\"") + "\"";
        }
    }
}
