using GarageFlow.Domain.Enums;

namespace GarageFlow.Application.Common.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Username { get; }
    string? FullName { get; }
    string? Role { get; }
    UserRole? RoleEnum { get; }
    string? IpAddress { get; }
    bool IsAuthenticated { get; }
}
