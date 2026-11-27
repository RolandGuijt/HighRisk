using System.Globalization;
using Api.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Authorization.Policy;

namespace ClientStepUp.Web.Authorization;

public class StepUpAuthorizationMiddlewareResultHandler 
    : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();
    
    public new async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authResult)
    {
        // If the authorization was forbidden due to a step-up requirement
        // challenge the user again to log back in passing requirements to IdentityServer
        if (authResult.Forbidden)
        {
            var failures = authResult
                .AuthorizationFailure!
                .FailedRequirements
                .ToList();
            
            var maxAgeRequirement = failures.OfType<MaxAgeRequirement>().FirstOrDefault();
            var mfaRequirement = failures.OfType<ClaimsAuthorizationRequirement>()
                .FirstOrDefault(r => r.ClaimType == "amr" && r.AllowedValues!.Contains("mfa"));

            if (maxAgeRequirement is not null || mfaRequirement is not null)
            {
                AuthenticationProperties props = new();
                if (maxAgeRequirement is not null)
                {
                    var totalSeconds = maxAgeRequirement.MaxAge.TotalSeconds.ToString(CultureInfo.InvariantCulture);
                    props.Items.Add("max_age", totalSeconds);
                }
                if (mfaRequirement is not null)
                {
                    props.Items.Add("acr_values", "mfa");
                }
                
                await context.ChallengeAsync("oidc", props);
                // make sure to end here or else the default implementation will run
                return;
            }
        }
        
        // Fall back to the default implementation.
        await _default.HandleAsync(next, context, policy, authResult);
    }
}