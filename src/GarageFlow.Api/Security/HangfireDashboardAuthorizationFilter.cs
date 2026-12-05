using GarageFlow.Domain.Enums;
using Hangfire.Dashboard;

namespace GarageFlow.Api.Security;

public sealed class HangfireDashboardAuthorizationFilter(bool allowAnonymousInDevelopment)
    : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        if (allowAnonymousInDevelopment)
        {
            return true;
        }

        var httpContext = context.GetHttpContext();
        return httpContext.User.Identity?.IsAuthenticated == true &&
               httpContext.User.IsInRole(nameof(UserRole.Admin));
    }
}
