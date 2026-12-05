using GarageFlow.Application.Common.Security;
using GarageFlow.Application.Features.Workshop.Commands;
using GarageFlow.Application.Features.Workshop.Dtos;
using GarageFlow.Application.Features.Workshop.Queries;
using GarageFlow.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GarageFlow.Api.Controllers;

[ApiController]
[Route("api/v1/workshop/bays")]
[Authorize(Policy = Policies.WorkshopStaff)]
public sealed class WorkshopBaysController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ServiceBayDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ServiceBayDto>>> GetAll(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetServiceBaysQuery(), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ServiceBayDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ServiceBayDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetServiceBayByIdQuery(id), cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    [ProducesResponseType(typeof(ServiceBayDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<ServiceBayDto>> Create([FromBody] CreateServiceBayCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.FrontDesk)]
    [ProducesResponseType(typeof(ServiceBayDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ServiceBayDto>> Update(Guid id, [FromBody] UpdateServiceBayRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdateServiceBayCommand(
            id,
            request.Name,
            request.BayType,
            request.Status,
            request.SortOrder), cancellationToken);

        return Ok(result);
    }
}

public sealed record UpdateServiceBayRequest(
    string Name,
    BayType BayType,
    BayStatus Status,
    int SortOrder);
