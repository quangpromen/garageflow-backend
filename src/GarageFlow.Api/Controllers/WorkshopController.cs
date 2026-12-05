using GarageFlow.Application.Common.Security;
using GarageFlow.Application.Features.Workshop.Commands;
using GarageFlow.Application.Features.Workshop.Dtos;
using GarageFlow.Application.Features.Workshop.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GarageFlow.Api.Controllers;

[ApiController]
[Route("api/v1/workshop")]
public sealed class WorkshopController(ISender sender) : ControllerBase
{
    [HttpGet("kanban")]
    [Authorize(Policy = Policies.OperationsStaff)]
    [ProducesResponseType(typeof(WorkshopKanbanBoardDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<WorkshopKanbanBoardDto>> GetKanban(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetWorkshopKanbanQuery(), cancellationToken);
        return Ok(result);
    }

    [HttpGet("my-tasks")]
    [Authorize(Policy = Policies.TechnicianOrAdmin)]
    [ProducesResponseType(typeof(IReadOnlyList<TechnicianMyTaskItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TechnicianMyTaskItemDto>>> GetMyTasks(
        [FromQuery] Guid? technicianId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetTechnicianMyTasksQuery(technicianId), cancellationToken);
        return Ok(result);
    }

    [HttpPost("tasks/{lineItemId:guid}/start")]
    [Authorize(Policy = Policies.TechnicianOrAdmin)]
    [ProducesResponseType(typeof(TechnicianTaskActionResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TechnicianTaskActionResultDto>> StartTask(
        Guid lineItemId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StartTechnicianTaskCommand(lineItemId), cancellationToken);
        return Ok(result);
    }

    [HttpPost("tasks/{lineItemId:guid}/complete")]
    [Authorize(Policy = Policies.TechnicianOrAdmin)]
    [ProducesResponseType(typeof(TechnicianTaskActionResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TechnicianTaskActionResultDto>> CompleteTask(
        Guid lineItemId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteTechnicianTaskCommand(lineItemId), cancellationToken);
        return Ok(result);
    }
}
