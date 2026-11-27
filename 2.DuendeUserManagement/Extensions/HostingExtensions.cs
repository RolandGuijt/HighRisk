using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using Duende.IdentityServer;
using Duende.Storage.Sqlite;
using Duende.UserManagement;
using Duende.UserManagement.Authentication;
using Duende.UserManagement.Authentication.Otp;
using Duende.UserManagement.Authentication.Passkeys;
using Test.Authentication;
using Test.Pages.Admin.ApiScopes;
using Test.Pages.Admin.Clients;
using Test.Pages.Admin.IdentityScopes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.StaticFiles;
using Serilog;
using Serilog.Filters;

namespace Test.Extensions;

internal static class HostingExtensions
{
    public static WebApplicationBuilder ConfigureLogging(this WebApplicationBuilder builder)
    {
        // Write most logs to the console but diagnostic data to a file.
        // See https://duende.link/diagnostics
        _ = builder.Services.AddSerilog(lc =>
        {
            _ = lc.WriteTo.Logger(consoleLogger =>
            {
                _ = consoleLogger.WriteTo.Console(
                    outputTemplate: "[{Timestamp:HH:mm:ss} {Level}] {SourceContext}{NewLine}{Message:lj}{NewLine}{Exception}{NewLine}",
                    formatProvider: CultureInfo.InvariantCulture);
                if (builder.Environment.IsDevelopment())
                {
                    _ = consoleLogger.Filter.ByExcluding(Matching.FromSource("Duende.IdentityServer.Diagnostics.Summary"));
                }
            });
            if (builder.Environment.IsDevelopment())
            {
                _ = lc.WriteTo.Logger(fileLogger =>
                {
                    _ = fileLogger
                        .WriteTo.File("./diagnostics/diagnostic.log", rollingInterval: RollingInterval.Day,
                            fileSizeLimitBytes: 1024 * 1024 * 10, // 10 MB
                            rollOnFileSizeLimit: true,
                            outputTemplate: "[{Timestamp:HH:mm:ss} {Level}] {SourceContext}{NewLine}{Message:lj}{NewLine}{Exception}{NewLine}",
                            formatProvider: CultureInfo.InvariantCulture)
                        .Filter
                        .ByIncludingOnly(Matching.FromSource("Duende.IdentityServer.Diagnostics.Summary"));
                }).Enrich.FromLogContext().ReadFrom.Configuration(builder.Configuration);
            }
        });
        return builder;
    }

