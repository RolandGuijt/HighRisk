namespace Test;

/// <summary>
/// Reports whether OTP codes are currently delivered to the console rather than by email, so
/// pages and startup logging can react without re-reading configuration.
/// </summary>
/// <param name="isConsole">
/// <c>true</c> when no <c>Smtp</c> section is configured and <c>ConsoleOtpDispatcher</c>
/// is in use; <c>false</c> when SMTP delivery is configured.
/// </param>
public sealed class OtpDeliveryInfo(bool isConsole)
{
    /// <summary>Gets a value indicating whether OTP codes are written to the console.</summary>
    public bool IsConsole { get; } = isConsole;
}
