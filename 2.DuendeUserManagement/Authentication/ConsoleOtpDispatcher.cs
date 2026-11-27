using Duende.UserManagement.Authentication.Otp;

namespace Test.Authentication;

/// <summary>
/// An <see cref="IOtpDispatcher"/> that writes the one-time password to the console. Used when
/// no <c>Smtp</c> section is configured; see
/// <c>Extensions/HostingExtensions.cs</c> for the selection logic. Uses
/// <see cref="Console"/> directly, not <see cref="ILogger"/>, so codes bypass the app's logging
/// pipeline. Many hosts (containers, App Service, systemd) still collect standard output into a
/// central log, so anyone with access to that host's logs could read a code written here.
/// Replace with a real delivery channel before production.
/// </summary>
public sealed class ConsoleOtpDispatcher : IOtpDispatcher
{
    /// <inheritdoc />
    /// <remarks>This dispatcher can attempt to dispatch to any address/channel.</remarks>
    public bool CanDispatch(OtpAddress address) => true;

    /// <inheritdoc />
    public Task DispatchAsync(OtpAddress address, PlainTextOtp otp, TimeSpan expiresAfter, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(otp);

        var sanitizedSubjectId = Sanitize(address.SubjectId.ToString());

        Console.WriteLine("**********");
        Console.WriteLine(
            $"OTP for {sanitizedSubjectId}: {otp.Text} (expires in {expiresAfter.TotalMinutes:F0} min). " +
            "Configure Smtp to deliver by email.");
        Console.WriteLine("**********");

        return Task.CompletedTask;
    }

    // Replaces control characters (e.g. \r, \n) with '?' so a crafted address can't inject extra
    // lines or otherwise manipulate what shows up in the console.
    private static string Sanitize(string value)
    {
        var buffer = new char[value.Length];
        for (var i = 0; i < value.Length; i++)
        {
            buffer[i] = char.IsControl(value[i]) ? '?' : value[i];
        }

        return new string(buffer);
    }
}
