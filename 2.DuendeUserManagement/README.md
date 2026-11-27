# Duende IdentityServer

This is a Duende IdentityServer host: a working OpenID Connect and OAuth 2.0 provider with an
admin UI and a real, if minimal, sign-in experience. It's meant to be a starting point you build
on, not a demo you throw away.

## Running it

```bash
cd <your-project-directory>
dotnet run
```

By default the app listens on `https://localhost:5001` (see `Properties/launchSettings.json`).
On first launch it creates and seeds its local database automatically. Watch the console for
`Seeding database...` / `Done seeding database.`.

If your browser complains about the certificate, trust the local ASP.NET Core development
certificate once per machine:

```bash
dotnet dev-certs https --trust
```

## Signing in

How you sign in depends on which identity store your app is using (`--identity-store`). The
registrations are in `Extensions/HostingExtensions.cs`.

**If your app uses the `in-memory` identity store**: sign in at `/Account/Login` with one of the
built-in test users.

| User  | Password |
|-------|----------|
| admin | admin    |
| alice | alice    |
| bob   | bob      |

These users are defined in code (`Pages/TestUsers.cs`) and reset every time the app restarts.
There's no signup and no persistence. `admin` already carries the `admin` role, so you can reach
the admin UI immediately.

**If your app uses the `aspnet-identity` identity store**: sign in at `/Account/IdentityLogin` with a
username and password. The seed data creates three demo users, `alice`, `bob` and `admin`, all with password
`Pass123$` and their email addresses pre-confirmed. `admin` is in the `admin` role, so you can reach
the admin UI immediately. Accounts are real and persisted in
`AspNetIdentity.db`.

**If your app uses the `user-management` identity store**: sign-in is passwordless by default. Go to
`/Account/Otp/Login` and enter an email address. It doesn't matter whether that address already
has an account: the response looks the same either way, so the page can't be used to enumerate who
has signed up.

