using GarageFlow.Application.Common.Models;
using GarageFlow.Application.Common.Security;
using GarageFlow.Application.Features.Reports.Commands;
using GarageFlow.Application.Features.Reports.Dtos;
using GarageFlow.Application.Features.Reports.Queries;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GarageFlow.Api.Controllers;

[ApiController]
[Route("api/v1/reports")]
public sealed class ReportsController(ISender sender) : ControllerBase
{
    [HttpGet("dashboard")]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(ExecutiveDashboardDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ExecutiveDashboardDto>> GetDashboard(
        [FromQuery] DateTimeOffset? fromDate,
        [FromQuery] DateTimeOffset? toDate,
        [FromQuery] string groupBy = "day",
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetExecutiveDashboardQuery(fromDate, toDate, groupBy),
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("maintenance-reminders")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(PagedResult<MaintenanceReminderDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<MaintenanceReminderDto>>> GetMaintenanceReminders(
        [FromQuery] ReminderStatus? status,
        [FromQuery] Guid? vehicleId,
        [FromQuery] Guid? customerId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetMaintenanceRemindersQuery(status, vehicleId, customerId, page, pageSize),
            cancellationToken);
        return Ok(result);
    }

    [HttpPatch("maintenance-reminders/{id:guid}/status")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(MaintenanceReminderDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<MaintenanceReminderDto>> UpdateMaintenanceReminderStatus(
        Guid id,
        [FromBody] UpdateMaintenanceReminderStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateMaintenanceReminderStatusCommand(id, request.Status),
            cancellationToken);
        return Ok(result);
    }
}

public sealed record UpdateMaintenanceReminderStatusRequest(ReminderStatus Status);
