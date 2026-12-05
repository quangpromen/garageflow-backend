using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Common.Security;
using GarageFlow.Application.Features.Reports.Dtos;
using GarageFlow.Application.Features.Reports.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GarageFlow.Api.Controllers;

[ApiController]
[Route("api/v1/audit-logs")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class AuditLogsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AuditLogDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetAll(
        [FromQuery] Guid? userId,
        [FromQuery(Name = "action")] string? actionFilter,
        [FromQuery] string? entityName,
        [FromQuery] string? entityId,
        [FromQuery] DateTimeOffset? fromDate,
        [FromQuery] DateTimeOffset? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetAuditLogsQuery(userId, actionFilter, entityName, entityId, fromDate, toDate, page, pageSize),
            cancellationToken);
        return Ok(result);
    }
}
