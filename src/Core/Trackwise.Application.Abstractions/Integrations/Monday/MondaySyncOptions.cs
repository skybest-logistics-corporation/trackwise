using Trackwise.Domain.Primitives.Enums;

namespace Trackwise.Application.Abstractions.Integrations.Monday;

/// <summary>
/// Which Monday boards feed which tenant. Section <c>MondaySync</c>; the token and webhook secret
/// come from user-secrets or the environment, never appsettings.
/// </summary>
public sealed class MondaySyncOptions
{
    public const string SectionName = "MondaySync";

    public string ApiToken { get; set; } = string.Empty;

    /// <summary>The last segment of the webhook URL Monday calls. Empty turns webhooks off.</summary>
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>How often the catch-up sync runs (cron). Every 15 minutes unless set.</summary>
    public string CatchUpCron { get; set; } = "*/15 * * * *";

    public List<MondayTenantBoards> Tenants { get; set; } = [];

    public MondayTenantBoards? ForTenant(Guid tenantId) => Tenants.FirstOrDefault(t => t.TenantId == tenantId);
}

/// <summary>The five CCL Sales &amp; Booking board ids for one tenant.</summary>
public sealed class MondayTenantBoards
{
    public Guid TenantId { get; set; }
    public long Accounts { get; set; }
    public long Inquiries { get; set; }
    public long Quotations { get; set; }
    public long Tariffs { get; set; }
    public long Bookings { get; set; }

    /// <summary>The real MARKETING boards the CCL Sales report reads (read-only); null when not set up.</summary>
    public CclSalesBoards? Sales { get; set; }

    /// <summary>The CCL operations boards the CCL Operations report reads (read-only); null when not set up.</summary>
    public CclOperationsBoards? Operations { get; set; }

    /// <summary>The boards in sync order: a booking is priced from its tariff line, so tariffs come first.</summary>
    public IEnumerable<(MondayBoardKind Kind, long BoardId)> InSyncOrder()
    {
        yield return (MondayBoardKind.Account, Accounts);
        yield return (MondayBoardKind.Inquiry, Inquiries);
        yield return (MondayBoardKind.Quotation, Quotations);
        yield return (MondayBoardKind.Tariff, Tariffs);
        yield return (MondayBoardKind.Booking, Bookings);
    }

    public MondayBoardKind? KindOf(long boardId) =>
        InSyncOrder().Where(b => b.BoardId == boardId).Select(b => (MondayBoardKind?)b.Kind).FirstOrDefault();
}
