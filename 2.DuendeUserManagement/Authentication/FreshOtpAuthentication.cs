using System.Globalization;
using System.Security.Claims;
using Duende.UserManagement.Authentication;
using Microsoft.Extensions.Options;

namespace Test.Authentication;

/// <summary>
/// Freshness check on the <c>otp_auth_time</c> claim set at OTP sign-in. Sensitive operations
/// (passkey enrollment, setting a password) require a recently-verified session.
/// </summary>
internal static class FreshOtpAuthentication
{
    public const string ClaimType = "otp_auth_time";

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    public static bool IsFresh(ClaimsPrincipal user, DateTimeOffset now)
    {
        var claim = user.FindFirst(ClaimType)?.Value;
        if (claim is null
            || !long.TryParse(claim, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unixSeconds)
            || unixSeconds < DateTimeOffset.MinValue.ToUnixTimeSeconds()
            || unixSeconds > DateTimeOffset.MaxValue.ToUnixTimeSeconds())
        {
            return false;
        }

        var age = now - DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
        return age <= Window;
    }

    /// <summary>
    /// Returns 403 for passkey registration requests without a fresh OTP sign-in, so the
    /// endpoints enforce the same rule as the Enroll page. Authentication itself is enforced
    /// by the endpoints' own <c>RequireAuthorization</c>; sign-in endpoints are untouched.
    /// </summary>
    public static IApplicationBuilder UseFreshOtpForPasskeyRegistration(this WebApplication app)
    {
        var routes = app.Services.GetRequiredService<IOptions<UserAuthenticationEndpointOptions>>().Value.Passkeys;
        var registerPaths = new[]
        {
            new PathString(routes.Route + routes.BeginRegistration),
            new PathString(routes.Route + routes.CompleteRegistration),
        };

        return app.Use(async (context, next) =>
        {
            var isRegister = registerPaths.Any(p => context.Request.Path.StartsWithSegments(p));
            if (isRegister && context.User.Identity?.IsAuthenticated == true
                && !IsFresh(context.User, TimeProvider.System.GetUtcNow()))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            await next(context);
        });
    }
}
