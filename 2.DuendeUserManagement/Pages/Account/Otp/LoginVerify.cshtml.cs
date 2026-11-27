using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Duende.IdentityModel;
using Duende.IdentityServer;
using Duende.Storage.EntityAttributeValue;
using Duende.UserManagement.Authentication;
using Duende.UserManagement.Authentication.Otp;
using Duende.UserManagement.Membership;
using Duende.UserManagement.Profiles;
using Test.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Account.Otp;

/// <summary>
/// Verifies the OTP code sent by <see cref="LoginModel"/>. On success: signs the user in, silently
/// self-signs-up (creates a UM user profile) when the email address has never been seen before, and
/// then either sends the user to the (skippable) passkey enrollment page (when they have no passkey
/// yet) or back to the original return URL.
/// </summary>
[AllowAnonymous]
public class LoginVerifyModel(
    IOtpAuthenticator otpAuthenticator,
    IUserProfileSelfService profileSelfService,
    IUserAuthenticatorsSelfService authenticatorsSelfService,
    IMembershipAdmin membershipAdmin,
    OtpCookieService otpCookieService,
    OtpDeliveryInfo otpDeliveryInfo)
    : PageModel
{
    [BindProperty]
    [Required]
    public string Code { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string ReturnUrl { get; set; } = "/";

    public string? ErrorMessage { get; set; }

    public bool IsConsoleOtpDelivery => otpDeliveryInfo.IsConsole;

    public IActionResult OnGet()
    {
        if (!otpCookieService.TryRetrieveOtpData(out var otpData))
        {
            return RedirectToPage("./Login");
        }

        Email = otpData.Email;
        ReturnUrl = Url.IsLocalUrl(otpData.ReturnUrl) ? otpData.ReturnUrl! : "/";

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!otpCookieService.TryRetrieveOtpData(out var otpData))
        {
            ErrorMessage = "Your session has expired. Please start again.";
            return RedirectToPage("./Login");
        }

        Email = otpData.Email;
        ReturnUrl = Url.IsLocalUrl(otpData.ReturnUrl) ? otpData.ReturnUrl! : "/";

        if (!ModelState.IsValid)
        {
            ErrorMessage = "Please enter a valid verification code.";
            return Page();
        }

        // Single-use, expiring, and race-safe by construction: IOtpAuthenticator verifies the code
        // against the stored token and invalidates it as part of the same operation, so a replayed or
        // concurrently-submitted code (even a correct one submitted twice) only ever succeeds once.
        if (await otpAuthenticator.TryAuthenticateAsync(
                PlainTextOtp.Create(Code),
                OtpToken.Create(otpData.Token),
                cancellationToken) is not OtpAuthenticationResult.Success result)
        {
            ErrorMessage = "That code is invalid or has expired. Please try again.";
            return Page();
        }

        otpCookieService.ClearOtpData();

        var isNewUser = false;

        // Self-signup: silently create a UM user profile for a never-before-seen email address.
        // This does not grant any admin/role claim; the "role" claims added to the sign-in cookie
        // below only ever reflect roles the user already has in the store, and granting is
        // exclusively via the config-driven admin bootstrap (see AdminBootstrap.cs), never via
        // sign-in/signup.
        if (await profileSelfService.TryGetAsync(result.UserSubjectId, cancellationToken) is not { } profile)
        {
            isNewUser = true;
            var schema = await profileSelfService.GetSchemaAsync(cancellationToken);
            var attributes = new AttributeValueCollection(schema);
            attributes.Set(UserAttributes.Email, result.Address.SubjectId.ToString());
            if (await profileSelfService.TryCreateAsync(
                    result.UserSubjectId, attributes.Validate(), cancellationToken) is not { } created)
            {
                ErrorMessage = "We couldn't create your account. Please try again.";
                return Page();
            }

            profile = created;
        }

        _ = profile;

        var hasPasskey = (await authenticatorsSelfService.TryGetAsync(result.UserSubjectId, cancellationToken))
            ?.Passkeys.Count > 0;

        // Reflects (never grants) the user's currently-assigned roles, e.g. an "admin" role
        // granted by AdminBootstrap.cs, as "role" claims on the local sign-in cookie, so
        // Config.Policies.Admin can be satisfied for a promoted user. A role-less user simply
        // gets no role claims back; this call cannot itself elevate anyone.
        var roleClaims = await RoleClaimsReader.GetRoleClaimsAsync(
            membershipAdmin, result.UserSubjectId, cancellationToken);

        var identityServerUser = new IdentityServerUser(result.UserSubjectId.ToString())
        {
            AdditionalClaims =
            [
                new Claim(JwtClaimTypes.Email, result.Address.SubjectId.ToString()),
                new Claim(JwtClaimTypes.AuthenticationMethod, "otp"),
                // Records when this OTP authentication happened, so the passkey enrollment page can
                // require a *fresh* authenticated context (see Enroll.cshtml.cs) rather than trusting
                // an arbitrarily old sign-in cookie.
                new Claim("otp_auth_time", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture)),
                .. roleClaims
            ]
        };

        await HttpContext.SignInAsync(identityServerUser, new AuthenticationProperties
        {
            IsPersistent = true,
            IssuedUtc = DateTimeOffset.UtcNow,
            AllowRefresh = true
        });

        if (isNewUser || !hasPasskey)
        {
            return RedirectToPage("./Enroll", new { returnUrl = ReturnUrl });
        }

        return LocalRedirect(ReturnUrl);
    }
}
