# Identity

An OpenID Connect provider (ASP.NET Core, ASP.NET Core Identity, OpenIddict) with a Vue single-page
app for signing in, account and security settings, and administration of users, roles and
applications.

- `Identity.App`: the backend and OIDC server. In Development it proxies the SPA from the Vite dev
  server (`http://localhost:5173`); in production it serves the built SPA from `wwwroot` (the
  Dockerfile copies `Identity.Client/dist` there).
- `Identity.Client`: the SPA (Vue 3, Vite+).
- `Translations`: every user-facing text, for the SPA and the backend (see [Translations](#translations)).
- `readme/docker`: an example `docker-compose.yml` and production `appsettings.json`.

- `Identity.AppHost`: the Aspire app host for local development (see below).
- `Identity.ServiceDefaults`: shared Aspire defaults (OpenTelemetry, health checks, service
  discovery, HttpClient resilience), referenced by `Identity.App`.

Running `Identity.App` in Development regenerates the API clients
(`Identity.Client/src/resources/api-clients/identity-api-client.ts` and `.export/IdentityApiClient.cs`).

## Local development with Aspire

Run `npm install` in `Identity.Client` once; the app host starts the Vite dev server but doesn't
install packages. Then, from the repo root:

```
dotnet run --project Identity.AppHost
```

or `aspire run` with the Aspire CLI. No Docker is needed. The console prints the link to the Aspire
dashboard, which shows the resources (`identity`, the API, and `client`, the Vite dev server), their
console output, structured logs, traces and metrics, and links to the app
(`https://localhost:7038`) and Swagger (`https://localhost:7038/swagger`). The API runs with its
`https` launch profile on its usual ports, so the OIDC issuer and the baseUrl of the generated
client stay `https://localhost:7038`. In Development, `/health` and `/alive` report its health.

The old way still works: run `Identity.App` (e.g. `dotnet run --project Identity.App
--launch-profile https`) and `npm run dev` in `Identity.Client`. Without the app host no telemetry
is exported and the development secrets below aren't passed.

### Development secrets

`appsettings.Development.json` holds no secrets. The app host passes them to the API from Aspire
parameters, which it reads from its own user secrets (the dashboard asks for missing ones):

```
cd Identity.AppHost
dotnet user-secrets set "Parameters:backend-client-secret" "<secret of the backend-application client>"
dotnet user-secrets set "Parameters:test-user-password" "<password of Test@example.com>"
```

| Parameter | Passed to the API as |
| --- | --- |
| `backend-client-secret` | `OpenIddict:ApplicationConfigs:1:ClientSecret` |
| `test-user-password` | `OpenIddict:Users:0:Password` |

When you run `Identity.App` without the app host, set those same configuration keys as user
secrets of `Identity.App` (`dotnet user-secrets set "OpenIddict:Users:0:Password" "..."` in
`Identity.App`). Without them the seeding still runs:

- `backend-application` is skipped with a warning (an existing registration is left as it is);
- a Test user that doesn't exist yet gets a generated password, written to
  `Identity.App/initial-password-Test@example.com.txt`; an existing Test user keeps its password.

## Email

Mails (invites, password reset links, email confirmation, account created and password reset
notices) are sent over SMTP with MailKit. The templates are in `Identity.App/Email/EmailTemplates`; their
texts are in `Translations/server/{language}/mail.json` and are sent in the user's language (the
`Language` of the user, else the request's `Accept-Language`, else `nl-BE`).

| Setting | Default | Meaning |
| --- | --- | --- |
| `Email:Smtp:Host` | none | SMTP server. Without it, no mail is sent (see below). |
| `Email:Smtp:Port` | `587` | SMTP port. |
| `Email:Smtp:Username` | none | Login; no authentication when empty. |
| `Email:Smtp:Password` | none | Password for the login. |
| `Email:Smtp:Security` | `Auto` | MailKit `SecureSocketOptions`: `Auto`, `None`, `SslOnConnect`, `StartTls` or `StartTlsWhenAvailable`. |
| `Email:From` | `Email:Smtp:Username`, else `no-reply@localhost` | Sender address. |
| `Email:FromName` | `Identity` | Sender name, also used as the product name in the mail texts. |
| `Email:InviteLifetimeDays` | `7` | How long an invite link stays valid. Reset and confirmation links last one day. |
| `Hosting:PublicUrl` | `OpenIddict:Issuer` | Public base address of the app, used for the links in mails. |

The link base is `Hosting:PublicUrl`, falling back to `OpenIddict:Issuer`. Only in Development does
it fall back further to the request's own host; in other environments sending a link fails when
neither is set, because the `Host` header is client-controlled.

**No SMTP host: mails go to the log.** When `Email:Smtp:Host` is empty, every mail is written to the
log as a warning, including its link. Those links carry live tokens (anyone who reads the log can
reset the password or accept the invite), so this is for development only. Always configure SMTP in
production.

## Account endpoints (anonymous)

These are under `/api`, allow anonymous calls and share the login rate limiter. Every outcome is
written to the security audit log. They back the SPA pages `/forgot-password`, `/reset-password`,
`/accept-invite` and `/confirm-email`, which are the targets of the mailed links.

| Route | Body | Behaviour |
| --- | --- | --- |
| `POST /api/forgot-password` | `{ email }` | Mails a password reset link. Always returns 200, also for unknown or deactivated users, so it can't be used to find out which addresses have an account. |
| `POST /api/reset-password` | `{ userId, code, newPassword }` | Sets the password from a reset link. Also confirms the email address and ends a lockout. |
| `POST /api/accept-invite` | `{ userId, code, newPassword }` | Sets the password from an invite link, confirms the email address and mails an "account created" notice. The link stops working once used. |
| `POST /api/confirm-email` | `{ userId, code }` | Confirms the email address. |

Errors are `400 { errors: [...] }` with the codes `invalid-link` (unknown user, deactivated user,
bad or expired token), `password-too-weak` or `failed`. Deactivated users can't use any link.

## External API permissions

The External API (`/api/External/...`) is for machine-to-machine clients using the client
credentials flow. Only tokens whose subject is the client itself are accepted; a user's token with
the same scopes is rejected. Each route needs one permission scope, or `admin`, which is the
superset of all of them.

| Scope | Grants |
| --- | --- |
| `admin` | Everything below, plus changing sensitive roles. |
| `identity:users.read` | `GET users`, `POST users/search`, `GET users/{id}`, `GET users/email/{email}`, `GET users/{userId}/roles` |
| `identity:users.create` | `POST users` |
| `identity:users.update` | `POST users/{userId}`, `POST users/email/{email}` |
| `identity:users.password` | `POST users/{userId}/password`, `POST users/email/{email}/password` |
| `identity:users.invite` | `POST users/{userId}/invite` |
| `identity:roles.assign` | `POST users/{userId}/roles/{roleName}`, `DELETE users/{userId}/roles/{roleName}` |
| `identity:users.deactivate` | `POST users/{userId}/deactivate`, `POST users/{userId}/reactivate`, `GET users/{userId}/scope-blocks` |

Assigning or removing the `Admin` role, or a role that requires 2FA, needs the `admin` scope;
`identity:roles.assign` alone gets 403.

Permissions are given to an application in the admin UI (Applications, "API permissions"), and only
to confidential clients. The scopes are seeded at startup.

## Deactivation

**Global (admins).** In the admin UI or through `POST /api/Admin/users/{userId}/deactivate` and
`.../reactivate` (and `users/bulk/deactivate|reactivate`), an admin deactivates a user everywhere:

- password and passkey sign-in are refused, and so are the account links;
- the security stamp changes, so existing sessions end;
- all of the user's tokens and authorizations are revoked, so refresh tokens stop working.

Admins can't deactivate their own account.

**Scope blocks (M2M clients).** A client with `identity:users.deactivate` can't deactivate a user
globally. Instead it blocks the user for scopes the client itself holds:

- `POST /api/External/users/{userId}/deactivate` with `{ "scopes": [...] }` blocks the user for
  those scopes. Without `scopes`, it blocks all of the client's own scopes that can be blocked (not
  the standard OIDC scopes and not the API permission scopes). A scope the client doesn't hold
  returns 403.
- `POST /api/External/users/{userId}/reactivate` removes blocks, again only for the client's own
  scopes.
- `GET /api/External/users/{userId}/scope-blocks` lists the blocks for the client's scopes.

A blocked user is refused at authorize and at the token endpoint (refresh) when any requested
scope is blocked; other applications keep working. Admins see and remove scope blocks in the user
dialog (`GET`/`DELETE /api/Admin/users/{userId}/scope-blocks[/{scope}]`). Everything is
audit-logged.

## Refused sign-in to an application

When `/connect/authorize` refuses a signed-in user, the browser goes to the SPA page
`/access-denied?reason=<code>&app=<client id>&returnUrl=<the authorize request>` instead of a bare
OIDC error. The reason codes are stable (`EndPoints/OpenIdConnect/AccessDeniedReasons.cs`):

| Reason | When |
| --- | --- |
| `missing-role` | The user has none of the application's required roles (which ones is not revealed). |
| `deactivated` | The account is deactivated; the session is ended. |
| `scope-blocked` | The user is blocked for a requested scope. |
| `locked-out` | The account is locked out. |
| `unknown-client` | The `client_id` is not registered (no `returnUrl`). |
| `invalid-client` | The application may not use this flow (`unauthorized_client`, no `returnUrl`). |

Users who still have to set up 2FA keep going to the security page instead. With `prompt=none`
the client gets the standard `access_denied` error, and the token endpoint (code redemption and
refresh) keeps returning standard OIDC errors. The page shows the application's name from the
anonymous `GET /api/application-info/{clientId}` (display name and a "back to the application"
address: the first post-logout URI, else the origin of the first redirect URI), and offers to sign
in with another account, which returns to the authorize request.

At sign-in, a deactivated account gets `403 { errors: ["deactivated"] }` instead of 401, but only
once the password or passkey is verified (a wrong password still counts towards lockout). A passkey
sign-in of a locked out account gets `403 { errors: ["locked-out"] }`; a password sign-in of a
locked out account stays a plain 401, because checking the password during the lockout would let
it be guessed.

## Two-factor authentication per role

A user must use 2FA (an authenticator app or a passkey) when any of these holds:

- `OpenIddict:EnforceTwoFactor` is `true` (everyone);
- the user has a role listed in `OpenIddict:EnforceTwoFactorRoles`;
- the user has a role with the role claim `identity:require_2fa` = `true`. This is the toggle on the
  Roles admin page (`PUT /api/Admin/roles/{name}/two-factor`).

Roles in `EnforceTwoFactorRoles` always require 2FA; the toggle can't turn it off for them. A user
who still has to set up 2FA can only reach the security page until it is done.

## Translations

```
Translations/
  nl-BE/{namespace}.json        SPA texts, bundled by Identity.Client/vite/translations.ts
  fr-BE/{namespace}.json
  en-US/{namespace}.json
  server/
    nl-BE/{namespace}.json      backend texts (messages, mail), embedded in Identity.App
    fr-BE/{namespace}.json
    en-US/{namespace}.json
```

- The folders are the languages; `nl-BE` is the default. Every namespace exists in every language
  with the same keys.
- One namespace per feature (`login`, `security`, `admin-users`, ...); shared words go in
  `common.json`. Client and server namespaces never share a name.
- Files are flat `{ "key": "text" }` objects with lowercase, dot-separated keys. The SPA interpolates
  `{{name}}`; the backend uses .NET format `{0}`.
- The SPA sends its language as `Accept-Language`; API error messages and mails use it (mails prefer
  the user's saved language).

In `Identity.Client`:

- `npm run i18n` sorts and formats every file, then validates them.
- `npm run i18n:check` fails when a file is not formatted or breaks a rule. Run it before committing.

The full rules are in [.github/skills/i18n/SKILL.md](.github/skills/i18n/SKILL.md).
