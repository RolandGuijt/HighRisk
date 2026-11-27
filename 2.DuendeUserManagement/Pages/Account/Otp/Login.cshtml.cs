using System.ComponentModel.DataAnnotations;
using Duende.UserManagement;
using Duende.UserManagement.Authentication.Otp;
using Duende.UserManagement.Profiles;
using Test.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Test.Pages.Account.Otp;

/// <summary>
/// OTP-first login: collects an email address and sends a one-time code. Also offers a discoverable
/// (usernameless) passkey sign-in via <c>authenticateWithDiscoverablePasskey</c> from UserManagement's
/// mapped passkeys.js (see <c>HostingExtensions.ConfigurePipeline</c>'s
/// <c>MapUserManagement()</c> call).
/// </summary>
[AllowAnonymous]
public class LoginModel(IOtpSender otpSender, OtpCookieService otpCookieService, OtpDeliveryInfo otpDeliveryInfo, IUserProfileAdmin profileAdmin) : PageModel
{
    [BindProperty]
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    public string ReturnUrl { get; set; } = "/";

    public string? ErrorMessage { get; set; }

    public bool IsConsoleOtpDelivery => otpDeliveryInfo.IsConsole;

    public IActionResult OnGet(string? returnUrl)
    {
        ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl! : "/";
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl, CancellationToken cancellationToken)
    {
        ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl! : "/";

        if (!ModelState.IsValid)
        {
            return Page();
        }

        // Canonical lowercase email: it becomes the OTP subject and the stored, case-sensitive
        // lookup key (admin bootstrap, password sign-in), so "A@x.com" and "a@x.com" are one user.
        // Accounts created with a mixed-case email before this keep their original address.
        Email = await UserEmails.ResolveStoredEmailAsync(profileAdmin, Email, cancellationToken);
        var address = new OtpAddress(OtpChannel.Email, EmailAddress.Create(Email));

        // The response is deliberately identical for a known vs. unknown email address: SendOtpResult
        // never reveals account existence (UM's IOtpSender always attempts to send, and self-signup
        // happens transparently on first successful code verification in LoginVerify), so this branch
        // never distinguishes "no such account" from "account exists": only whether an OTP was sent,
        // or sending was throttled, which is generic infrastructure-level feedback, not an account
        // existence signal.
        switch (await otpSender.TrySendOtpAsync(address, cancellationToken))
        {
            case SendOtpResult.Sent sent:
                otpCookieService.StoreOtpData(new OtpData(Email, sent.Token.ToString(), sent.ExpiresAtUtc, ReturnUrl));
                return RedirectToPage("./LoginVerify");
            case SendOtpResult.Blocked blocked:
                ErrorMessage = $"We couldn't send a verification code right now. Please try again in {Math.Ceiling(blocked.SendingBlockedFor.TotalSeconds)} second(s).";
                return Page();
            default:
                // Deliberately the same generic wording as the Blocked case would show to a user who
                // mistypes an address that happens to look valid but can't be delivered to, avoiding
                // leaking any distinction that could be used to enumerate accounts.
                ErrorMessage = "We couldn't send a verification code right now. Please try again.";
                return Page();
        }
    }
}
