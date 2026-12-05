using GarageFlow.Domain.Entities;

namespace GarageFlow.Application.Common.Interfaces;

public sealed record AuthTokenResult(string AccessToken, DateTimeOffset ExpiresAt);

public interface IJwtTokenGenerator
{
    AuthTokenResult GenerateToken(User user);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}
