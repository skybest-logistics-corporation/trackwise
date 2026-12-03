using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Trackwise.Application.Abstractions;
using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Domain.Persistence;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Platform.Reports.Queries;

/// <summary>
/// Reads the company's CCL operations boards from Monday and builds the CCL Operations report.
/// Nothing is stored and nothing is written to Monday.
/// </summary>
internal sealed class CclOperationsReportHandler(
    ITenantUnitOfWork tenantUow,
    IOptions<MondaySyncOptions> options,
    IMondayBoardReader reader,
    IMemoryCache cache,
    TimeProvider clock) : IAppRequestHandler<CclOperationsReportQuery, Result<CclOperationsReportDto>>
{
    private static readonly TimeSpan Manila = TimeSpan.FromHours(8);

    public async Task<Result<CclOperationsReportDto>> Handle(CclOperationsReportQuery req, CancellationToken ct)
    {
        var tenantId = tenantUow.GetCurrentTenant().Id;
        var boards = options.Value.ForTenant(tenantId)?.Operations;
        if (boards is null || boards.Deliveries == 0 || string.IsNullOrWhiteSpace(options.Value.ApiToken))
        {
            return Result<CclOperationsReportDto>.Fail("The CCL operations boards aren't set up for this company.");
        }

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime + Manila);
        var to = req.To ?? today;
        var from = req.From ?? to.AddDays(-(Math.Max(1, boards.DefaultDays) - 1));
        if (from > to)
        {
            return Result<CclOperationsReportDto>.Fail("The start date is after the end date.");
        }

        var key = $"ccl-ops:{tenantId}";
        if (req.Refresh || !cache.TryGetValue(key, out BoardReads? reads) || reads is null)
        {
            reads = await ReadAllAsync(boards, ct);
            cache.Set(key, reads, CclSalesReportHandler.ReadReuse);
        }

        return Result<CclOperationsReportDto>.Ok(new CclOperationsReportBuilder(boards).Build(reads.Boards, reads.ReadAt, from, to));
    }

    private async Task<BoardReads> ReadAllAsync(CclOperationsBoards boards, CancellationToken ct)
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
