using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Trackwise.Application.Modules.Operations.FreightForwarding.Commands.CarrierCommands.CreateCarrier;
using Trackwise.Application.Modules.Operations.FreightForwarding.Commands.CarrierCommands.DeactivateCarrier;
using Trackwise.Application.Modules.Operations.FreightForwarding.Commands.CarrierCommands.UpdateCarrier;
using Trackwise.Application.Modules.Operations.FreightForwarding.Queries.GetCarriers;
using Trackwise.Shared.Identity.Policies;
using Trackwise.Shared.Models;
using Trackwise.Shared.Models.Carrier;

namespace Trackwise.API.Controllers;

[ApiController]
[Route("carriers")]
[Produces("application/json")]
public class CarrierController(IMediator mediator) : ControllerBase
{
    [HttpGet(Name = "GetCarriers")]
    [ProducesResponseType(typeof(PagedResponse<CarrierDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [Authorize(Policy = Permission.Tariff.View)]
    public async Task<IActionResult> GetList([FromQuery] GetCarriersQuery query, CancellationToken ct)
    {
        var result = await mediator.Send(query, ct);
        return result.IsSuccess
            ? Ok(PagedResponse<CarrierDto>.FromPagedResult(result, query.Page, query.PageSize))
            : BadRequest(ErrorResponse.FromResult(result));
    }

    [HttpPost(Name = "CreateCarrier")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [Authorize(Policy = Permission.Tariff.Manage)]
    public async Task<IActionResult> Create([FromBody] CreateCarrierCommand request, CancellationToken ct)
    {
        var result = await mediator.Send(request, ct);
        return result.IsSuccess
            ? CreatedAtRoute("GetCarriers", new { id = result.Value }, result.Value)
            : BadRequest(ErrorResponse.FromResult(result));
    }

    [HttpPut("{id:guid}", Name = "UpdateCarrier")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [Authorize(Policy = Permission.Tariff.Manage)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateCarrierCommand request, CancellationToken ct)
    {
        request.Id = id;
        var result = await mediator.Send(request, ct);
        return result.IsSuccess
            ? NoContent()
            : BadRequest(ErrorResponse.FromResult(result));
    }

    [HttpPost("{id:guid}/deactivate", Name = "DeactivateCarrier")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [Authorize(Policy = Permission.Tariff.Manage)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new DeactivateCarrierCommand { Id = id }, ct);
        return result.IsSuccess
            ? NoContent()
            : BadRequest(ErrorResponse.FromResult(result));
    }
}
