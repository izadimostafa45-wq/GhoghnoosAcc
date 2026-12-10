# Voice Accounting Bridge — Release Readiness

This checklist is for the isolated feature branch only. It is not authorization to release to `tecpersia.ir`.

## Current state

- Branch: `feature/chatgpt-voice-accounting-bridge`
- Pull request: #40 (Draft; base is `feature/ai-center-executive-insights`)
- OAuth and API routes are disabled unless `ChatGptOAuth:Enabled` is explicitly true.
- No migrations from this branch have been applied to any database.
- No invoice-posting/finalization route exists. Confirmation records acknowledgement only.
- Do not merge to `main`, change production settings, apply production migrations, or deploy as part of this checklist.

## Before any non-production deployment

1. Confirm the exact base/head commits and review all changed files in PR #40.
2. Build the publish artifact from the reviewed commit; do not deploy raw repository source.
3. Back up the target non-production database and verify that restore is possible.
4. Review the EF migration SQL for the target schema. Apply only to a disposable/non-production database first; never run `Database.Migrate()` automatically at application startup.
5. Configure the OAuth issuer to the exact public HTTPS origin, including the expected trailing slash behavior.
6. Provision separate production-grade signing and encryption PFX certificates outside the repository. Store their paths/passwords in the host's protected configuration. Do not use development certificates outside Development.
7. Generate a high-entropy client secret (at least 32 characters) and register the exact redirect URI supplied by the selected ChatGPT client. Do not use wildcards or guess a callback URL.
8. Verify the selected ChatGPT client supports this authorization-code flow, PKCE behavior, confidential-client secret handling, requested scopes, and custom tools. Do not assume ChatGPT Voice itself makes a custom API available.
9. Keep write scope disabled unless the selected client can guarantee clear read-back and explicit user confirmation. The current API cannot independently prove that the draft was read aloud or that a human approved the operation; a confirmation token is not proof of intent.

## Configuration names

Supply through the non-production host's protected environment configuration, not source control:

- `ChatGptOAuth__Enabled=true`
- `ChatGptOAuth__Issuer=https://YOUR_NON_PRODUCTION_HOST/`
- `ChatGptOAuth__ClientId=...`
- `ChatGptOAuth__ClientSecret=...`
- `ChatGptOAuth__RedirectUris=EXACT_HTTPS_CALLBACK_URI`
- `ChatGptOAuth__SigningCertificate__Path=...`
- `ChatGptOAuth__SigningCertificate__Password=...`
- `ChatGptOAuth__EncryptionCertificate__Path=...`
- `ChatGptOAuth__EncryptionCertificate__Password=...`

Do not copy these settings into the live site's `web.config` yet. The current production deployment and schema have not been reviewed for this feature.

## Required manual acceptance review

- Unauthenticated API calls fail with 401 and insufficient permissions fail with 403.
- An inactive company or revoked membership cannot use an old access or refresh token.
- A user cannot read another tenant's parties, items, invoices, or operation status.
- OAuth rejects incorrect redirect URIs and invalid/expired authorization codes.
- Repeating the same draft request with the same idempotency key cannot create a duplicate; reusing the key with a different payload is rejected.
- Confirmation challenge is rejected unless the same user has fetched the complete persisted draft in the previous ten minutes; each challenge requires a fresh read-back.
- Expired, replayed, wrong-user, wrong-tenant, or wrong-draft confirmation tokens are rejected.
- Verify the client cannot automatically call confirmation-challenge/confirm without a separate explicit user approval after reading back the complete persisted draft; server-side tokens alone do not prove human intent.
- Totals and catalog prices are computed/validated server-side.
- Confirmation does not post/finalize an invoice.
- Logs do not contain client secrets, access/refresh tokens, confirmation tokens, voice transcripts, or full invoice payloads.
- Backup restore is verified before any production schema change is proposed.

## Release gate

A successful CI build is not equivalent to a successful end-to-end OAuth/voice integration. Keep PR #40 in Draft until a reviewed non-production run proves the above behaviors. Production rollout requires a separate explicit decision after the review; it is not part of this branch task.
