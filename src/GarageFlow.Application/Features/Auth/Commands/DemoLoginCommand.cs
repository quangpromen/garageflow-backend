using FluentValidation;
using GarageFlow.Application.Common.Interfaces;
using GarageFlow.Application.Features.Auth.Dtos;
using GarageFlow.Domain.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GarageFlow.Application.Features.Auth.Commands;

public sealed record DemoLoginCommand(string Username) : IRequest<AuthResponseDto>;

public sealed class DemoLoginCommandValidator : AbstractValidator<DemoLoginCommand>
{
    public DemoLoginCommandValidator()
    {
        RuleFor(x => x.Username).NotEmpty().MaximumLength(50);
    }
}

public sealed class DemoLoginCommandHandler(
    IApplicationDbContext db,
    IJwtTokenGenerator jwtTokenGenerator)
    : IRequestHandler<DemoLoginCommand, AuthResponseDto>
{
    public async Task<AuthResponseDto> Handle(DemoLoginCommand request, CancellationToken cancellationToken)
    {
        string normalizedUsername = request.Username.Trim().ToLowerInvariant();
        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == normalizedUsername && u.IsDemoAccount && u.IsActive, cancellationToken);

        if (user is null)
        {
            throw DomainException.NotFound($"Không tìm thấy tài khoản Demo '{request.Username}'.");
        }

        var token = jwtTokenGenerator.GenerateToken(user);
        return new AuthResponseDto(token.AccessToken, token.ExpiresAt, UserProfileDto.FromEntity(user));
    }
}
