using Trackwise.Application.Modules.Integrations.Monday.Commands;
using Trackwise.Shared.Identity.Policies;
using Trackwise.Shared.Models;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Trackwise.Application.Modules.Platform.Reports.Queries;

namespace Trackwise.API.Controllers;

[ApiController]
[Route("reports")]
[Produces("application/json")]
public class ReportController(IMediator mediator) : ControllerBase
{
    [HttpGet("loads", Name = "GetLoadsReport")]
    [ProducesResponseType(typeof(LoadsReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [Authorize(Policy = Permission.Stat.View)]
    public async Task<IActionResult> GetLoadsReport([FromQuery] LoadsReportQuery request)
    {
        var result = await mediator.Send(request);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(ErrorResponse.FromResult(result));
    }


    [HttpGet("drivers", Name = "GetDriversReport")]
    [ProducesResponseType(typeof(PagedResponse<DriverReportDto>), StatusCodes.Status200OK)]
    [Authorize(Policy = Permission.Stat.View)]
    public async Task<IActionResult> GetDriversReport([FromQuery] DriversReportQuery request)
    {
        var result = await mediator.Send(request);
        return Ok(PagedResponse<DriverReportDto>.FromPagedResult(result, request.Page, request.PageSize));
    }

    [HttpGet("ifta", Name = "GetIftaReport")]
    [ProducesResponseType(typeof(IftaReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [Authorize(Policy = Permission.Stat.View)]
    public async Task<IActionResult> GetIftaReport([FromQuery] IftaReportQuery request)
    {
        var result = await mediator.Send(request);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(ErrorResponse.FromResult(result));
    }

    [HttpGet("ifta/pdf", Name = "ExportIftaReportPdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [Authorize(Policy = Permission.Stat.View)]
    public async Task<IActionResult> ExportIftaReportPdf([FromQuery] ExportIftaReportPdfQuery request)
    {
        var result = await mediator.Send(request);
        return result.IsSuccess
            ? File(result.Value!, "application/pdf", $"ifta-report-{request.Year}-q{request.Quarter}.pdf")
            : BadRequest(ErrorResponse.FromResult(result));
    }

    [HttpGet("financials", Name = "GetFinancialsReport")]
    [ProducesResponseType(typeof(FinancialsReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [Authorize(Policy = Permission.Stat.View)]
    public async Task<IActionResult> GetFinancialsReport([FromQuery] FinancialsReportQuery request)
    {
        var result = await mediator.Send(request);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(ErrorResponse.FromResult(result));
    }

    [HttpGet("drivers/dashboard", Name = "GetDriverDashboard")]
    [ProducesResponseType(typeof(DriverDashboardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [Authorize(Policy = Permission.Stat.View)]
    public async Task<IActionResult> GetDriverDashboard([FromQuery] DriverDashboardQuery request)
    {
        var result = await mediator.Send(request);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(ErrorResponse.FromResult(result));
    }

    [HttpGet("payroll", Name = "GetPayrollReport")]
    [ProducesResponseType(typeof(PayrollReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [Authorize(Policy = Permission.Payroll.View)]
    public async Task<IActionResult> GetPayrollReport([FromQuery] PayrollReportQuery request)
    {
        var result = await mediator.Send(request);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(ErrorResponse.FromResult(result));
    }

    /// <summary>
    /// Get safety report with DVIR, accident, and driver behavior metrics
    /// </summary>
    [HttpGet("safety", Name = "GetSafetyReport")]
    [ProducesResponseType(typeof(SafetyReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [Authorize(Policy = Permission.Safety.View)]
    public async Task<IActionResult> GetSafetyReport([FromQuery] SafetyReportQuery request)
    {
        var result = await mediator.Send(request);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(ErrorResponse.FromResult(result));
    }

    /// <summary>
    /// Get maintenance report with service records, costs, and schedule metrics
    /// </summary>
    [HttpGet("maintenance", Name = "GetMaintenanceReport")]
    [ProducesResponseType(typeof(MaintenanceReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [Authorize(Policy = Permission.Truck.View)]
    public async Task<IActionResult> GetMaintenanceReport([FromQuery] MaintenanceReportQuery request)
    {
        var result = await mediator.Send(request);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(ErrorResponse.FromResult(result));
    }

    /// <summary>
    /// Get rate offers and sales conversion report aligned with Monday operations
    /// </summary>
    [HttpGet("rate-offers", Name = "GetRateOffersReport")]
    [ProducesResponseType(typeof(RateOffersReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [Authorize(Policy = Permission.Stat.View)]
    public async Task<IActionResult> GetRateOffersReport([FromQuery] RateOffersReportQuery request)
    {
        var result = await mediator.Send(request);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(ErrorResponse.FromResult(result));
    }

    /// <summary>
    /// CCL Sales &amp; Bookings: inquiries, quotations and bookings synced from the Monday boards,
    /// with conversion and how long rows sit in each status
    /// </summary>
    [HttpGet("ccl-pipeline", Name = "GetCclPipelineReport")]
    [ProducesResponseType(typeof(CclPipelineReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [Authorize(Policy = Permission.Stat.View)]
    public async Task<IActionResult> GetCclPipelineReport([FromQuery] CclPipelineReportQuery request)
    {
        var result = await mediator.Send(request);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(ErrorResponse.FromResult(result));
    }

    /// <summary>
    /// CCL Sales: deals, quotations, clients and booth leads read live from the MARKETING boards on
    /// Monday (never written to), with stages, stale follow-ups and per-salesperson counts
    /// </summary>
    [HttpGet("ccl-sales", Name = "GetCclSalesReport")]
    [ProducesResponseType(typeof(CclSalesReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [Authorize(Policy = Permission.Stat.View)]
    public async Task<IActionResult> GetCclSalesReport([FromQuery] CclSalesReportQuery request)
    {
        var result = await mediator.Send(request);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(ErrorResponse.FromResult(result));
    }

    /// <summary>
    /// CCL Operations: trips, drops, tonnage per client, cut-off and temperature checks, loading checks
    /// and crew pay, read live from the CCL booking, dispatch and delivery boards on Monday (never written to)
    /// </summary>
    [HttpGet("ccl-operations", Name = "GetCclOperationsReport")]
    [ProducesResponseType(typeof(CclOperationsReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [Authorize(Policy = Permission.Stat.View)]
    public async Task<IActionResult> GetCclOperationsReport([FromQuery] CclOperationsReportQuery request)
    {
        var result = await mediator.Send(request);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(ErrorResponse.FromResult(result));
    }

    /// <summary>
    /// Sync now: reads the company's CCL boards from Monday straight away instead of waiting for
    /// the next catch-up run
    /// </summary>
    [HttpPost("ccl-pipeline/sync", Name = "SyncCclPipeline")]
    [ProducesResponseType(typeof(MondaySyncResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [Authorize(Policy = Permission.Stat.View)]
    public async Task<IActionResult> SyncCclPipeline()
    {
        var result = await mediator.Send(new SyncMondayBoardsCommand());
        return result.IsSuccess ? Ok(result.Value) : BadRequest(ErrorResponse.FromResult(result));
    }
}
