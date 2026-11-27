using Microsoft.AspNetCore.Authorization;

namespace Api.Authorization;

public class MaxAgeRequirement(TimeSpan maxAge) 
    : IAuthorizationRequirement
{
    public TimeSpan MaxAge { get; } = maxAge;
}