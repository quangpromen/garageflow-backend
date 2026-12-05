using GarageFlow.Domain.Entities;
using GarageFlow.Domain.Enums;

namespace GarageFlow.Application.Features.Auth.Dtos;

public sealed record UserProfileDto(
    Guid Id,
    string Username,
    string FullName,
    string Phone,
    string? Email,
    UserRole Role,
    decimal DefaultCommissionPercent,
    string? Specialty,
    bool IsDemoAccount)
{
    public static UserProfileDto FromEntity(User user) => new(
        user.Id,
        user.Username,
        user.FullName,
        user.Phone,
        user.Email,
        user.Role,
        user.DefaultCommissionPercent,
        user.Specialty,
        user.IsDemoAccount);
}

public sealed record AuthResponseDto(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    UserProfileDto User);

public sealed record DemoPersonaDto(
    string Username,
    string FullName,
    UserRole Role,
    string? Specialty,
    decimal DefaultCommissionPercent,
    string Description);
