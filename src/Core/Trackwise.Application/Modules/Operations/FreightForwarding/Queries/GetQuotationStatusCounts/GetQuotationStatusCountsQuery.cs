using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Queries;

public class GetQuotationStatusCountsQuery : IQuery<Result<List<QuotationStatusCountDto>>>
{
    public Guid? BranchId { get; set; }
}
