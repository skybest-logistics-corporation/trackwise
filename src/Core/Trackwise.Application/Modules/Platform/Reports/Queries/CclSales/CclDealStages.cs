using System.Globalization;
using Trackwise.Application.Abstractions.Integrations.Monday;

namespace Trackwise.Application.Modules.Platform.Reports.Queries;

/// <summary>
/// A deal's stage on the TELEMARKETING board lives in its subitems, one per stage (Telemarketing,
/// Costing, Quotation, Negotation, Closed Deal, Booking), each with its own status and dates. The
/// deal is at the furthest stage whose subitem has a status or a date filled in.
/// </summary>
internal static class CclDealStages
{
    public const string NotStarted = "Not started";
    public const string ClosedDeal = "Closed deal";
    public const string Booking = "Booking";

    /// <summary>Display names in order, each with the start of the subitem name that marks it.</summary>
    public static readonly IReadOnlyList<(string Name, string Prefix)> Order =
    [
        ("Telemarketing", "TELEMARKETING"),
        ("Costing", "COSTING"),
        ("Quotation", "QUOTATION"),
        ("Negotiation", "NEGOT"), // the board spells it "Negotation"
        (ClosedDeal, "CLOSED DEAL"),
        (Booking, "BOOKING")
    ];

    public static IEnumerable<string> AllNames() => new[] { NotStarted }.Concat(Order.Select(s => s.Name));

    /// <summary>The 1-based position of a stage subitem, or 0 when its name isn't a stage.</summary>
    public static int IndexOf(string subitemName)
    {
        var name = subitemName.Replace("(copy)", "", StringComparison.OrdinalIgnoreCase).Trim().ToUpperInvariant();
        for (var i = 0; i < Order.Count; i++)
        {
            if (name.StartsWith(Order[i].Prefix, StringComparison.Ordinal))
            {
                return i + 1;
            }
        }

        return 0;
    }

    public static string NameOf(int index) => index == 0 ? NotStarted : Order[index - 1].Name;

    /// <summary>The furthest stage reached, with that subitem's status, latest date and remark.</summary>
    public static DealProgress Read(IReadOnlyList<MondaySubitem> subitems)
    {
        var reached = subitems
            .Select(s => (Index: IndexOf(s.Name), Sub: s))
            .Where(x => x.Index > 0 && (Status(x.Sub) is not null || LatestDate(x.Sub, DateOnly.MaxValue) is not null))
            .OrderByDescending(x => x.Index)
            .FirstOrDefault();
        if (reached.Sub is null)
        {
            return new DealProgress(0, null, null, null);
        }

        var remark = reached.Sub.Columns.Values
            .Where(c => c.Type is "text" or "long_text" && !string.IsNullOrWhiteSpace(c.Text))
            .Select(c => c.Text!.Trim())
            .FirstOrDefault();
        return new DealProgress(reached.Index, Status(reached.Sub), LatestDate(reached.Sub, DateOnly.MaxValue), remark);
    }

    public static string? Status(MondaySubitem s) =>
        s.Columns.Values.FirstOrDefault(c => c.Type == "status" && !string.IsNullOrWhiteSpace(c.Text))?.Text?.Trim();

    /// <summary>The latest date in any of the subitem's date columns, ignoring dates after <paramref name="notAfter" />.</summary>
    public static DateOnly? LatestDate(MondaySubitem s, DateOnly notAfter) =>
        s.Columns.Values
            .Where(c => c.Type == "date" && !string.IsNullOrWhiteSpace(c.Text))
            .Select(c => DateOnly.TryParse(c.Text![..Math.Min(10, c.Text!.Length)], CultureInfo.InvariantCulture,
                out var d) ? d : (DateOnly?)null)
            .Where(d => d is not null && d <= notAfter)
            .Max();
}
