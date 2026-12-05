using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Common.Security;
using GarageFlow.Application.Features.Finance.Commands;
using GarageFlow.Application.Features.Finance.Dtos;
using GarageFlow.Application.Features.Finance.Queries;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GarageFlow.Api.Controllers;

[ApiController]
[Route("api/v1/finance")]
public sealed class FinanceController(ISender sender) : ControllerBase
{
    [HttpPost("ro/{roId:guid}/checkout")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    public async Task<ActionResult<object>> CheckoutRepairOrder(
        Guid roId,
        [FromBody] CheckoutRoRequest request,
        CancellationToken cancellationToken)
    {
        dynamic result = await sender.Send(
            new CheckoutRoCommand(roId, request.Allocations),
            cancellationToken);
        return CreatedAtAction(nameof(GetInvoiceById), new { id = result.Id }, (object)result);
    }

    [HttpGet("invoices")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(PagedResult<object>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<object>>> GetInvoices(
        [FromQuery] InvoiceStatus? status,
        [FromQuery] Guid? customerId,
        [FromQuery] Guid? repairOrderId,
        [FromQuery] DateTimeOffset? fromDate,
        [FromQuery] DateTimeOffset? toDate,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetInvoicesQuery(status, customerId, repairOrderId, fromDate, toDate, search, page, pageSize),
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("invoices/{id:guid}")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> GetInvoiceById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetInvoiceByIdQuery(id), cancellationToken);
        return Ok(result);
    }

    [HttpPost("invoices/{id:guid}/void")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(AdminInvoiceDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminInvoiceDto>> VoidInvoice(
        Guid id,
        [FromBody] VoidInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new VoidInvoiceCommand(id, request.Reason), cancellationToken);
        return Ok(result);
    }

    [HttpGet("receivables")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(PagedResult<AccountsReceivableDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AccountsReceivableDto>>> GetReceivables(
        [FromQuery] Guid? customerId,
        [FromQuery] DebtStatus? status,
        [FromQuery] bool overdueOnly = false,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetReceivablesQuery(customerId, status, overdueOnly, search, page, pageSize),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("receivables/{id:guid}/collect")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(ReceivableSettlementResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ReceivableSettlementResultDto>> CollectReceivable(
        Guid id,
        [FromBody] DebtPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CollectReceivableCommand(id, request.Amount, request.PaymentMethod, request.ReferenceNo, request.Notes),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("receivables/{id:guid}/write-off")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(WriteOffReceivableResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<WriteOffReceivableResultDto>> WriteOffReceivable(
        Guid id,
        [FromBody] WriteOffReceivableRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new WriteOffReceivableCommand(id, request.Amount, request.Reason, request.ReferenceNo),
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("payables")]
    [Authorize(Policy = Policies.WarehouseOps)]
    [ProducesResponseType(typeof(PagedResult<AccountsPayableDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AccountsPayableDto>>> GetPayables(
        [FromQuery] Guid? supplierId,
        [FromQuery] PayableSourceType? sourceType,
        [FromQuery] DebtStatus? status,
        [FromQuery] bool overdueOnly = false,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetPayablesQuery(supplierId, sourceType, status, overdueOnly, search, page, pageSize),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("payables/{id:guid}/pay")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(PayableSettlementResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PayableSettlementResultDto>> PayPayable(
        Guid id,
        [FromBody] DebtPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new PayPayableCommand(id, request.Amount, request.PaymentMethod, request.ReferenceNo, request.Notes),
            cancellationToken);
        return Ok(result);
    }
}

public sealed record CheckoutRoRequest(IReadOnlyList<PaymentAllocationInput> Allocations);

public sealed record VoidInvoiceRequest(string Reason);

public sealed record DebtPaymentRequest(
    decimal Amount,
    PaymentMethod PaymentMethod,
    string? ReferenceNo = null,
    string? Notes = null);

public sealed record WriteOffReceivableRequest(
    decimal Amount,
    string Reason,
    string? ReferenceNo = null);
