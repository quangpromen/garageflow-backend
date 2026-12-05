using GarageFlow.Application.Features.Auth.Commands;
using GarageFlow.Application.Features.Auth.Dtos;
using GarageFlow.Application.Features.Auth.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GarageFlow.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(ISender sender) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return Ok(result);
    }

    [HttpGet("demo-personas")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<DemoPersonaDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DemoPersonaDto>>> GetDemoPersonas(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetDemoPersonasQuery(), cancellationToken);
        return Ok(result);
    }

    [HttpPost("demo-login/{username}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponseDto>> DemoLogin(string username, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DemoLoginCommand(username), cancellationToken);
        return Ok(result);
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<UserProfileDto>> Me(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCurrentUserQuery(), cancellationToken);
        return Ok(result);
    }
}
