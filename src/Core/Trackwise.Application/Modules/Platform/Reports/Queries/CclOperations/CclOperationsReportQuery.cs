using Trackwise.Application.Abstractions;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Platform.Reports.Queries;

/// <summary>
/// The CCL Operations report, read live from the CCL operations boards on Monday (never written to).
/// <see cref="From" /> and <see cref="To" /> are delivery days (Manila); without them the report covers the
/// last few weeks. A read is reused for a few minutes; <see cref="Refresh" /> reads the boards again.
/// </summary>
public class CclOperationsReportQuery : IQuery<Result<CclOperationsReportDto>>
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public bool Refresh { get; set; }
}
