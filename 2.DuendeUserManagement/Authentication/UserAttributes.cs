using Duende.Storage.EntityAttributeValue;
using Duende.UserManagement.Profiles;

namespace Test.Authentication;

/// <summary>
/// Defines the user profile attribute schema used by the user-management identity store, and bootstraps
/// it in <see cref="Duende.Storage"/>'s schema registry. <see cref="ISchemaAdmin"/> has no built-in
/// notion of "the" application schema; every application defines and registers its own set of
/// attributes for <c>SchemaId.UserProfile</c>, which is why this bootstrap step is application-owned
/// rather than a product default.
/// </summary>
internal static class UserAttributes
{
    public static readonly AttributeDefinition Email = new()
    {
        Code = AttributeCode.Create("email"),
        AttributeType = new ScalarAttributeType(ScalarDataType.String),
        Description = AttributeDescription.Create("User's email address."),
        // IsUnique is required so the email-based profile lookup used by the optional password
        // flow (Pages/Account/Password/Login.cshtml.cs) can find a profile by email. The
        // OTP-first flow does not need this. Kept true here rather than relying on a shared,
        // non-unique email attribute definition.
        IsUnique = true
    };

    /// <summary>
    /// Registers (or updates) the <c>SchemaId.UserProfile</c> schema with this application's
    /// attribute definitions. Idempotent: safe to call on every startup.
    /// </summary>
    public static async Task BootstrapAsync(this ISchemaAdmin schemaAdmin, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(schemaAdmin);

        var getResult = await schemaAdmin.GetAsync(SchemaId.UserProfile, cancellationToken);
        var schema = getResult.Found
            ? getResult.Item!
            : new SchemaConfiguration { SchemaId = SchemaId.UserProfile };

        // Replace by Code rather than blindly Add: the stored schema is loaded on every startup,
        // so adding again would append duplicates each restart. Removing first also lets a changed
        // app-owned definition (e.g. IsUnique) take effect.
        foreach (var definition in new[] { Email, OidcStandardAttributes.GivenName, OidcStandardAttributes.FamilyName })
        {
            foreach (var existing in schema.AttributeDefinitions.Where(d => d.Code == definition.Code).ToList())
            {
                _ = schema.AttributeDefinitions.Remove(existing);
            }

            schema.AttributeDefinitions.Add(definition);
        }

        if (getResult.Found)
        {
            _ = await schemaAdmin.UpdateAsync(SchemaId.UserProfile, schema, getResult.Version!.Value, cancellationToken);
        }
        else
        {
            _ = await schemaAdmin.CreateAsync(schema, cancellationToken);
        }
    }
}
