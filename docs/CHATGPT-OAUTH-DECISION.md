# OAuth Server Decision for ChatGPT Accounting

## Decision

Use OpenIddict as the OAuth 2.0 authorization-server foundation for the existing ASP.NET Core Identity application, subject to package/version verification and an isolated migration review. The first integration target is GPT Actions OAuth. MCP authorization is a separate future option and must not be assumed compatible with the same configuration without validating its protocol requirements.

OpenIddict documents support for ASP.NET Core 10 and supports custom authorization handlers while leaving end-user authentication to the host application. GPT Actions OAuth requires a client ID/secret, authorization URL, token URL, scopes, and a callback URL supplied by the GPT editor. Sources:
- https://documentation.openiddict.com/integrations/aspnet-core
- https://documentation.openiddict.com/guides/getting-started/creating-your-own-server-instance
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

- [ ] Verify current OpenIddict stable package versions and .NET 10 compatibility at implementation time.
- [ ] Add package references and server configuration on the feature branch only.
- [ ] Add the authorization/consent flow and exact redirect validation.
- [ ] Add a reviewed EF Core migration for OpenIddict persistence; do not run it against production.
- [ ] Add tests for unauthenticated access, invalid redirect URI, missing/insufficient scopes, revoked membership, inactive tenant, and token expiry.
- [ ] Configure the GPT Action only after its callback URL is generated; register that exact callback URL in the server configuration.
- [ ] Keep invoice write routes disabled until durable idempotency, audit, and explicit confirmation are implemented.
- [ ] Do not merge to main or deploy without a separate release review and production backup/restore check.

## Current status

This document records the implementation decision only. It does not mean OAuth is implemented or the API is connected to ChatGPT. No production data, schema, or deployment is changed by this decision.
