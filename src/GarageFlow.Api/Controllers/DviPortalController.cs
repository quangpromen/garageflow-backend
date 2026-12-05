using GarageFlow.Application.Features.DviPortal.Commands;
using GarageFlow.Application.Features.DviPortal.Dtos;
using GarageFlow.Application.Features.DviPortal.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GarageFlow.Api.Controllers;

[ApiController]
[Route("api/v1/dvi-portal")]
[AllowAnonymous]
[EnableRateLimiting("DviPortalPolicy")]
public sealed class DviPortalController(ISender sender) : ControllerBase
{
    [HttpGet("{token}")]
    [ProducesResponseType(typeof(DviQuoteViewDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DviQuoteViewDto>> GetByToken(
        string token,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetDviQuoteByTokenQuery(token), cancellationToken);
        return Ok(result);
    }

    [HttpPost("{token}/approve")]
    [ProducesResponseType(typeof(DviApproveResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DviApproveResponseDto>> Approve(
        string token,
        [FromBody] DviApproveRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        string? clientIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        string? userAgent = Request.Headers.UserAgent.ToString();

        var result = await sender.Send(
            new ApproveDviQuoteCommand(
                token,
                request.PhoneLast4,
                request.SelectedLineItemIds,
                request.CustomerFeedback,
                idempotencyKey,
                clientIp,
                userAgent),
            cancellationToken);

        return Ok(result);
    }

    [HttpPost("{token}/decline-all")]
    [ProducesResponseType(typeof(DviDeclineResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DviDeclineResponseDto>> DeclineAll(
        string token,
        [FromBody] DviDeclineRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        string? clientIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        string? userAgent = Request.Headers.UserAgent.ToString();

        var result = await sender.Send(
            new DeclineDviQuoteCommand(
                token,
                request.PhoneLast4,
                request.Reason,
                idempotencyKey,
                clientIp,
                userAgent),
            cancellationToken);

        return Ok(result);
    }
}

public sealed record DviApproveRequest(
    string PhoneLast4,
    IReadOnlyList<Guid> SelectedLineItemIds,
    string? CustomerFeedback = null);

public sealed record DviDeclineRequest(
    string PhoneLast4,
    string? Reason = null);
