namespace Trackwise.Application.Modules.Platform.Reports.Queries;

/// <summary>Finds the client-master row a free-typed client or prospect name refers to.</summary>
internal sealed class CclClientMatcher(IEnumerable<(long ItemId, string Name)> master)
{
    private readonly List<(long ItemId, string Name, HashSet<string> Words)> clients = master
        .Select(c => (c.ItemId, c.Name, CclSalesNames.CompanyWords(c.Name)))
        .Where(c => c.Item3.Count > 0)
        .ToList();

    /// <summary>
    /// The client whose words contain all of <paramref name="name" />'s words, or the other way
    /// round. When several fit, the one sharing the most words wins; a tie matches nothing.
    /// </summary>
    public (long ItemId, string Name)? Match(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var words = CclSalesNames.CompanyWords(name);
        if (words.Count == 0)
        {
            return null;
        }

        var fits = clients
            .Where(c => words.IsSubsetOf(c.Words) || c.Words.IsSubsetOf(words))
            .Select(c => (c.ItemId, c.Name, Shared: c.Words.Intersect(words).Count()))
            .OrderByDescending(c => c.Shared)
            .ToList();
        if (fits.Count == 0 || (fits.Count > 1 && fits[0].Shared == fits[1].Shared))
        {
            return null;
        }

        return (fits[0].ItemId, fits[0].Name);
    }
}