By default, the one-time code is written to the console, not emailed. Look at the terminal
running `dotnet run` for a line like `OTP for you@example.com: 12345678 (expires in 5 min).
Configure Smtp to deliver by email.`. A warning appears at startup, and a banner on the sign-in
page tells visitors that codes are shown in the console rather than emailed. Configure a real
dispatcher before going live: set the `Smtp` configuration section (see
[Before you ship](#before-you-ship)), or register a custom `IOtpDispatcher` for whatever email or
SMS provider you use.

Enter the code, and if that's the first time the address has signed in, you're signed up (self-signup
happens automatically on first successful verification) and land on a passkey enrollment page.
Enrollment is skippable: add a passkey right there, or click "Skip for now" and move on. Either way
you're signed in. If you enrolled a passkey, next time you can use "Sign in with a passkey" and
skip the one-time code entirely.

External providers (Google, Microsoft Entra ID, and similar) aren't wired up for this identity
store: `Pages/ExternalLogin` is excluded, since Duende UserManagement doesn't yet have a built-in
external-provider lookup/provisioning path. To add one, register the provider's handler in
`Extensions/HostingExtensions.cs` (`AddAuthentication().AddOpenIdConnect(...)` or similar), bring
back `Pages/ExternalLogin` (see `Pages/ExternalLogin/Callback.InMemory.cs` for the shape of a
per-store implementation), and add a lookup/provisioning path against your UserManagement store.

If your app also has `Pages/Account/Password`, password login is available alongside OTP and
passkeys, at `/Account/Password/Login`. It comes with complexity requirements, password history,
and throttling on repeated failed attempts. Existing users can set or change a password at
`/Account/Password/Set` and `/Account/Password/Change` (both require a recently-authenticated
session).

## Making a user an admin

Nobody can reach the admin pages (Clients, Scopes, the dashboard) until someone has the `admin` role. `AdminBootstrap.cs` is a small, opt-in,
config-driven example that grants that role safely, without opening a backdoor.

It does nothing by default. A freshly generated app has no `AdminBootstrap:Email` configured, so
this bootstrap runs on every startup, sees nothing configured, logs a debug line, and exits.

To turn it on, set the email address of the person you want to promote, for example in
`appsettings.json`:

```json
{
  "AdminBootstrap": {
    "Email": "you@example.com"
  }
}
```

An environment variable such as `AdminBootstrap__Email` or a user secret works just as well.

The sequence that makes this safe:

1. The person signs up through the app's own login flow and verifies their email the normal way
   (entering a one-time code, confirming their email through your identity store's flow, or being
   one of the seeded demo users).
2. You set `AdminBootstrap:Email` to that same address.
3. You restart the app. On startup, the bootstrap looks for a user with that email who is already
   verified in your own store. It never creates the user and never marks an email verified itself.
   If no such user exists yet, it logs that it's waiting and does nothing else. If the user exists
   and is verified, it grants the `admin` role. This is additive (it never touches any other role
   or claim) and idempotent (running it again is a harmless no-op once the role is granted).
4. The person signs in again. The new role only takes effect on that next sign-in: promoting the
   stored user doesn't change any session they're already in, since their existing cookie or token
   was issued before the role existed.

This never reads the configured email from a request, query string, or form post, only from your
app's own configuration. It never trusts an email asserted by an external identity provider. And
self-signup itself never grants `admin`; this bootstrap is the only place the role is handed out.

If your app uses the in-memory identity store, this bootstrap has nothing to do: the built-in
`admin` test user already carries the `admin` role.

## Configuration and operational data

IdentityServer's own configuration data (clients, API scopes, identity scopes) and operational
data (grants and sessions) live in one of two ways,
depending on the data store you chose (`--store`). The registrations are in
`Extensions/HostingExtensions.cs`.

**If your app uses the `ef-core` store**: data lives in Entity Framework Core over
SQLite, using Duende's own
[EF Core store](https://docs.duendesoftware.com/identityserver/data/ef). The admin CRUD pages
talk to `ConfigurationDbContext` directly through small repository classes in `Pages/Admin/`. If
you change the EF Core models and need new migrations, use the standard `dotnet ef migrations add`
workflow against `ConfigurationDbContext` and `PersistedGrantDbContext`; the existing migrations
under `Migrations/` are applied automatically on startup.

**If your app uses the `duende` store**: data lives in Duende.Storage over SQLite,
using the same admin services (`IClientAdmin`, `IApiScopeAdmin`, and `IIdentityResourceAdmin`) that the product itself provides. Only this store gives
you optimistic concurrency: a "someone else changed this, please refresh" error instead of
a silent overwrite, on every edit. With `--store ef-core`, admin edits are last write wins.

On every startup, the app creates the database if it doesn't exist, applies any pending schema
migrations, and seeds initial data if it's missing. None of this is destructive: restarting an
already-seeded app just confirms everything is up to date.

Depending on which files exist in your project, some or all of these SQLite databases apply:

| File                | Holds                                                          |
|---------------------|-----------------------------------------------------------------|
| `IdentityServer.db` | Configuration/operational data, and (for the Duende store combined with the UserManagement identity store) UserManagement data too. |
| `UserManagement.db` | UserManagement data, when combined with the EF Core configuration store. |
| `AspNetIdentity.db` | ASP.NET Core Identity accounts, if your app uses that identity store. |

Connection strings for these live in `appsettings.json` under `ConnectionStrings`.

To start over with a clean database, stop the app and delete the `.db` files (along with any
`-shm` and `-wal` side files SQLite leaves next to them). The next `dotnet run` recreates and
reseeds everything from scratch. These files are already in `.gitignore`.

```bash
# macOS/Linux
rm -f *.db *.db-shm *.db-wal
```

```powershell
# Windows
Remove-Item *.db, *.db-shm, *.db-wal -ErrorAction SilentlyContinue
```

Both stores use SQLite here because it's zero-setup for local development and fine for small
production deployments too. If you outgrow it, the EF Core store can be pointed at SQL Server,
PostgreSQL, or MySQL with the usual EF Core provider swap; the Duende store supports other
Duende.Storage-backed providers as they become available.

## SAML

This host is also a SAML 2.0 identity provider, in addition to OpenID Connect. Keep the two
roles straight: this template is the identity provider (IdP), the thing that authenticates
users and issues assertions. A SAML service provider (SP) is a separate application, typically someone else's, that trusts this IdP and
consumes its assertions. Nothing here ships or seeds a sample SP; you register one through the
admin UI once you have one to test against.

The IdP's metadata is published at `/Saml2`. New service providers default to the `openid` and `profile` scopes.
The app expects to run at the host root; links assume no path base such as `/idp`.

Register a service provider at `/Admin/SamlServiceProviders` (you'll need the `admin` role; see
above). Add one by hand (entity ID, ACS/SLO endpoints, signing certificate, allowed scopes, claim
mappings), or import one from its own metadata document, pasted as XML or uploaded as a file, at
`/Admin/SamlServiceProviders/Import`. The importer parses metadata securely (no external entity
resolution, no DTD processing) and prefills the registration form; you still confirm the
certificate and endpoints before saving.

By default, this IdP requires SAML `AuthnRequest`s to be signed (`WantAuthnRequestsSigned = true`),
which is the right posture for anything beyond a quick local test. If you're standing up a local
SP just to smoke-test the SSO flow, either give it a real signing certificate and configure it to
sign its `AuthnRequest`s, or, only for that one registered SP, set
`RequireSignedAuthnRequests = false` when you register or edit it. SAML logout requests (SLO) are
always required to be signed; there's no opt-out for logout.

## Admin UI

Once you're signed in as an admin, here's what's available:

- **`/Admin`**: a dashboard with counts of clients, API scopes, and identity scopes, plus a card
  showing which configuration store you're running and its schema version.
- **`/Admin/Clients`**, **`/Admin/ApiScopes`**, **`/Admin/IdentityScopes`**: full CRUD for
  IdentityServer's own configuration data.
- **`/Admin/SamlServiceProviders`**: register, edit, and remove SAML
  relying parties, plus the metadata import wizard.
- **`/Portal`**: a client portal listing any registered clients that have a
  third-party-initiated login URI configured, useful as a jumping-off point for testing those
  flows.

All of these pages are gated by the `admin` role (`Config.Policies.Admin`, which checks for a
`role` claim equal to `admin`); visiting them without that role redirects you to sign in or to an
access-denied page.

## Licensing

Duende IdentityServer is a licensed product. You can run it for free in development, testing, and
personal projects; production use requires a license. See our
[pricing page](https://duendesoftware.com/pricing) for current plans and how to get a license.

SAML works without a license for development and evaluation; the app logs license warnings.
Production use requires a Duende license that includes the SAML 2.0 Identity Provider feature.

If you have a license without SAML, the app fails at startup. Comment out the `AddSaml()` call in
`Extensions/HostingExtensions.Saml.cs` to run without the SAML endpoints, or re-create the app with
`--saml false`.

## Before you ship

A few things here are deliberate development conveniences and need a real decision from you
before you deploy. For the full picture (reverse proxies, data protection, health checks, rate
limiting, CORS, distributed caching), see the
[deployment documentation](https://docs.duendesoftware.com/identityserver/deployment).

- **Reverse proxies and load balancers.** The template calls `UseForwardedHeaders()` early in the
  pipeline so it can pick up `X-Forwarded-For`/`X-Forwarded-Proto`/`X-Forwarded-Host` from a proxy in front of it,
  which is what makes the discovery document publish the right HTTPS issuer, secure cookies work,
  and (with passkeys) origin validation succeed behind a proxy. The default
  `KnownProxies`/`KnownNetworks` only trust localhost: safe for local development, but it does
  nothing for a production proxy on a different host. Add its IP or subnet to
  `KnownProxies`/`KnownNetworks` in `ConfigureServices` (see the comment there) before you deploy
  behind one. Never clear `KnownProxies`/`KnownNetworks` entirely; that lets any client spoof its
  own scheme and host.
  Also set `AllowedHosts` in `appsettings.json` to your public host name, since forwarded hosts are
  only as trustworthy as that list.
- **OTP delivery**, if your app uses UserManagement. By default, one-time codes are written to the
  console, and a startup warning plus a banner on the sign-in page make that visible. Many hosts
  (containers, App Service, systemd) collect standard output into a central log, so anyone with
  access to that log could read a code sent this way. Configure real delivery before going live by
  adding a `Smtp` section to `appsettings.json` (or the matching environment variables):

  ```json
  {
    "Smtp": {
      "Host": "smtp.example.com",
      "Port": 587,
      "EnableSsl": true,
      "FromEmail": "no-reply@example.com",
      "FromName": "Example App"
    }
  }
  ```

  Or as environment variables: `Smtp__Host`, `Smtp__Port`, `Smtp__EnableSsl`, `Smtp__FromEmail`,
  `Smtp__FromName`. `Port` defaults to 1025 if not set (valid range 1-65535). Once `Smtp:Host` is
  set, the app switches from the console dispatcher to `UseSmtpOtpDispatcher` and validates the
  whole `Smtp` section at startup: `Host`, `FromEmail` (a valid email address), and `FromName` are
  all required, and the app fails to start with one message listing every missing or invalid key
  if any of them are wrong. `UseSmtpOtpDispatcher` has no built-in support for an authenticated
  SMTP server; for that, or for SMS or another channel entirely, register your own dispatcher in
  `Extensions/HostingExtensions.cs`:

  ```csharp
  configure.UseOtpDispatcher<MySmsOtpDispatcher>();
  ```

  where `MySmsOtpDispatcher` implements `IOtpDispatcher` against your provider's API.
- **Test users**, if your app uses the in-memory identity store. The three fixed users
  (`admin`/`alice`/`bob`) are for exploring the app locally, never for production. If you need
  real, persisted accounts, you'll want a different identity store.
- **Seeded demo users**, if your app uses the ASP.NET Core Identity store. `alice`, `bob` and `admin` are
  created automatically on startup in the Development environment only (`SeedData.AspNetIdentity.cs`),
  with password `Pass123$`, so you can sign in right away. Other environments get the database schema
  but no demo users.
- **Data protection keys.** The template calls `.AddDataProtection().SetApplicationName(...)` and
  `.PersistKeysToFileSystem(...)`, pointing at a `DataProtection-Keys` folder under the project's
  own content root. That's enough for keys to survive a restart on a single-instance local run,
  but not enough for production: a load-balanced or multi-instance deployment needs the keys in
  durable, shared storage (a network file share, a database, Azure Blob Storage, Redis, and so on)
  plus a `.ProtectKeysWith(...)` call to encrypt them at rest instead of storing plain XML. See
  [the data protection docs](https://docs.duendesoftware.com/general/data-protection) for options.
- **Local SAML SP testing shortcuts.** Turning off
  `RequireSignedAuthnRequests` for a single SP registration is fine for smoke-testing a local SP;
  it's not something you want left on for a real relying party.
- **Administrator access.** `AdminBootstrap:Email` is how you get your first admin. It's meant to
  stay configured, but make sure the email you set really is the person who should have standing
  admin access to your production instance.
- **HTTPS and the dev certificate.** The default `https://localhost:5001` binding relies on the
  ASP.NET Core development certificate. Production needs a real TLS certificate; if you're behind
  a reverse proxy, make sure its address is in `KnownProxies`/`KnownNetworks` as described above so
  forwarded-headers middleware trusts it.

## Troubleshooting

**I didn't get an email with my one-time code.** By default, OTP codes are never actually emailed;
they're written to the console where `dotnet run` is running, alongside a startup warning. Add a
`Smtp` section to your configuration to deliver codes by email (see
[Before you ship](#before-you-ship)).

**I can't reach `/Admin` (or it redirects me away).** You need the `admin` role. See
[Making a user an admin](#making-a-user-an-admin). Remember that promoting a user only takes
effect the next time they sign in, not on their current session.

**My local SAML service provider can't complete sign-in.** This IdP requires signed
`AuthnRequest`s by default. Either configure your SP to sign its requests with a real certificate,
or set `RequireSignedAuthnRequests = false` for that one SP registration while you're testing
locally (see [SAML](#saml)).


**Port 5001 is already in use.** Something else is bound to it. Stop that process, or change the
port in `Properties/launchSettings.json`.

**The browser complains about the certificate.** Trust the local ASP.NET Core development
certificate once per machine: `dotnet dev-certs https --trust`.

## Documentation

To read more about Duende IdentityServer, visit our
[official documentation](https://docs.duendesoftware.com). There, you can learn about security
topics and how to implement them in your ASP.NET Core solutions.

You can also get a jump start with our
[Quickstart series](https://docs.duendesoftware.com/identityserver/quickstarts/0-overview/), where
you'll learn the ins and outs of implementing your own identity provider.

## CSS style assets

The user interface is styled with [Bootstrap 5](https://getbootstrap.com/). We include the source
Sass files, but this template doesn't provide a build tool to recompile them. To customize the
styles, recompile the Sass files using your preferred tool, such as your IDE's built-in features or
a command-line tool like [Vite](https://vitejs.dev/), [Webpack](https://webpack.js.org/), or
[Gulp](https://gulpjs.com/).

## License

MIT License

Copyright (c) 2025 Duende Software

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
