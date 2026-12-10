# ChatGPT Voice-to-Accounting Integration

## Goal

Allow the authenticated owner or staff member to speak naturally to ChatGPT (for example, "Prepare a sales invoice for Steel Factory with 200 sheets at 500,000 tomans each") and have ChatGPT safely operate the correct GhoghnoosAcc tenant through a documented, authenticated API.

This is an integration project, not a second accounting system. GhoghnoosAcc remains the source of truth for parties, products, prices, tax rules, invoice numbering, validation, and persistence.

## Current status and important boundary

This branch now implements tenant-scoped lookup/read-back plus `POST /api/assistant/v1/invoice-drafts`, which creates draft invoices only. Draft writes require `TenantWrite`, an `Idempotency-Key`, a server-derived tenant and authenticated user, server-side party/item validation, and server-calculated totals. A durable `AssistantWriteOperations` table and migration provide per-user/per-tenant idempotency records. The OAuth authorization-code server, PKCE requirement, consent page, exact redirect allowlisting, client registration, and bearer-token validation are implemented on this branch. The integration remains disabled until deployment configuration, reviewed migrations, and production certificates are supplied. A ten-minute, single-use confirmation challenge and explicit confirmation endpoint are implemented. Confirmation records the user's acknowledgement but deliberately leaves the invoice in Draft; it does not post/finalize. The tenant- and user-scoped operation-status endpoint is implemented. Durable audit events now record successful draft creation, confirmation-token issuance, and user acknowledgement without storing prompts, voice transcripts, invoice lines, or tokens; metadata-only audit coverage includes rejected/failed assistant API requests when a valid authenticated tenant context is available.

No production data has been copied, reset, or changed. No deployment is authorized by this branch.

## User experience

1. User speaks to ChatGPT using ChatGPT Voice, if the selected ChatGPT client supports the required custom tool integration.
2. ChatGPT extracts the requested operation and calls read-only lookup tools to resolve the authorized company context, party, product, units, and current price/tax settings.
3. If any critical value is ambiguous, ChatGPT asks a short clarification instead of guessing.
4. ChatGPT requests creation of a **draft** invoice. The server independently validates all IDs, tenant ownership, prices, quantities, tax policy, totals, and permissions.
5. ChatGPT calls `GET /invoice-drafts/{draftId}` and reads back the complete persisted draft: invoice kind, customer/supplier, line descriptions, quantities, unit prices, discounts, tax, total, currency, and document date.
6. Only after a clear, separate user confirmation may the client call the confirmation-challenge endpoint and then the confirm endpoint. **Important limitation:** the current API cannot independently prove that the assistant actually read the draft aloud or that a human explicitly approved it; the client/tool workflow must enforce this and must be reviewed before write scope is enabled. A server-issued challenge token is not, by itself, proof of human intent.
7. ChatGPT reports success only after the API returns a persisted invoice identifier/number. If the result is uncertain because of a timeout, it must query operation status rather than retrying a write blindly.

## Security requirements

- Require HTTPS in every non-development environment.
- Use per-user OAuth authorization for the ChatGPT integration where supported. Do not put a shared, tenant-wide secret into a public GPT configuration. If a temporary API-key mode is introduced for development, keep it out of source control and make it tenant-scoped, revocable, rate-limited, and clearly non-production.
- Resolve the tenant from the authenticated server-side identity and membership. Never trust a `tenantId`, company name, user ID, or role supplied by the model as authorization.
- Reuse GhoghnoosAcc authorization policies and tenant-scoped query patterns; enforce tenant ownership again on every object identifier.
- Separate read-only tools from write tools. Never expose arbitrary SQL, generic HTTP fetch, arbitrary endpoint proxying, or unrestricted CRUD.
- Draft creation and confirmation must be separate calls. Confirmation requires a short-lived server-issued token bound to user, tenant, draft, and expiry. The token protects against token theft/replay but does not prove a human approved the operation; the client must enforce explicit confirmation and must not call challenge/confirm automatically.
- Use an idempotency key for every write request. Repeated requests with the same key and same payload must return the original result, not create duplicate invoices.
- Apply input validation, bounded numeric values, rate limiting, structured metadata-only audit events, correlation IDs, and safe error responses. The assistant API has a fixed-window limit of 60 requests per minute per authenticated user and active-tenant claim. Durable idempotency, confirmation-token hashes/expiry, and audit events are implemented in this branch; their migrations remain unapplied and require review before use.
- Do not let the model decide or silently change accounting policy. The assistant should use the catalog sale/purchase price by default; a different price is allowed only when the user explicitly states it and the exact price is read back before confirmation. The draft endpoint enforces the active tenant's catalog sale/purchase price for every line linked to a catalog item; unlinked manual lines remain user-entered and must be read back explicitly. Tax is taken from tenant settings and the party's official-invoice preference; request-line tax values are not authoritative.
- Never mark an invoice as posted/final solely because ChatGPT created a draft. Posting/finalization is a separate capability and should remain disabled in the initial integration unless a separate policy is reviewed.
- Never log voice transcripts or sensitive business fields by default. Audit actor, tenant, operation, object ID, timestamp, idempotency key, and outcome; redact secrets and unnecessary personal data.

## Proposed tool surface

These routes are implemented in the feature branch, but are not live. Do not configure a GPT Action against a production host until migration, OAuth certificates, exact callback registration, compatibility, and security review are complete.

