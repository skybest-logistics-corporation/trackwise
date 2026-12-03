namespace Trackwise.Application.Abstractions.Integrations.Monday;

/// <summary>
/// The CCL operations boards in the Cold Chain workspace on Monday (booking, dispatch, daily delivery
/// monitoring) plus the master lists, which the CCL Operations report reads. TrackWise only reads
/// them; staff keep working on Monday as they are. Section <c>MondaySync:Tenants:N:Operations</c>.
/// </summary>
public sealed class CclOperationsBoards
{
    /// <summary>CCL CS - BOOKING MONITORING: one row per booking, named after the client.</summary>
    public long Bookings { get; set; }

    /// <summary>CCL OPS - DISPATCH: one row per unit per day, named after the plate, e.g. "NGL7043 (2T)".</summary>
    public long Dispatch { get; set; }

    /// <summary>CCL DAILY DELIVERY MONITORING: one row per trip, one subitem per drop.</summary>
    public long Deliveries { get; set; }

    /// <summary>Client master list (required temperature range). 0: temperatures are not checked.</summary>
    public long Clients { get; set; }

    /// <summary>Drivers &amp; helpers master list (allowance rates, base pay). 0: no pay figures.</summary>
    public long People { get; set; }

    /// <summary>The Monday account address, e.g. https://example.monday.com, for links to rows. Empty: no links.</summary>
    public string AccountUrl { get; set; } = string.Empty;

    /// <summary>How many days the report covers when no dates are asked for.</summary>
    public int DefaultDays { get; set; } = 30;

    /// <summary>Client spellings on the booking board mapped to one name, e.g. "SUPERBCATCH" -> "SUPERB". Keys ignore case.</summary>
    public Dictionary<string, string> ClientAliases { get; set; } = [];

    /// <summary>
    /// Which column holds what. The defaults are the column ids on the real boards; a test copy of the
    /// boards has its own ids and overrides them here.
    /// </summary>
    public CclOperationsColumns Columns { get; set; } = new();

    public IEnumerable<long> All() => new[] { Bookings, Dispatch, Deliveries, Clients, People }.Where(id => id != 0);
}
