using System.Globalization;
using System.Security.Claims;
using Duende.IdentityModel;
using Duende.IdentityServer;
using Duende.UserManagement.Authentication;
using Duende.UserManagement.Authentication.Otp;
using Duende.UserManagement.Authentication.Passkeys;
using Duende.UserManagement.Membership;
using Microsoft.AspNetCore.Authentication;

namespace Test.Authentication;

/// <summary>
/// Completes a passkey sign-in the same way the product's default handler does (amr "passkey",
/// auth_time, email, persistent cookie), and additionally reflects the user's currently-assigned
/// roles as "role" claims, exactly like the OTP and password sign-ins do. Without this, a promoted
/// admin who signs in with a passkey would lose access to <c>Config.Policies.Admin</c>. It never
/// grants a role and, unlike OTP sign-in, deliberately does not set <c>otp_auth_time</c>: a passkey
/// sign-in is not a fresh OTP context for the password Set / passkey Enroll pages.
/// </summary>
internal sealed class RoleAwarePasskeySignInHandler(IMembershipAdmin membershipAdmin) : IPasskeySignInHandler
{
    public async Task<IResult> SignInAsync(
        HttpContext context, UserAuthenticators user, bool userVerified, bool backedUp, CancellationToken cancellationToken)
    {
        var email = user.OtpAddresses
            .FirstOrDefault(a => a.Channel == OtpChannel.Email)
            ?.SubjectId.ToString();

        var roleClaims = await RoleClaimsReader.GetRoleClaimsAsync(membershipAdmin, user.SubjectId, cancellationToken);

        var identityServerUser = new IdentityServerUser(user.SubjectId.Value)
        {
            AdditionalClaims =
            [
                new Claim(JwtClaimTypes.AuthenticationMethod, "passkey"),
                new Claim(JwtClaimTypes.AuthenticationTime, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)),
                .. roleClaims
            ]
        };

        if (email is not null)
        {
            identityServerUser.AdditionalClaims.Add(new Claim(JwtClaimTypes.Email, email));
        }

        await context.SignInAsync(identityServerUser, new AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8),
            IssuedUtc = DateTimeOffset.UtcNow,
            AllowRefresh = true
        });

        return new PasskeyCompleteAuthenticationResult(userVerified, backedUp);
    }
}
