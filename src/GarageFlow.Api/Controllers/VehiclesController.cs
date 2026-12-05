using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Common.Security;
using GarageFlow.Application.Features.Vehicles.Commands;
using GarageFlow.Application.Features.Vehicles.Dtos;
using GarageFlow.Application.Features.Vehicles.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GarageFlow.Api.Controllers;

[ApiController]
[Route("api/v1/vehicles")]
[Authorize(Policy = Policies.WorkshopStaff)]
public sealed class VehiclesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<VehicleDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<VehicleDto>>> GetAll(
        [FromQuery] Guid? customerId,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetVehiclesQuery(customerId, search, page, pageSize), cancellationToken);
        return Ok(result);
    }

    [HttpGet("lookup")]
    [ProducesResponseType(typeof(VehicleLookupDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<VehicleLookupDto>> Lookup([FromQuery] string plate, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LookupVehicleByPlateQuery(plate), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(VehicleDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<VehicleDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetVehicleByIdQuery(id), cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(VehicleDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<VehicleDto>> Create([FromBody] CreateVehicleCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(VehicleDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<VehicleDto>> Update(Guid id, [FromBody] UpdateVehicleRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdateVehicleCommand(
            id,
            request.CustomerId,
            request.DisplayPlate,
            request.Brand,
            request.Model,
            request.LatestOdo,
            request.Vin,
            request.ModelYear,
            request.Color,
            request.EngineNumber), cancellationToken);

        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteVehicleCommand(id), cancellationToken);
        return NoContent();
    }
}

public sealed record UpdateVehicleRequest(
    Guid CustomerId,
    string DisplayPlate,
    string Brand,
    string Model,
    int LatestOdo,
    string? Vin,
    int? ModelYear,
    string? Color,
    string? EngineNumber);
