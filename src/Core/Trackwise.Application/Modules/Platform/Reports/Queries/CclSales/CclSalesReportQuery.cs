using Trackwise.Application.Abstractions;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Platform.Reports.Queries;

/// <summary>
/// The CCL Sales report, read live from the MARKETING boards on Monday (never written to). A read
/// is reused for a few minutes; <see cref="Refresh" /> reads the boards again straight away.
/// </summary>
public class CclSalesReportQuery : IQuery<Result<CclSalesReportDto>>
{
    public bool Refresh { get; set; }
}
