namespace Trackwise.Application.Abstractions.Integrations.Monday;

/// <summary>
/// The real boards in the MARKETING folder of the Cold Chain workspace on Monday, which the CCL
/// Sales report reads. TrackWise only ever reads these boards: staff keep working on them as they
/// are, and nothing is written back. Section <c>MondaySync:Tenants:N:Sales</c>.
/// </summary>
public sealed class CclSalesBoards
{
    /// <summary>TELEMARKETING (CCL &amp; FORWARDING): one row per prospect, its stages as subitems.</summary>
    public long Deals { get; set; }

    /// <summary>Rate Offer Reference list: one row per quotation (SLC-RFVQ-####).</summary>
    public long RateOffers { get; set; }

    /// <summary>CCL CLIENT UPDATE: the client master list.</summary>
    public long Clients { get; set; }

    /// <summary>COLD STORAGE INQUIRY: leads from the trade-fair booth form.</summary>
    public long BoothLeads { get; set; }

    /// <summary>An open deal or quote with no update for this many days is listed as stale.</summary>
    public int StaleDays { get; set; } = 14;

    /// <summary>The Monday account address, e.g. https://example.monday.com, for links to rows. Empty: no links.</summary>
    public string AccountUrl { get; set; } = string.Empty;

    /// <summary>
    /// Short names staff type in a dropdown, mapped to the person's full name as Monday's People
    /// columns show it, so "JULIE" and "Julie Ann Javier" count as one salesperson. Keys ignore case.
    /// </summary>
    public Dictionary<string, string> Owners { get; set; } = [];

    /// <summary>
    /// Which column holds what. The defaults are the column ids on the real boards; Monday keeps a
    /// column's id when it is renamed, so these only change if a column is deleted and re-created.
    /// </summary>
    public CclSalesColumns Columns { get; set; } = new();

    public IEnumerable<long> All() => new[] { Deals, RateOffers, Clients, BoothLeads }.Where(id => id != 0);
}
