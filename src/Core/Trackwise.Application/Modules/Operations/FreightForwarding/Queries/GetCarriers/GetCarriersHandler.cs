using Microsoft.EntityFrameworkCore;
using Trackwise.Application.Abstractions;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;
using Trackwise.Shared.Models;
using Trackwise.Shared.Models.Carrier;
namespace Trackwise.Application.Modules.Operations.FreightForwarding.Queries.GetCarriers;

internal sealed class GetCarriersHandler(ITenantUnitOfWork tenantUow)
    : IAppRequestHandler<GetCarriersQuery, PagedResult<CarrierDto>>
{
    public async Task<PagedResult<CarrierDto>> Handle(GetCarriersQuery req, CancellationToken ct)
    {
        var page = Math.Max(1, req.Page);
        var pageSize = Math.Clamp(req.PageSize, 1, 200);

        var query = tenantUow.Repository<Carrier>()
            .Query()
            .AsNoTracking();

        if (req.IsActive.HasValue)
            query = query.Where(c => c.IsActive == req.IsActive.Value);
        else if (req.OnlyActive)
            query = query.Where(c => c.IsActive);

        if (req.Type.HasValue)
            query = query.Where(c => c.Type == req.Type.Value);

        if (!string.IsNullOrWhiteSpace(req.Search))
        {
            var search = req.Search.Trim().ToLower();
            query = query.Where(c =>
                c.Code.ToLower().Contains(search) ||
                c.Name.ToLower().Contains(search) ||
                (c.ScacCode != null && c.ScacCode.ToLower().Contains(search)) ||
                (c.IataCode != null && c.IataCode.ToLower().Contains(search)) ||
                (c.AccountNumber != null && c.AccountNumber.ToLower().Contains(search)));
        }

        var totalItems = await query.CountAsync(ct);

        var carriers = await query
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new CarrierDto
            {
                Id = c.Id,
                Code = c.Code,
                Name = c.Name,
                Type = c.Type,
                ScacCode = c.ScacCode,
                IataCode = c.IataCode,
                AccountNumber = c.AccountNumber,
                ContactEmail = c.ContactEmail,
                ContactPhone = c.ContactPhone,
                IsActive = c.IsActive,
                ActiveTariffCount = c.Tariffs.Count(t => t.IsActive),
                CreatedAt = c.CreatedAt
            })
            .ToListAsync(ct);

        return PagedResult<CarrierDto>.Ok(carriers, totalItems, pageSize);
    }
}
