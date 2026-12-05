using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Common.Security;
using GarageFlow.Application.Features.RepairOrders.Commands;
using GarageFlow.Application.Features.RepairOrders.Dtos;
using GarageFlow.Application.Features.RepairOrders.Queries;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GarageFlow.Api.Controllers;

[ApiController]
[Route("api/v1/repair-orders")]
[Authorize(Policy = Policies.WorkshopStaff)]
public sealed class RepairOrdersController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<object>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<object>>> GetAll(
        [FromQuery] RepairOrderStatus? status,
        [FromQuery] KanbanStage? kanbanStage,
        [FromQuery] string? plate,
        [FromQuery] Guid? customerId,
        [FromQuery] DateTimeOffset? fromDate,
        [FromQuery] DateTimeOffset? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetRepairOrdersQuery(status, kanbanStage, plate, customerId, fromDate, toDate, page, pageSize),
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetRepairOrderByIdQuery(id), cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    public async Task<ActionResult<object>> Create(
        [FromBody] CreateRepairOrderCommand command,
        CancellationToken cancellationToken)
    {
        dynamic result = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, (object)result);
    }

    [HttpPost("{id:guid}/media/presign-upload")]
    [Authorize(Policy = Policies.InspectionStaff)]
    [ProducesResponseType(typeof(PresignRoMediaUploadResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PresignRoMediaUploadResponseDto>> PresignMediaUpload(
        Guid id,
        [FromBody] PresignRoMediaUploadRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new PresignRoMediaUploadCommand(
                id,
                request.Category,
                request.Slot,
                request.RoLineItemId,
                request.MediaType,
                request.FileName,
                request.ContentType,
                request.FileSizeBytes),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/media/confirm")]
    [Authorize(Policy = Policies.InspectionStaff)]
    [ProducesResponseType(typeof(ConfirmedRoMediaDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ConfirmedRoMediaDto>> ConfirmMediaUpload(
        Guid id,
        [FromBody] ConfirmRoMediaUploadRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ConfirmRoMediaUploadCommand(
                id,
                request.Category,
                request.Slot,
                request.RoLineItemId,
                request.MediaType,
                request.ObjectKey,
                request.ContentType,
                request.FileSizeBytes,
                request.Caption),
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPut("{id:guid}/quote-draft")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> SaveQuoteDraft(
        Guid id,
        [FromBody] SaveQuoteDraftRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SaveQuoteDraftCommand(id, request.DiagnosticSummary, request.OrderDiscountPercent, request.Items),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/approve-discount-override")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> ApproveDiscountOverride(
        Guid id,
        [FromBody] ApproveDiscountOverrideRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveDiscountOverrideCommand(id, request.Reason), cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/send-quote")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(SendQuoteResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SendQuoteResponseDto>> SendQuote(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SendQuoteCommand(id), cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/supplemental-quotes")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(SendQuoteResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<SendQuoteResponseDto>> CreateSupplementalQuote(
        Guid id,
        [FromBody] CreateSupplementalQuoteRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CreateSupplementalQuoteCommand(id, request.Items), cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/approve-by-advisor")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> ApproveByAdvisor(
        Guid id,
        [FromBody] ApproveByAdvisorRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ApproveByAdvisorCommand(
                id,
                request.AdvisorNote,
                request.QuoteRevisionId,
                request.SelectedLineItemIds,
                request.DeclineAll),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/assign-bay-and-start")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> AssignBayAndStart(
        Guid id,
        [FromBody] AssignBayAndStartRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AssignBayAndStartCommand(id, request.ServiceBayId), cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/submit-qc")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> SubmitQc(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitQcCommand(id), cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/qc-review")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> QcReview(
        Guid id,
        [FromBody] QcReviewRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new QcReviewCommand(id, request.Passed, request.QcNote, request.ReworkLaborLineItemIds, request.ServiceBayId),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> Cancel(
        Guid id,
        [FromBody] CancelRepairOrderRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelRepairOrderCommand(id, request.CancelReason), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}/pdf/{type}")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportPdf(
        Guid id,
        string type,
        [FromQuery] string? token = null,
        [FromQuery] Guid? revisionId = null,
        CancellationToken cancellationToken = default)
    {
        var pdf = await sender.Send(
            new ExportRepairOrderPdfQuery(id, type, token, revisionId),
            cancellationToken);
        return File(pdf.Content, pdf.ContentType, pdf.FileName);
    }
}

public sealed record SaveQuoteDraftRequest(
    string? DiagnosticSummary,
    decimal OrderDiscountPercent,
    IReadOnlyList<QuoteLineItemInput> Items);

public sealed record ApproveDiscountOverrideRequest(string Reason);

public sealed record CreateSupplementalQuoteRequest(IReadOnlyList<QuoteLineItemInput> Items);

public sealed record ApproveByAdvisorRequest(
    string AdvisorNote,
    Guid? QuoteRevisionId = null,
    IReadOnlyList<Guid>? SelectedLineItemIds = null,
    bool DeclineAll = false);

public sealed record AssignBayAndStartRequest(Guid ServiceBayId);

public sealed record QcReviewRequest(
    bool Passed,
    string? QcNote = null,
    IReadOnlyList<Guid>? ReworkLaborLineItemIds = null,
    Guid? ServiceBayId = null);

public sealed record CancelRepairOrderRequest(string CancelReason);

public sealed record PresignRoMediaUploadRequest(
    RoMediaTargetCategory Category,
    IntakeMediaSlot? Slot,
    Guid? RoLineItemId,
    MediaType? MediaType,
    string FileName,
    string ContentType,
    long FileSizeBytes);

public sealed record ConfirmRoMediaUploadRequest(
    RoMediaTargetCategory Category,
    IntakeMediaSlot? Slot,
    Guid? RoLineItemId,
    MediaType? MediaType,
    string ObjectKey,
    string ContentType,
    long FileSizeBytes,
    string? Caption = null);
