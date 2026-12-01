# GhoghnoosAcc security and release checklist

This checklist is a release gate for the multi-tenant accounting SaaS. Passing a build or unit test suite does not establish production readiness.

## Identity and tenant isolation
- [ ] In production, set PlatformAdmin:Email explicitly in a secret store/environment. The default email is permitted only in Development, and platform-admin claim issuance requires a confirmed email. Verify this in the deployed environment.
- [ ] Verify every accounting API and page has the correct read/write policy and performs tenant-scoped queries.
- [ ] Verify active membership and active tenant status are checked on protected requests; test membership removal/revocation against existing login cookies.
- [ ] Test cross-tenant read/write attempts for accounts, parties, journals, invoices, payments, cheques, stock, and reports.
- [ ] Verify cookie settings (Secure, HttpOnly, SameSite), antiforgery protections for cookie-authenticated state-changing endpoints, login throttling, lockout, and recovery flows.
- [ ] Review phone-verification OTP expiry, one-time use, per-phone/IP/user rate limits, and distributed storage before running multiple app instances.

## Accounting correctness
- [ ] Test journal balancing and rejection of negative, malformed, or over-precision amounts.
- [ ] Test posting, cancellation/reversal, retry/idempotency, concurrent document numbering, duplicate payment prevention, and invoice overpayment/advance handling.
- [ ] Test cheque lifecycle (received/issued, clearing, return/bounce, cancellation) and reconcile the cheque register, payment history, and journal.
- [ ] Test inventory movements and reversals against posted invoices only.

## Database and migrations
- [ ] Run dotnet ef migrations has-pending-model-changes.
- [ ] Compare __EFMigrationsHistory, the model snapshot, and actual PostgreSQL schema.
- [ ] Apply migrations to a disposable database cloned from the current schema; do not reset the working database.
- [ ] Test backup restore, not merely backup creation; document rollback/recovery steps.

## Production operations
- [ ] Store database, SMS, and AI credentials outside source control; rotate any credentials that have appeared in logs or chat.
- [ ] Require HTTPS for the app and external provider APIs; configure secure cookies, HSTS, request size/time limits, and appropriate security headers.
- [ ] Add health checks, structured logs, alerting, and a documented deployment/upgrade procedure.
- [ ] Configure least-privilege database credentials and automated encrypted backups with a tested retention policy.
- [ ] Confirm the AI provider base URL, model, privacy policy, tenant-scoped context, and refusal to perform unconfirmed financial mutations.
- [ ] Run a clean Release build, all unit/integration tests, and manual browser checks before release.

## Verification notes
- The user reported 51/51 tests passing locally before the platform-admin configuration hardening and its new unit tests were committed.
- Rerun the Release build and complete test suite against the latest branch before treating this checklist as verified.
