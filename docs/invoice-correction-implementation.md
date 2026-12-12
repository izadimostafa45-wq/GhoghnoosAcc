# Invoice correction implementation notes

Branch: feature/invoice-correction-documents

## Guardrails
- Posted invoices are immutable. Never update/delete invoice lines, original journal lines, or existing stock movements.
- A correction is an additive, tenant-scoped audit document containing original/proposed snapshots and totals.
- Do not automatically refund money. Customer credit and actual cash/bank refund are separate accounting operations.
- A correction must not be posted until balanced journal deltas, stock deltas, overpayment/credit-account mapping, transaction isolation, and idempotency are implemented and reviewed.

## Files
- Models/InvoiceCorrection.cs: additive audit model and statuses.
- Data/InvoiceCorrections.sql: additive PostgreSQL table/index script.
- This is a safe foundation, not a complete correction workflow. It intentionally does not claim that a draft correction has posted accounting or inventory changes.

## Local integration requirements
1. Add DbSet<InvoiceCorrection> to Data/AppDbContext.cs.
2. Configure tenant-aware composite FKs and indexes in OnModelCreating.
3. Generate an EF migration from the actual local model snapshot; do not blindly run the SQL script and an EF migration for the same table.
4. Implement tenant-scoped draft/create/list APIs and UI.
5. Before posting, implement balanced differential journal lines and stock movements, and define the tenant customer-credit/supplier-credit accounts. If the corrected total is below amounts already received, post a credit liability and leave cash untouched; any actual refund must be a separate payment.
6. Wrap posting in a serializable transaction and enforce unique correction/document numbers.

## Why posting is not included
The repository does not yet have a tenant-configured customer-credit liability account or a fully modeled correction-posting workflow. Automatically crediting the receivable account when the customer has already paid more than the corrected invoice would create misleading balances. This foundation therefore preserves history without fabricating a financial posting.
