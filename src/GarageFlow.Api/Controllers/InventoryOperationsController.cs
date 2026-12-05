using GarageFlow.Application.Common.Security;
using GarageFlow.Application.Features.Inventory.Commands;
using GarageFlow.Application.Features.Inventory.Dtos;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GarageFlow.Api.Controllers;

[ApiController]
[Route("api/v1/inventory")]
public sealed class InventoryOperationsController(ISender sender) : ControllerBase
{
    [HttpPost("purchase-receipts")]
    [Authorize(Policy = Policies.WarehouseOps)]
    [ProducesResponseType(typeof(PurchaseReceiptDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<PurchaseReceiptDto>> CreatePurchaseReceipt(
        [FromBody] CreatePurchaseReceiptCommand command,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("ro/{roId:guid}/issue-parts")]
    [Authorize(Policy = Policies.WarehouseOps)]
    [ProducesResponseType(typeof(IssuePartsResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<IssuePartsResultDto>> IssuePartsForRo(
        Guid roId,
        [FromBody] IssuePartsForRoRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new IssuePartsForRoCommand(roId, request?.LineItemIds, request?.Notes),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("ro/{roId:guid}/receive-buy-in/{lineItemId:guid}")]
    [Authorize(Policy = Policies.WarehouseOps)]
    [ProducesResponseType(typeof(ReceiveBuyInResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ReceiveBuyInResultDto>> ReceiveBuyInPart(
        Guid roId,
        Guid lineItemId,
        [FromBody] ReceiveBuyInPartRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ReceiveBuyInPartCommand(roId, lineItemId, request?.ActualUnitCost),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("ro/{roId:guid}/request-return/{lineItemId:guid}")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(RequestPartReturnResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<RequestPartReturnResultDto>> RequestPartReturn(
        Guid roId,
        Guid lineItemId,
        [FromBody] RequestPartReturnRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RequestPartReturnCommand(roId, lineItemId, request.Reason),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("ro/{roId:guid}/confirm-return/{lineItemId:guid}")]
    [Authorize(Policy = Policies.WarehouseOps)]
    [ProducesResponseType(typeof(ConfirmPartReturnResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ConfirmPartReturnResultDto>> ConfirmPartReturn(
        Guid roId,
        Guid lineItemId,
        [FromBody] ConfirmPartReturnRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ConfirmPartReturnCommand(roId, lineItemId, request?.Notes),
            cancellationToken);
        return Ok(result);
    }
}

public sealed record IssuePartsForRoRequest(IReadOnlyList<Guid>? LineItemIds = null, string? Notes = null);

public sealed record ReceiveBuyInPartRequest(decimal? ActualUnitCost = null);

public sealed record RequestPartReturnRequest(string Reason);

public sealed record ConfirmPartReturnRequest(string? Notes = null);
