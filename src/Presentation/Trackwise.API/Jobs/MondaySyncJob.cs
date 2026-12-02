using Hangfire;
using Microsoft.Extensions.Options;
using Trackwise.Application.Abstractions.Integrations.Monday;
using Trackwise.Application.Modules.Integrations.Monday.Services;
using Trackwise.Domain.Entities;
using Trackwise.Domain.Persistence;

namespace Trackwise.API.Jobs;

/// <summary>
/// Catch-up for the CCL Sales &amp; Booking boards on Monday: reads each board's activity log since
/// the last run, so a missed webhook is filled in and every status change gets its exact time.
/// The first run per board reads every row.
/// </summary>
public class MondaySyncJob(
    ILogger<MondaySyncJob> logger,
    IServiceScopeFactory scopeFactory)
{
    private const string JobId = "monday-sync";

    /// <summary>Scheduled only when an API token is set; otherwise any old schedule is removed.</summary>
    public static void ScheduleJobs(MondaySyncOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ApiToken) || options.Tenants.Count == 0)
        {
            RecurringJob.RemoveIfExists(JobId);
            return;
        }

        RecurringJob.AddOrUpdate<MondaySyncJob>(JobId, job => job.SyncAllTenantsAsync(CancellationToken.None),
            options.CatchUpCron);
    }

    [AutomaticRetry(Attempts = 2)]
    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    public Task SyncAllTenantsAsync(CancellationToken ct) =>
        TenantJobRunner.ForEachTenantAsync(scopeFactory, logger, "Monday sync", SyncTenantAsync, ct);

    private async Task SyncTenantAsync(IServiceScope scope, Tenant tenant, CancellationToken ct)
    {
        // Gated by configuration rather than a plan feature: the boards exist for one company only.
        var boards = scope.ServiceProvider.GetRequiredService<IOptions<MondaySyncOptions>>().Value.ForTenant(tenant.Id);
        if (boards is null)
        {
            return;
        }

        scope.ServiceProvider.GetRequiredService<ITenantUnitOfWork>().SetCurrentTenant(tenant);
        var summary = await scope.ServiceProvider.GetRequiredService<IMondaySyncService>().CatchUpAsync(boards, ct);

        logger.LogInformation(
            "Monday sync for {Tenant}: {Rows} rows read, {Changes} status changes, {WriteBacks} write-backs, {Errors} errors",
            tenant.Name, summary.RowsRead, summary.StatusChanges, summary.WriteBacks, summary.Errors.Count);
    }
}
