using System.Text.RegularExpressions;

namespace Rapture.Hid;

internal static class HidCollectionIdentity
{
    public static bool Matches(string configurationPath, string monitorPath)
    {
        if (string.Equals(configurationPath, monitorPath, StringComparison.Ordinal))
        {
            // Linux exposes the complete interface on one hidraw node.
            return true;
        }

        if (!configurationPath.StartsWith(@"\\?\hid#", StringComparison.OrdinalIgnoreCase) ||
            !monitorPath.StartsWith(@"\\?\hid#", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Windows splits collections into paths with different ColNN and instance
        // suffixes. Retain the PID, interface and parent identity to avoid mixing mice.
        const string collectionSuffixes = @"&col[0-9a-f]{2}(?=#)|&[0-9a-f]{4}(?=#\{)";
        return string.Equals(
            Regex.Replace(configurationPath, collectionSuffixes, "", RegexOptions.IgnoreCase),
            Regex.Replace(monitorPath, collectionSuffixes, "", RegexOptions.IgnoreCase),
            StringComparison.OrdinalIgnoreCase);
    }
}
