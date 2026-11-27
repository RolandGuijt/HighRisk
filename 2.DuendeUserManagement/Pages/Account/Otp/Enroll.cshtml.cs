using Duende.IdentityModel;
using Duende.UserManagement;
using Duende.UserManagement.Authentication;
using Test.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Account.Otp;

/// <summary>
/// Post-signup, skippable passkey enrollment. Reachable only from a fresh, currently-authenticated OTP
/// session (see <see cref="LoginVerifyModel"/>): the actual WebAuthn registration ceremony itself runs
/// entirely client-side against UserManagement's own mapped endpoints
/// (<c>/passkeys/register/*</c>, mapped by <c>MapUserManagement()</c>),
/// which independently enforce <c>[Authorize]</c>, a single-use expiring challenge, and origin/rpID
/// validation against the pinned <c>Passkeys:AllowedOrigins</c> configuration; this page adds an
/// additional freshness requirement on top of that.
/// </summary>
[Authorize]
public class EnrollModel(IUserAuthenticatorsSelfService authenticatorsSelfService) : PageModel
{
    public string ReturnUrl { get; set; } = "/";

    public async Task<IActionResult> OnGetAsync(string? returnUrl, CancellationToken cancellationToken)
    {
        ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl! : "/";

        if (!HasFreshOtpAuthentication())
        {
            // No fresh authenticated context: refuse enrollment and send the user back through
            // OTP login rather than silently allowing a stale session to add a new credential.
            return RedirectToPage("./Login", new { returnUrl = ReturnUrl });
        }

        var subjectId = UserSubjectId.Create(User.FindFirst(JwtClaimTypes.Subject)?.Value
            ?? throw new InvalidOperationException("Authenticated principal is missing a subject claim."));

        var authenticators = await authenticatorsSelfService.TryGetAsync(subjectId, cancellationToken);
        if (authenticators is { Passkeys.Count: > 0 })
        {
            // Already has a passkey (e.g. revisited this page directly): nothing to do.
            return LocalRedirect(ReturnUrl);
        }

        return Page();
    }

    public IActionResult OnPostSkip(string? returnUrl) => LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");

    private bool HasFreshOtpAuthentication() =>
        FreshOtpAuthentication.IsFresh(User, TimeProvider.System.GetUtcNow());
}
