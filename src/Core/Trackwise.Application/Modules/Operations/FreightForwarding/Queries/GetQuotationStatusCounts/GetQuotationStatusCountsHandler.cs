using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Operations.FreightForwarding.Queries;

internal sealed class GetQuotationStatusCountsHandler(ITenantUnitOfWork tenantUow) :  IAppRequestHandler<GetQuotationStatusCountsQuery, Result<List<QuotationStatusCountDto>>>
{
    public async Task<Result<List<QuotationStatusCountDto>>> Handle(
        GetQuotationStatusCountsQuery req, CancellationToken ct)
    {
        var query = tenantUow.Repository<Quotation>().Query().AsNoTracking();

        if (req.BranchId.HasValue)
            query = query.Where(q => q.BranchId == req.BranchId.Value);

        var counts = await query
            .GroupBy(q => q.Status)
            .Select(g => new QuotationStatusCountDto { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return Result<List<QuotationStatusCountDto>>.Ok(counts);
    }
}
