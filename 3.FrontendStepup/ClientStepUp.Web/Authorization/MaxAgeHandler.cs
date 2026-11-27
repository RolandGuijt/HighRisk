
using Api.Authorization;
using Microsoft.AspNetCore.Authorization;

namespace ClientStepUp.Web.Authorization;

public class MaxAgeHandler : AuthorizationHandler<MaxAgeRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext ctx,
        MaxAgeRequirement requirement)
    {
        var authTimeClaim = ctx.User.FindFirst("auth_time")?.Value;
        if (authTimeClaim == null) 
        {
            return Task.CompletedTask;
        }

        var authTime = DateTimeOffset.FromUnixTimeSeconds(long.Parse(authTimeClaim));

        var timeSinceAuth = DateTime.UtcNow - authTime;

        if(timeSinceAuth < requirement.MaxAge)
        {
            ctx.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