### Read-only
- `GET /api/assistant/v1/context`: return the current user's authorized company and allowed capabilities.
- `GET /api/assistant/v1/parties?query=...`: search active parties within the current tenant.
- `GET /api/assistant/v1/products?query=...`: search active products/items within the current tenant, including permitted units and price lists.
- `GET /api/assistant/v1/invoice-settings`: return tenant invoice defaults and tax settings, without secrets.
- `GET /api/assistant/v1/operations/{operationId}`: retrieve the status/result of an earlier operation safely. The operation ID is returned by draft creation and idempotent replay.

### Writes
- `POST /api/assistant/v1/invoice-drafts`: validate and create a draft only; require `Idempotency-Key`; return the persisted invoice summary and operation ID. It does not issue the confirmation token.
- `POST /api/assistant/v1/invoice-drafts/{draftId}/confirmation-challenge`: issue a single-use ten-minute confirmation token only after the same user has fetched the complete draft within the previous ten minutes. The API still cannot prove the draft was read aloud or that a human approved; the client must enforce explicit approval.
- `POST /api/assistant/v1/invoice-drafts/{draftId}/confirm`: require the short-lived token, tenant/user binding, expiry check, and idempotency; record user acknowledgement only. This endpoint does not post/finalize an invoice.
- `GET /api/assistant/v1/invoice-drafts/{draftId}`: retrieve a draft for read-back before confirmation.

Do not expose delete operations in the initial voice integration.

## Implementation phases

### Phase 1 — Contract and integration boundary
- [x] Create a dedicated feature branch based on the current accounting feature branch.
- [x] Document the workflow, authorization rules, and acceptance criteria.
- [x] Draft a proposed OpenAPI contract clearly marked as not live.
- [x] Verify the actual invoice, stock-item, party, pricing, and tenant tax models on the selected branch before implementing read-only lookup handlers.
- [x] Confirm the current authentication/OAuth capabilities available to external ChatGPT tools and add an OAuth authorization-code server foundation.

### Phase 2 — Server implementation
- [x] Add a narrow assistant API mapping class for read-only lookup routes and explicit request DTOs for draft writes.
- [x] Add tenant-safe lookup endpoints for context, parties, products/services, invoice settings, and draft invoice read-back, protected by OAuth bearer scopes when the bridge is enabled.
- [x] Add draft creation with server-side totals, bounded numeric inputs, discount checks, and durable idempotency (migration is feature-branch only and has not been applied to any database).
- [x] Add ten-minute single-use confirmation challenges bound to user, tenant, and draft; explicit confirmation records acknowledgement only and does not post/finalize invoices.
- [x] Add metadata-only audit coverage for rejected/failed assistant API requests when an authenticated tenant context is available. The middleware excludes query strings, request bodies, prompts, transcripts, tokens, and business payloads; audit persistence failure does not mask the API response. Draft idempotency and confirmation state are persisted; assistant endpoints are rate-limited to 60 requests/minute per authenticated user and active-tenant claim.
- [ ] Run a focused security acceptance review for tenant isolation, OAuth callback/token handling, duplicate requests, stale/expired confirmation, invalid product/party IDs, quantity/price validation, and totals. No additional automated tests have been added under the current project instruction.

### Phase 3 — ChatGPT connection
- [ ] Generate and review the final OpenAPI document from the implemented endpoints; keep the current file marked proposed until a reviewed non-production deployment is available.
- [ ] Confirm the chosen ChatGPT client supports the configured OAuth authorization-code + PKCE flow and required tool capabilities; do not assume voice mode or the current account plan supports custom actions. Then configure per-user OAuth only after a reviewed migration, production certificates, HTTPS deployment, and exact callback URI registration.
- [ ] Add tool instructions that require clarification on ambiguity and require read-back plus confirmation before writes.
- [ ] Test voice and text commands with non-production test tenants.

### Phase 4 — Production readiness
- [ ] Review the production schema and application version; do not run automatic schema changes from startup.
- [ ] Verify backup and restore procedure before any production schema migration.
- [ ] Test cross-tenant access denial and audit trails.
- [ ] Publish only a reviewed .NET publish artifact through the controlled hosting workflow; do not pull raw source to the live site.
- [ ] Start with draft creation only and enable confirmation after explicit release approval.

## Acceptance criteria

- A spoken command can resolve a party/product using read-only APIs and ask clarifying questions where necessary.
- No write occurs from an ambiguous command.
- No invoice is created without a valid authenticated user and active tenant membership.
- Cross-tenant IDs cannot be used to read or mutate another company's data.
- Repeated requests cannot create duplicate invoices.
- Draft totals are computed by the server, not trusted from the model.
- The user sees the full draft and must explicitly confirm before confirmation occurs; this currently depends on client/tool instructions and must be verified before enabling write scope.
- The assistant reports success only from a persisted server response.
- Existing production records are preserved; the integration performs no bulk import, reset, or destructive cleanup.
- The OpenAPI document exactly matches implemented routes before it is configured in ChatGPT.

## Architectural note

ChatGPT Voice supplies speech input/output, but the actual accounting operation is performed by a tool call from ChatGPT to the GhoghnoosAcc API. The web application cannot be controlled merely by telling ChatGPT to "click" its UI; a secure machine-readable API is required. GPT Actions and MCP are alternative tool-connection approaches, not both prerequisites. Start with the smallest supported authenticated path and avoid exposing both until there is a concrete need.
