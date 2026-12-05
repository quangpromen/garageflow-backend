using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Common.Security;
using GarageFlow.Application.Features.Inventory.Commands;
using GarageFlow.Application.Features.Inventory.Dtos;
using GarageFlow.Application.Features.Inventory.Queries;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GarageFlow.Api.Controllers;

[ApiController]
[Route("api/v1/inventory/parts")]
[Authorize(Policy = Policies.WorkshopStaff)]
public sealed class InventoryPartsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<object>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<object>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] string? category,
        [FromQuery] bool? lowStockOnly,
        [FromQuery] bool? isActive,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetPartsQuery(search, category, lowStockOnly, isActive, page, pageSize), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPartByIdQuery(id), cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = Policies.WarehouseOps)]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    public async Task<ActionResult<object>> Create([FromBody] CreatePartCommand command, CancellationToken cancellationToken)
    {
        dynamic result = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, (object)result);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.WarehouseOps)]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> Update(Guid id, [FromBody] UpdatePartRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdatePartCommand(
            id,
            request.OemCode,
            request.Name,
            request.Category,
            request.Unit,
            request.ShelfLocation,
            request.DefaultSellPrice,
            request.DefaultVatRate,
            request.MinStock,
            request.DefaultWarrantyMonths,
            request.DefaultWarrantyKm,
            request.IsActive), cancellationToken);

        return Ok(result);
    }

    [HttpGet("{id:guid}/ledger")]
    [Authorize(Policy = Policies.WarehouseOps)]
    [ProducesResponseType(typeof(PagedResult<StockLedgerDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<StockLedgerDto>>> GetLedger(
        Guid id,
        [FromQuery] StockMovementType? movementType,
        [FromQuery] DateTimeOffset? fromDate,
        [FromQuery] DateTimeOffset? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetPartStockLedgerQuery(id, movementType, fromDate, toDate, page, pageSize),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/adjust")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(AdminPartDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminPartDto>> AdjustStock(
        Guid id,
        [FromBody] AdjustPartStockRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AdjustPartStockCommand(id, request.Delta, request.Reason), cancellationToken);
        return Ok(result);
    }
}

public sealed record AdjustPartStockRequest(decimal Delta, string Reason);

public sealed record UpdatePartRequest(
    string? OemCode,
    string Name,
    string Category,
    string Unit,
    string? ShelfLocation,
    decimal DefaultSellPrice,
    decimal DefaultVatRate,
    decimal MinStock,
    int DefaultWarrantyMonths,
    int DefaultWarrantyKm,
    bool IsActive);
