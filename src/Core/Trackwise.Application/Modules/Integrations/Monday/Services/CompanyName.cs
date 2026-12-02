using System.Text;

namespace Trackwise.Application.Modules.Integrations.Monday.Services;

/// <summary>
/// Matches a client typed on Monday to a TrackWise customer: "Frabelle Market Corp." and
/// "FRABELLE MARKET CORP" are the same company. Legal suffixes and punctuation don't count.
/// </summary>
internal static class CompanyName
{
    private static readonly HashSet<string> Suffixes =
        ["INC", "INCORPORATED", "CORP", "CORPORATION", "CO", "COMPANY", "LTD", "PHILS", "PHILIPPINES", "THE"];

    public static string Key(string name)
    {
        var letters = new StringBuilder(name.Length);
        foreach (var ch in name.ToUpperInvariant())
        {
            letters.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
        }

        return string.Join(' ', letters.ToString()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => !Suffixes.Contains(w)));
    }
}
