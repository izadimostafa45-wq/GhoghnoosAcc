# OAuth Server Decision for ChatGPT Accounting

## Decision

Use OpenIddict 7.10.1 (stable as verified on 2026-12-09) as the OAuth 2.0 authorization-server foundation for the existing ASP.NET Core Identity application. Do not select the 8.0 preview line for this integration. The first target is GPT Actions OAuth; MCP authorization is a separate future option and must not be assumed compatible without validating its protocol requirements.

The current project targets .NET 10 and uses ASP.NET Core Identity with EF Core/Npgsql 10. OpenIddict's ASP.NET Core documentation lists .NET 10 as supported. Sources:
- https://documentation.openiddict.com/integrations/aspnet-core
- https://documentation.openiddict.com/guides/getting-started/creating-your-own-server-instance
- https://www.nuget.org/packages/OpenIddict.AspNetCore/
- https://www.nuget.org/packages/OpenIddict.EntityFrameworkCore/
- https://help.openai.com/en/articles/9442513-configuring-actions-in-gpts

## Required design

1. Keep the existing ASP.NET Identity login as the user authentication mechanism. The authorization endpoint must require an authenticated user and show a consent screen describing the requested accounting scopes.
2. Resolve company/tenant access from server-side membership records. Never accept a tenant ID, role, or user ID as authority from the model or an untrusted request body.
3. Use authorization-code flow and PKCE where supported by the selected GPT Actions OAuth client. Validate redirect URIs exactly; do not allow wildcard or arbitrary redirects.
4. Issue short-lived, audience-restricted access tokens with least-privilege scopes. Start with read-only scopes. Draft creation must require a distinct write scope; invoice posting/finalization must not be included in the initial release.
5. Persist OAuth grants/tokens using the reviewed EF Core store and migration. Do not use development signing/encryption certificates in production; production keys must be provisioned and rotated through deployment secrets/configuration.
6. Re-check the user's active membership and tenant status for every tool request. A token must not become a permanent authorization to a company after membership is revoked.
7. Do not add a shared tenant-wide API key, fake OAuth endpoints, or hard-coded client credentials.
8. Keep the OpenAPI contract marked proposed until all listed endpoints, scopes, error responses, and OAuth URLs are implemented and tested.

## Implementation gates

- [x] Verify OpenIddict stable package version and .NET 10 compatibility.
- [x] Add OpenIddict.AspNetCore and OpenIddict.EntityFrameworkCore package references and server configuration on the feature branch.
- [x] Add authorization-code flow with PKCE, a consent page, per-request company selection from active memberships, and exact HTTPS redirect URI allowlisting via configuration.
- [x] Add an EF Core migration for durable OpenIddict application, authorization, scope, session, and token persistence. It has not been applied to any database and still requires migration review before use.
- [ ] Add tests for unauthenticated access, invalid redirect URI, missing/insufficient scopes, revoked membership, inactive tenant, and token expiry (no new tests were added per instruction).
- [ ] Configure the GPT Action only after its callback URL is generated; register that exact callback URL in the server configuration.
- [ ] Keep invoice write routes disabled until durable idempotency, audit, and explicit confirmation are implemented.
- [ ] Do not merge to main or deploy without a separate release review and production backup/restore check.

## Configuration

Enable OAuth only after the migration and certificates have been reviewed. Supply settings through deployment secrets/environment variables, never source control:

- `ChatGptOAuth__Enabled=true`
- `ChatGptOAuth__Issuer=https://YOUR_PUBLIC_HOST/`
- `ChatGptOAuth__ClientId=...`
- `ChatGptOAuth__ClientSecret=...` (minimum 32 characters)
- `ChatGptOAuth__RedirectUris=EXACT_HTTPS_REDIRECT_URI` (semicolon-separated exact URIs only)
- Production: `ChatGptOAuth__SigningCertificate__Path`, `ChatGptOAuth__SigningCertificate__Password`, `ChatGptOAuth__EncryptionCertificate__Path`, and `ChatGptOAuth__EncryptionCertificate__Password`.

The OAuth client registration is created once. An existing client is deliberately not overwritten automatically; rotating its secret or changing callback URLs requires an explicit reviewed administration procedure. Production OAuth refuses to start without separate signing and encryption certificate paths. Development certificates are used only in Development.

The authorization and token endpoints are `/connect/authorize` and `/connect/token`. The API audience is `ghoghnoos-accounting-api`; scopes are `assistant.read`, `assistant.invoice_drafts.write`, and optional `offline_access`. Access tokens expire after ten minutes, authorization codes after five minutes, and refresh tokens after fourteen days. Refresh requests revalidate the active membership, tenant status, and role before issuing a replacement token; all assistant API requests also revalidate membership/company status.

## Current status

The OAuth server, consent page, client registration, token endpoint, bearer validation, scoped assistant API policies, and a feature-branch persistence migration are now present in code. The migration has not been applied, OAuth remains disabled unless explicitly configured, and no GPT Action has been configured against a live deployment. The GitHub Actions build for these changes is still being checked. No production data, schema, or deployment has been changed by this branch.
