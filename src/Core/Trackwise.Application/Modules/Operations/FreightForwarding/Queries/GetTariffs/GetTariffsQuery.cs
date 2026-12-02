// ─────────────────────────────────────────────
// GetTariffsQuery.cs
// ─────────────────────────────────────────────
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Primitives.Enums;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Queries;

public class GetTariffsQuery : IQuery<PagedResult<TariffDto>>
{
    public TariffDirection? Direction { get; set; }
    public bool OnlyActive { get; set; } = true;
    public bool? IsActive { get; set; }
    public bool? AutoSyncWithSource { get; set; }
    public string? Search { get; set; }
    public TruckType? TruckType { get; set; }
    public TruckTonnageClass? TonnageClass { get; set; }
    public FreightMode? Mode { get; set; }
    public ServiceLevel? ServiceLevel { get; set; }
    public Guid? CarrierId { get; set; }
    public string? ContractRef { get; set; }
    public Guid? CustomerId { get; set; }
    public string? OriginLane { get; set; }
    public string? DestinationLane { get; set; }

    /// <summary>
    /// Optional. Pass a date (e.g., today or shipment ETD) when matching effective tariffs for quoting.
    /// Leave null on admin list screens so future-effective tariffs remain visible.
    /// </summary>
    public DateOnly? EffectiveOn { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
