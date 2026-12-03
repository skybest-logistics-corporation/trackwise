using System.Globalization;
using Trackwise.Application.Modules.Integrations.Monday.Services;

namespace Trackwise.Application.Modules.Platform.Reports.Queries;

/// <summary>
/// Reads the free-typed people and client names on the CCL MARKETING boards: "WENG, JULIE" is two
/// salespeople, "JULIE" is "Julie Ann Javier", and "2026 - INNOVATRADE" is the client
/// "INNOVATRADE INGREDIENTS CORPORATION".
/// </summary>
internal static class CclSalesNames
{
    public const string Unassigned = "(unassigned)";

    private static readonly char[] PersonSeparators = [',', '&', '/', ';'];
    private static readonly HashSet<string> NoiseWords = ["NEW", "RATE", "RATES", "UPDATED", "UPDATE", "UPDATING"];

    /// <summary>Each person named in a People or dropdown cell, short names expanded, in order, without repeats.</summary>
    public static IReadOnlyList<string> Owners(string? text, IReadOnlyDictionary<string, string> aliases)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        return text.Split(PersonSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(name => aliases.TryGetValue(name, out var full) ? full : name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string Join(IReadOnlyList<string> owners) => owners.Count == 0 ? Unassigned : string.Join(", ", owners);

    /// <summary>The words that identify a company, ignoring legal suffixes, years and words like "new rates".</summary>
    public static HashSet<string> CompanyWords(string name)
    {
        var first = name.Split(',', 2)[0];
        return CompanyName.Key(first)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => !NoiseWords.Contains(w) && !int.TryParse(w, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            .ToHashSet();
    }
}
