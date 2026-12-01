using Trackwise.Application.Abstractions;
using Trackwise.Shared.Models;

namespace Trackwise.Application.Modules.Platform.Reports.Queries;

public class RateOffersReportQuery : PagedIntervalQuery, IQuery<Result<RateOffersReportDto>>
{
}
