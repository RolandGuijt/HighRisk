using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace Test;

/// <summary>
/// Stores the pending OTP challenge (email, opaque token, expiry, return URL) in an encrypted,
/// browser-scoped cookie between the "send code" and "verify code" steps of the OTP-first login flow.
/// The OTP code itself is never stored here, only the opaque <see cref="OtpData.Token"/> that
/// identifies the server-side challenge (see <c>Duende.UserManagement.Authentication.Otp.IOtpAuthenticator</c>).
/// </summary>
public sealed class OtpCookieService(
    IDataProtectionProvider dataProtectionProvider,
    IHttpContextAccessor httpContextAccessor)
{
    private const string CookieName = "__Host-OtpAuth";
    private const string Purpose = "OtpAuthentication.v1";

    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector(Purpose);

    private HttpContext HttpContext => httpContextAccessor.HttpContext
                                       ?? throw new InvalidOperationException("HttpContext is not available.");

    public void StoreOtpData(OtpData otpData)
    {
        var json = JsonSerializer.Serialize(otpData);
        var protectedData = _protector.Protect(json);

        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            IsEssential = true,
            Expires = otpData.ExpiresAtUtc
        };

        HttpContext.Response.Cookies.Append(CookieName, protectedData, cookieOptions);
    }

    public bool TryRetrieveOtpData([NotNullWhen(true)] out OtpData? otpData)
    {
        otpData = null;

        if (!HttpContext.Request.Cookies.TryGetValue(CookieName, out var encryptedData) ||
            string.IsNullOrEmpty(encryptedData))
        {
            return false;
        }

        try
        {
            var json = _protector.Unprotect(encryptedData);
            otpData = JsonSerializer.Deserialize<OtpData>(json);
            return otpData is not null;
        }
        catch (Exception)
        {
            // Tampered cookie, expired key, or corrupted data: treat as "no pending challenge".
            return false;
        }
    }

    public void ClearOtpData() => HttpContext.Response.Cookies.Delete(CookieName, new CookieOptions
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        IsEssential = true
    });
}

/// <summary>
/// The pending OTP challenge state persisted by <see cref="OtpCookieService"/> between the "send code"
/// and "verify code" steps.
/// </summary>
public sealed record OtpData(string Email, string Token, DateTimeOffset ExpiresAtUtc, string? ReturnUrl);
