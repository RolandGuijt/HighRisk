using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.Mail;
using Duende.UserManagement.Authentication.Otp;

namespace Test.Extensions;

/// <summary>
/// Validates a bound <see cref="SmtpOtpDispatcherOptions"/> instance, used by
/// Extensions/HostingExtensions.cs when Smtp:Host is configured.
/// </summary>
internal static class SmtpOptionsValidator
{
    /// <summary>
    /// Validates <paramref name="options"/>, collecting every missing/invalid key into a single
    /// message (both the config path, e.g. "Smtp:FromEmail", and its environment-variable form,
    /// e.g. "Smtp__FromEmail") instead of failing on the first problem found. Throws
    /// <see cref="InvalidOperationException"/> if anything is invalid; does nothing if the
    /// options are complete and valid.
    /// </summary>
    public static void Validate(SmtpOtpDispatcherOptions options)
    {
        var context = new ValidationContext(options);
        var results = new List<ValidationResult>();
        _ = Validator.TryValidateObject(options, context, results, validateAllProperties: true);

        var errors = new List<string>();
        foreach (var result in results)
        {
            var memberName = result.MemberNames.FirstOrDefault();
            errors.Add(memberName switch
            {
                "Host" => "Smtp:Host (env: Smtp__Host) is required.",
                "FromEmail" => "Smtp:FromEmail (env: Smtp__FromEmail) is required.",
                "FromName" => "Smtp:FromName (env: Smtp__FromName) is required.",
                _ => result.ErrorMessage ?? "Smtp configuration is invalid.",
            });
        }

        if (options.Port is < 1 or > 65535)
        {
            errors.Add($"Smtp:Port (env: Smtp__Port) must be between 1 and 65535, but was '{options.Port.ToString(CultureInfo.InvariantCulture)}'.");
        }

        if (!string.IsNullOrWhiteSpace(options.FromEmail) && !IsValidEmail(options.FromEmail))
        {
            errors.Add($"Smtp:FromEmail (env: Smtp__FromEmail) must be a valid email address, but was '{options.FromEmail}'.");
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "Smtp:Host is configured, so email delivery is required, but the Smtp configuration is invalid:" +
                Environment.NewLine +
                string.Join(Environment.NewLine, errors.Select(e => "  - " + e)));
        }
    }

    private static bool IsValidEmail(string value)
    {
        try
        {
            _ = new MailAddress(value);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
