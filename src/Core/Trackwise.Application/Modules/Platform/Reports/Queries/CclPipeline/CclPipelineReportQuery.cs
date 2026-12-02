using Trackwise.Application.Abstractions;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Platform.Reports.Queries;

/// <summary>
/// The CCL Sales &amp; Bookings report over rows dated in the range (an inquiry's received date, a
/// quotation's prepared date, a booking's service date).
/// </summary>
public class CclPipelineReportQuery : IQuery<Result<CclPipelineReportDto>>
{
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }

    /// <summary>An open row in the same status for longer than this is listed as stuck.</summary>
    public int StuckDays { get; set; } = 3;
}
