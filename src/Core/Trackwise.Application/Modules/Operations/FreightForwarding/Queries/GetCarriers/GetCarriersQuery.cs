using System;
using System.Collections.Generic;
using System.Text;
using Trackwise.Domain.Primitives.Enums.FreightForwarding;
using Trackwise.Shared.Models;
using Trackwise.Shared.Models.Carrier;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Queries.GetCarriers;

public class GetCarriersQuery : IQuery<PagedResult<CarrierDto>>
{
    public bool OnlyActive { get; set; } = true;
    public bool? IsActive { get; set; }
    public CarrierType? Type { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
