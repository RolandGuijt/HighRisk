using Api.Authorization;
using ClientStepUp.Web.Authorization;
using Duende.IdentityModel;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = "cookie";
        options.DefaultChallengeScheme = "oidc";
    })
    .AddCookie("cookie")
    .AddOpenIdConnect("oidc", opt =>
    {
        opt.Authority = "https://localhost:7246";
        opt.ClientId = "step-up";
        opt.ClientSecret = "secret";
        opt.ResponseType = "code";
        opt.Scope.Add("scope1");
        
        opt.ClaimActions.Remove("acr");
        
        opt.SaveTokens = true;
        opt.GetClaimsFromUserInfoEndpoint = true;
        opt.MapInboundClaims = false;
        opt.TokenValidationParameters.NameClaimType = "name";
        opt.TokenValidationParameters.RoleClaimType = "role";

        opt.Events.OnRedirectToIdentityProvider = ctx =>
        {
            if (ctx.Properties.Items.TryGetValue("acr_values", out var acrValues))
            {
                ctx.ProtocolMessage.AcrValues = acrValues;
            }

            if (ctx.Properties.Items.TryGetValue("max_age", out var maxAge))
            {
                ctx.ProtocolMessage.MaxAge = maxAge;
            }

            return Task.CompletedTask;
        };

        opt.Events.OnRemoteFailure = ctx =>
        {
            if (ctx.Failure?.Data.Contains("error") ?? false)
            {
                var error = ctx.Failure.Data["error"] as string;
                switch (error)
                {
                    case OidcConstants.AuthorizeErrors.UnmetAuthenticationRequirements:
                        ctx.HandleResponse();
                        ctx.Response.Redirect("/MfaDeclined");
                        break;
                }
            }

            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization(opt =>
{
    opt.AddPolicy("MaxAgeOneMinute", p =>
    {
        p.RequireAuthenticatedUser();
        p.AddRequirements(new MaxAgeRequirement(TimeSpan.FromMinutes(1)));
    });
    opt.AddPolicy("MfaRequired", p =>
    {
        p.RequireAuthenticatedUser();
        p.RequireClaim("amr", "mfa");
    });
    opt.AddPolicy("RecentMfa", p =>
    {
        p.RequireAuthenticatedUser();
        p.RequireClaim("amr", "mfa");
        p.AddRequirements(new MaxAgeRequirement(TimeSpan.FromSeconds(30)));
    });
});

builder.Services.AddSingleton<IAuthorizationHandler, MaxAgeHandler>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, StepUpAuthorizationMiddlewareResultHandler>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();

app.Run();