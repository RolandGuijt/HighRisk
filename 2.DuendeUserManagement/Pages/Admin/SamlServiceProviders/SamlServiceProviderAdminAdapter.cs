using System.ComponentModel.DataAnnotations;
using Duende.IdentityServer.Admin;
using Duende.IdentityServer.Admin.SamlServiceProviders;
using Duende.Storage;
using Duende.Storage.Querying;
using Test.Extensions;

namespace Test.Pages.Admin.SamlServiceProviders;

/// <summary>
/// Backs the SAML Service Provider admin pages using the Duende storage
/// <see cref="ISamlServiceProviderAdmin"/> API. Works on the shared
/// <see cref="SamlServiceProviderSummaryModel"/>/<see cref="SamlServiceProviderEditModel"/>
/// view models.
/// </summary>
public class SamlServiceProviderAdminAdapter(ISamlServiceProviderAdmin admin) : ISamlServiceProviderStore
{
    public async Task<IEnumerable<SamlServiceProviderSummaryModel>> GetAllAsync(string? filter, CancellationToken cancellationToken)
    {
        var spFilter = string.IsNullOrWhiteSpace(filter) ? null : new SamlServiceProviderFilter { EntityId = filter };
        var items = await StorageQueryPaging.ReadAllAsync(range =>
            admin.QueryAsync(QueryRequest.Create<SamlServiceProviderFilter, SamlServiceProviderSortField>(spFilter, range), cancellationToken));

        return [.. items.Select(x => new SamlServiceProviderSummaryModel
        {
            Id = x.Id.ToString(),
            EntityId = x.EntityId,
            DisplayName = x.DisplayName,
            Enabled = x.Enabled,
            CertificateCount = x.CertificateCount,
            AllowedScopeCount = x.AllowedScopeCount
        })];
    }

    public async Task<SamlServiceProviderEditModel?> GetByIdAsync(string id, CancellationToken cancellationToken)
    {
        if (!SamlServiceProviderId.TryCreate(id, out var typedId))
        {
            return null;
        }

        var result = await admin.GetAsync(typedId, cancellationToken);
        if (!result.Found)
        {
            return null;
        }

        return ToEditModel(id, result.Item, result.Version.ToString());
    }

    public async Task<string> CreateAsync(SamlServiceProviderEditModel model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);

        var create = ToCreate(model);
        var result = await admin.CreateAsync(create, cancellationToken);
        if (!result.IsSuccess)
        {
            throw new ValidationException(string.Join("; ", result.Errors.Select(e => e.Message)));
        }

