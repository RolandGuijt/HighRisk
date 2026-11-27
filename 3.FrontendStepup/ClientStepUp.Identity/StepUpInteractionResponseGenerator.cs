using System.Security.Claims;
using Duende.IdentityServer.Configuration;
using Duende.IdentityServer.ResponseHandling;
using Duende.IdentityServer.Services;
using Duende.IdentityServer.Validation;
using Duende.IdentityModel;

namespace ClientStepUp.Identity;

public class StepUpInteractionResponseGenerator(
    IdentityServerOptions options,
    TimeProvider clock,
    ILogger<AuthorizeInteractionResponseGenerator> logger,
    IConsentService consent,
    IProfileService profile)
    : AuthorizeInteractionResponseGenerator(options, clock, logger, consent, profile)
{
    protected override async Task<InteractionResponse> ProcessLoginAsync(ValidatedAuthorizeRequest request, CancellationToken ct)
    {
        var result = await base.ProcessLoginAsync(request, ct);

        if (!result.IsLogin && !result.IsError)
        {
            ArgumentNullException.ThrowIfNull(request.Subject);
            
            if (MfaRequired(request) && !AuthenticatedWithMfa(request.Subject))
            {
                if(UserDeclinedMfa(request.Subject))
                {
                    result.Error = OidcConstants.AuthorizeErrors.UnmetAuthenticationRequirements;
                }
                else
                {
                    result.RedirectUrl = "/Account/Mfa";
                }
            }
        }
        return result;
    }

    private bool MfaRequired(ValidatedAuthorizeRequest request) => 
        MfaRequestedByClient(request) || 
        (request is {Subject.Identity.Name: {} name} && AlwaysUseMfaForUser(name));

    private bool MfaRequestedByClient(ValidatedAuthorizeRequest request)
    {
        return request.AuthenticationContextReferenceClasses?.Contains("mfa") == true;
    }

    // If you have the requirement that some users will always use MFA and
    // others will not, you could implement that here. This might be a user
    // controlled option, or set according to some business logic.
    private bool AlwaysUseMfaForUser(string sub)
    {
        return sub == "bob";
    }

    private bool AuthenticatedWithMfa(ClaimsPrincipal user) =>
        user.Claims.Any(c => c is { Type: "amr", Value: "mfa" });

    private bool UserDeclinedMfa(ClaimsPrincipal user) =>
        user.Claims.Any(c => c is { Type: "declined_mfa", Value: "true" });        
}
