using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Trackwise.Application.Abstractions;
using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Domain.Persistence;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Platform.Reports.Queries;

/// <summary>
/// Reads the company's CCL MARKETING boards from Monday and builds the CCL Sales report. Nothing is
/// stored and nothing is written to Monday: the boards stay exactly as staff keep them.
/// </summary>
internal sealed class CclSalesReportHandler(
    ITenantUnitOfWork tenantUow,
    IOptions<MondaySyncOptions> options,
    IMondayBoardReader reader,
    IMemoryCache cache,
    TimeProvider clock) : IAppRequestHandler<CclSalesReportQuery, Result<CclSalesReportDto>>
{
    /// <summary>How long one read of the boards is reused. Monday allows plenty, but a page refresh shouldn't re-read four boards.</summary>
    internal static readonly TimeSpan ReadReuse = TimeSpan.FromMinutes(10);

    public async Task<Result<CclSalesReportDto>> Handle(CclSalesReportQuery req, CancellationToken ct)
    {
        var tenantId = tenantUow.GetCurrentTenant().Id;
        var boards = options.Value.ForTenant(tenantId)?.Sales;
        if (boards is null || !boards.All().Any() || string.IsNullOrWhiteSpace(options.Value.ApiToken))
        {
            return Result<CclSalesReportDto>.Fail("The CCL Sales boards aren't set up for this company.");
        }

        var key = $"ccl-sales:{tenantId}";
        if (req.Refresh || !cache.TryGetValue(key, out BoardReads? reads) || reads is null)
        {
            reads = await ReadAllAsync(boards, ct);
            cache.Set(key, reads, ReadReuse);
        }

        var report = new CclSalesReportBuilder(boards, clock.GetUtcNow().UtcDateTime).Build(reads.Boards, reads.ReadAt);
        return Result<CclSalesReportDto>.Ok(report);
    }

    private async Task<BoardReads> ReadAllAsync(CclSalesBoards boards, CancellationToken ct)
    {
        var result = new Dictionary<long, (MondayBoardRead? Board, string? Error)>();
        foreach (var id in boards.All().Distinct())
        {
            try
            {
                result[id] = (await reader.ReadBoardAsync(id, ct), null);
            }
            catch (MondayApiException ex)
            {
                result[id] = (null, ex.Message);
            }
        }

        return new BoardReads(clock.GetUtcNow().UtcDateTime, result);
    }

    private sealed record BoardReads(
        DateTime ReadAt,
        IReadOnlyDictionary<long, (MondayBoardRead? Board, string? Error)> Boards);
}