        return result.Id.ToString();
    }

    public async Task UpdateAsync(string id, SamlServiceProviderEditModel model, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (!SamlServiceProviderId.TryCreate(id, out var typedId))
        {
            throw new ValidationException("Invalid SAML Service Provider id.");
        }

        if (!DataVersion.TryCreate(model.DataVersion, out var expectedVersion))
        {
            throw new ValidationException("Missing or invalid concurrency token; please reload and try again.");
        }

        var update = ToUpdate(model);
        var result = await admin.UpdateAsync(typedId, update, expectedVersion, cancellationToken);
        if (!result.IsSuccess)
        {
            // Keep the stale token: the admin must reload before a retry can succeed.
            if (result.Errors.Any(e => e.Code == "version_conflict"))
            {
                throw new ValidationException("This service provider was changed by someone else. Reload the page to see the latest version, then apply your changes again.");
            }

            var message = string.Join("; ", result.Errors.Select(e => e.Message));
            throw new ValidationException(message);
        }
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken)
    {
        if (SamlServiceProviderId.TryCreate(id, out var typedId))
        {
            (await admin.DeleteAsync(typedId, cancellationToken)).EnsureDeleted();
        }
    }

    private static CreateSamlServiceProvider ToCreate(SamlServiceProviderEditModel model) => new()
    {
        EntityId = model.EntityId.Trim(),
        DisplayName = model.DisplayName,
        Description = model.Description,
        Enabled = model.Enabled,
        ClockSkew = model.ClockSkewSeconds.HasValue ? TimeSpan.FromSeconds(model.ClockSkewSeconds.Value) : null,
        RequestMaxAge = model.RequestMaxAgeSeconds.HasValue ? TimeSpan.FromSeconds(model.RequestMaxAgeSeconds.Value) : null,
        AssertionLifetime = model.AssertionLifetimeSeconds.HasValue ? TimeSpan.FromSeconds(model.AssertionLifetimeSeconds.Value) : null,
        AssertionConsumerServiceUrls = [.. model.AcsEndpoints.Select(e => new SamlIndexedEndpointConfiguration
        {
            Location = e.Location,
            Binding = e.Binding,
            Index = e.Index,
            IsDefault = e.IsDefault
        })],
        SingleLogoutServiceUrls = [.. model.SloEndpoints.Select(e => new SamlEndpointConfiguration
        {
            Location = e.Location,
            Binding = e.Binding
        })],
        RequireSignedAuthnRequests = model.RequireSignedAuthnRequests,
        RequireSignedLogoutResponses = model.RequireSignedLogoutResponses,
        Certificates = [.. model.Certificates.Select(c => new SamlCertificateInput
        {
            Base64Data = c.Base64Data,
            Use = c.Use
        })],
        AllowIdpInitiated = model.AllowIdpInitiated,
        AllowedScopes = SamlServiceProviderEditModel.ParseList(model.AllowedScopesText),
        ClaimMappings = SamlServiceProviderEditModel.ParseMap(model.ClaimMappingsText),
        AuthnContextMappings = SamlServiceProviderEditModel.ParseMap(model.AuthnContextMappingsText),
        RequestedClaimTypes = SamlServiceProviderEditModel.ParseList(model.RequestedClaimTypesText),
        DefaultNameIdFormat = model.DefaultNameIdFormat,
        EmailNameIdClaimType = model.EmailNameIdClaimType,
        SigningBehavior = model.SigningBehavior,
        AllowedSignatureAlgorithms = SamlServiceProviderEditModel.ParseList(model.AllowedSignatureAlgorithmsText)
    };

    private static UpdateSamlServiceProvider ToUpdate(SamlServiceProviderEditModel model) => new()
    {
        EntityId = model.EntityId.Trim(),
        DisplayName = model.DisplayName,
        Description = model.Description,
        Enabled = model.Enabled,
        ClockSkew = model.ClockSkewSeconds.HasValue ? TimeSpan.FromSeconds(model.ClockSkewSeconds.Value) : null,
        RequestMaxAge = model.RequestMaxAgeSeconds.HasValue ? TimeSpan.FromSeconds(model.RequestMaxAgeSeconds.Value) : null,
        AssertionLifetime = model.AssertionLifetimeSeconds.HasValue ? TimeSpan.FromSeconds(model.AssertionLifetimeSeconds.Value) : null,
        AssertionConsumerServiceUrls = [.. model.AcsEndpoints.Select(e => new SamlIndexedEndpointConfiguration
        {
            Location = e.Location,
            Binding = e.Binding,
            Index = e.Index,
            IsDefault = e.IsDefault
        })],
        SingleLogoutServiceUrls = [.. model.SloEndpoints.Select(e => new SamlEndpointConfiguration
        {
            Location = e.Location,
            Binding = e.Binding
        })],
        RequireSignedAuthnRequests = model.RequireSignedAuthnRequests,
        RequireSignedLogoutResponses = model.RequireSignedLogoutResponses,
        Certificates = [.. model.Certificates.Select(c => new SamlCertificateInput
        {
            Id = Guid.TryParse(c.Id, out var certId) ? certId : Guid.Empty,
            Base64Data = c.Base64Data,
            Use = c.Use
        })],
        AllowIdpInitiated = model.AllowIdpInitiated,
        AllowedScopes = SamlServiceProviderEditModel.ParseList(model.AllowedScopesText),
        ClaimMappings = SamlServiceProviderEditModel.ParseMap(model.ClaimMappingsText),
        AuthnContextMappings = SamlServiceProviderEditModel.ParseMap(model.AuthnContextMappingsText),
        RequestedClaimTypes = SamlServiceProviderEditModel.ParseList(model.RequestedClaimTypesText),
        DefaultNameIdFormat = model.DefaultNameIdFormat,
        EmailNameIdClaimType = model.EmailNameIdClaimType,
        SigningBehavior = model.SigningBehavior,
        AllowedSignatureAlgorithms = SamlServiceProviderEditModel.ParseList(model.AllowedSignatureAlgorithmsText)
    };

    private static SamlServiceProviderEditModel ToEditModel(string id, SamlServiceProviderConfiguration model, string? dataVersion) => new()
    {
        Id = id,
        DataVersion = dataVersion,
        EntityId = model.EntityId,
        DisplayName = model.DisplayName,
        Description = model.Description,
        Enabled = model.Enabled,
        ClockSkewSeconds = model.ClockSkew.HasValue ? (int)model.ClockSkew.Value.TotalSeconds : null,
        RequestMaxAgeSeconds = model.RequestMaxAge.HasValue ? (int)model.RequestMaxAge.Value.TotalSeconds : null,
        AssertionLifetimeSeconds = model.AssertionLifetime.HasValue ? (int)model.AssertionLifetime.Value.TotalSeconds : null,
        AcsEndpoints = [.. model.AssertionConsumerServiceUrls.Select(e => new AcsEndpointInputModel
        {
            Location = e.Location,
            Binding = e.Binding,
            Index = e.Index,
            IsDefault = e.IsDefault
        })],
        SloEndpoints = [.. model.SingleLogoutServiceUrls.Select(e => new SloEndpointInputModel
        {
            Location = e.Location,
            Binding = e.Binding
        })],
        Certificates = [.. model.Certificates.Select(c => new CertificateInputModel
        {
            Id = c.Id.ToString(),
            Base64Data = c.Base64Data,
            Use = c.Use,
            Fingerprint = c.Thumbprint,
            Subject = c.Subject
        })],
        RequireSignedAuthnRequests = model.RequireSignedAuthnRequests,
        RequireSignedLogoutResponses = model.RequireSignedLogoutResponses,
        AllowIdpInitiated = model.AllowIdpInitiated,
        AllowedScopesText = SamlServiceProviderEditModel.JoinList(model.AllowedScopes),
        ClaimMappingsText = SamlServiceProviderEditModel.JoinMap(model.ClaimMappings),
        AuthnContextMappingsText = SamlServiceProviderEditModel.JoinMap(model.AuthnContextMappings),
        RequestedClaimTypesText = SamlServiceProviderEditModel.JoinList(model.RequestedClaimTypes),
        DefaultNameIdFormat = model.DefaultNameIdFormat,
        EmailNameIdClaimType = model.EmailNameIdClaimType,
        SigningBehavior = model.SigningBehavior,
        AllowedSignatureAlgorithmsText = SamlServiceProviderEditModel.JoinList(model.AllowedSignatureAlgorithms)
    };
}
