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
- [ ] Add package references and server configuration on the feature branch only.
- [ ] Add the authorization/consent flow and exact redirect validation.
- [ ] Add a reviewed EF Core migration for OpenIddict persistence; do not run it against production.
- [ ] Add tests for unauthenticated access, invalid redirect URI, missing/insufficient scopes, revoked membership, inactive tenant, and token expiry.
- [ ] Configure the GPT Action only after its callback URL is generated; register that exact callback URL in the server configuration.
- [ ] Keep invoice write routes disabled until durable idempotency, audit, and explicit confirmation are implemented.
- [ ] Do not merge to main or deploy without a separate release review and production backup/restore check.

## Why code changes are not bundled yet

OpenIddict registration alone would not create a safe OAuth integration. The project needs the consent/authorization handler, exact client redirect registration, durable OpenIddict persistence and migration, token validation, and tenant-membership revalidation as one coherent slice. Adding only package references or placeholder token endpoints would leave an insecure or nonfunctional integration.

## Current status

This document records the verified package choice and implementation gates only. It does not mean OAuth is implemented or the API is connected to ChatGPT. No production data, schema, or deployment is changed by this decision.