    public static WebApplication ConfigureServices(this WebApplicationBuilder builder)
    {
        _ = builder.Services.AddHttpContextAccessor();

        var razorPages = builder.Services.AddRazorPages();
        if (builder.Environment.IsDevelopment())
        {
            // Runtime compilation lets you edit .cshtml files without rebuilding during development; it's off elsewhere.
            _ = razorPages.AddRazorRuntimeCompilation();
        }

        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

        // Configure the JwtSecurityTokenHandler to not map inbound claims automatically
        JwtSecurityTokenHandler.DefaultMapInboundClaims = false;

        _ = builder.Services.AddSingleton<OtpCookieService>();

        // OTP dispatch: console when no Smtp section is configured, SMTP otherwise. Read once
        // here and exposed as a singleton so pages and startup logging can show the same answer
        // without re-reading configuration.
        var useConsoleOtpDispatcher = !builder.Configuration.GetSection("Smtp").Exists();
        _ = builder.Services.AddSingleton(new OtpDeliveryInfo(useConsoleOtpDispatcher));

        // Passkey sign-in must carry the user's "role" claims (see RoleAwarePasskeySignInHandler).
        // AddUserManagement registers its own handler with TryAddScoped, which is a no-op when an
        // IPasskeySignInHandler is already registered; registering ours first with AddScoped
        // therefore wins deterministically, regardless of what the product does later.
        _ = builder.Services.AddScoped<IPasskeySignInHandler, RoleAwarePasskeySignInHandler>();

        _ = builder.Services
            .AddIdentityServer(options =>
            {
                options.Events.RaiseErrorEvents = true;
                options.Events.RaiseInformationEvents = true;
                options.Events.RaiseFailureEvents = true;
                options.Events.RaiseSuccessEvents = true;

                options.ServerSideSessions.UserDisplayNameClaimType = "name";
                options.UserInteraction.LoginUrl = "/Account/Otp/Login";

                // Use a large chunk size for diagnostic logs in development where it will be redirected to a local file
                if (builder.Environment.IsDevelopment())
                {
                    options.Diagnostics.ChunkSize = 1024 * 1024 * 10; // 10 MB
                }
            })
            // OTP-first login (email -> one-time code -> sign in), self-signup for unknown emails,
            // and skippable post-signup passkey enrollment.
            .AddUserManagement(options =>
            {
                _ = options.Authentication(configure =>
                {
                    // OTP dispatch selection (see above). Register a different dispatcher here and
                    // update the OtpDeliveryInfo value above too, so the banner on the sign-in pages
                    // stays accurate.
                    if (useConsoleOtpDispatcher)
                    {
                        _ = configure.UseOtpDispatcher<ConsoleOtpDispatcher>();
                    }
                    else
                    {
                        // Smtp:Host is set, so email delivery is required to work: bind and validate
                        // the whole section up front and fail startup with one clear message rather
                        // than letting an incomplete/invalid config 500 the first OTP login attempt.
                        var smtpOptions = new SmtpOtpDispatcherOptions();
                        builder.Configuration.GetSection("Smtp").Bind(smtpOptions);
                        SmtpOptionsValidator.Validate(smtpOptions);

                        _ = configure.UseSmtpOtpDispatcher(x => builder.Configuration.GetSection("Smtp").Bind(x));
                    }

                    // Passkey ceremony configuration for single-factor passwordless sign-in:
                    //  - UserVerificationRequirement.Required: with no separate password factor,
                    //    the authenticator itself (PIN/biometric) must verify the user every time.
                    //  - ResidentKeyRequirement.Required: credentials must be discoverable so a
                    //    returning user can sign in with no username/email prompt.
                    //  - AllowedOrigins/ServerDomain are pinned to this app's own HTTPS origin,
                    //    deliberately not derived from the incoming request (which would allow
                    //    spoofing), and never a wildcard. Override to the real deployed origin in
                    //    every non-dev environment. Behind a reverse proxy, configure Forwarded
                    //    Headers Middleware so the public origin is what gets configured here.
                    _ = configure.Configure(auth => PasskeyOptionsSetup.Configure(auth.Passkeys, builder.Configuration));
                });
            })
            // Storage-backed attribute schemas: registers the ISchemaAdmin that SeedData uses to
            // bootstrap the user-profile attribute schema (Authentication/UserAttributes.cs).
            .AddDynamicSchemas()
            // AddStorage() selects the SQLite provider for the default storage instance;
            // AddConfigurationStorage() and AddOperationalStorage() route IdentityServer's data to it.
            // AddConfigurationStorage() also registers the admin services (IClientAdmin, IApiScopeAdmin,
            // IIdentityResourceAdmin, IIdentityProviderAdmin) used by the admin adapters below.
            .AddStorage(storage => storage.AddSqlite(options => options.ConnectionString = connectionString))
            .AddConfigurationStorage()
            .AddOperationalStorage()
            .AddServerSideSessions()
            // Registers the SAML 2.0 IdP endpoints (metadata, SSO/SLO). WantAuthnRequestsSigned
            // defaults to true; a registered SP must sign its AuthnRequests or set its own
            // RequireSignedAuthnRequests = false.
            //
            // If startup fails with a license error about SAML, your license doesn't include the
            // SAML 2.0 Identity Provider feature. Comment out the AddSaml line to run without the
            // SAML endpoints; the SAML admin pages keep working.
            .AddSaml()
            .AddLicenseSummary();

        // Backs the Clients/ApiScopes/IdentityScopes/Portal admin pages.
        // Adapters over the *Admin services AddConfigurationStorage() registered.
        _ = builder.Services.AddTransient<IClientStore, ClientAdminAdapter>();
        _ = builder.Services.AddTransient<IIdentityScopeStore, IdentityScopeAdminAdapter>();
        _ = builder.Services.AddTransient<IApiScopeStore, ApiScopeAdminAdapter>();
        _ = builder.Services.AddTransient<Pages.Portal.IPortalClientStore, Pages.Portal.ClientAdminAdapter>();
        _ = builder.Services.AddTransient<Pages.Admin.SamlServiceProviders.ISamlServiceProviderStore, Pages.Admin.SamlServiceProviders.SamlServiceProviderAdminAdapter>();

        // this adds the necessary config for the simple admin/config pages
        _ = builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy(Config.Policies.Admin,
                policy => policy.RequireClaim("role", "admin"));
        });

        // Behind a reverse proxy, trust its X-Forwarded-* headers so the issuer, redirect URIs and
        // generated URLs use the public scheme/host. Only proxies in KnownProxies/KnownNetworks
        // (localhost by default) are trusted; add yours, and set AllowedHosts to your public host.
        // See https://duende.link/proxy-servers.
        _ = builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            // options.KnownProxies.Add(IPAddress.Parse("10.0.0.4"));
            // options.KnownNetworks.Add(new IPNetwork(IPAddress.Parse("10.0.0.0"), 24));
        });

        // Keys are stored on local disk, which suits a single instance. Multiple instances need
        // shared, protected key storage. See https://docs.duendesoftware.com/general/data-protection.
        _ = builder.Services.AddDataProtection()
                   .SetApplicationName("IdentityServer")
                   .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "DataProtection-Keys")));

        return builder.Build();
    }

    public static WebApplication ConfigurePipeline(this WebApplication app)
    {
        // First, so everything after it sees the proxy's public scheme/host.
        _ = app.UseForwardedHeaders();

        _ = app.UseSerilogRequestLogging();

        if (app.Environment.IsDevelopment())
        {
            _ = app.UseDeveloperExceptionPage();
        }

        // Fallback CSP (incl. anti-framing), added only if nothing else (SecurityHeaders, IdentityServer)
        // set a policy. Responses with their own policy, such as IdentityServer's frameable
        // check-session endpoint, are left untouched.
        _ = app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                if (!headers.ContainsKey("Content-Security-Policy"))
                {
                    headers.Append("Content-Security-Policy",
                        "default-src 'self'; script-src 'self' 'unsafe-inline' 'unsafe-eval'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; frame-src 'none'; frame-ancestors 'none';");
                    if (!headers.ContainsKey("X-Frame-Options"))
                    {
                        headers.Append("X-Frame-Options", "DENY");
                    }
                }

                return Task.CompletedTask;
            });
            await next();
        });

        _ = app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = ctx =>
            {
                ctx.Context.Response.Headers.Append("Access-Control-Allow-Origin", "*");
            },
            ServeUnknownFileTypes = false,
            ContentTypeProvider = new FileExtensionContentTypeProvider
            {
                Mappings =
                {
                    [".woff2"] = "font/woff2",
                    [".woff"] = "font/woff"
                }
            }
        });

        _ = app.UseRouting();
        _ = app.UseIdentityServer();

        _ = app.UseAuthentication();
        _ = app.UseAuthorization();

        // Passkey registration requires a fresh OTP sign-in, same as the Enroll page.
        _ = app.UseFreshOtpForPasskeyRegistration();
        _ = app.MapUserManagement();

        _ = app.MapRazorPages()
            .RequireAuthorization();

        return app;
    }
}
