using System.Security.Claims;
using System.Text.Json;
using GhoghnoosAcc.Data;
using GhoghnoosAcc.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Mvc;

namespace GhoghnoosAcc.Services;

public sealed record InvoiceCorrectionLineRequest(int? StockItemId, string Description, decimal Quantity, decimal UnitPrice, decimal Discount, decimal TaxRate);
public sealed record InvoiceCorrectionCreateRequest(string? Number, DateTime CorrectionDate, string? Reason, List<InvoiceCorrectionLineRequest>? Lines);
public sealed record CorrectionSnapshotLine(int? Id, int? StockItemId, string Description, decimal Quantity, decimal UnitPrice, decimal Discount, decimal TaxRate, decimal LineSubtotal, decimal LineTax, decimal LineTotal);

/// <summary>Creates auditable corrections for finalized invoices and posts balanced accounting/stock deltas without rewriting the original invoice.</summary>
public static class InvoiceCorrectionEndpoints
{
    public static IEndpointRouteBuilder MapInvoiceCorrectionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/accounting/invoices/{invoiceId:int}/corrections");

        group.MapGet("/", async Task<IResult> (int invoiceId, [FromServices] AppDbContext db, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId) return Results.Forbid();
            var invoiceExists = await db.Invoices.ForTenant(tenantId).AnyAsync(x => x.Id == invoiceId);
            if (!invoiceExists) return Results.NotFound(new { message = "فاکتور پیدا نشد." });
            var rows = await db.InvoiceCorrections.AsNoTracking().ForTenant(tenantId)
                .Where(x => x.InvoiceId == invoiceId)
                .OrderByDescending(x => x.CreatedAtUtc)
                .Select(x => new { x.Id, x.Number, x.Reason, x.CorrectionDate, x.Status, x.OriginalSubtotal, x.OriginalTaxTotal, x.OriginalTotal, x.CorrectedSubtotal, x.CorrectedTaxTotal, x.CorrectedTotal, x.CreatedAtUtc, x.CreatedByUserId, x.JournalEntryId, x.PostedAtUtc })
                .ToListAsync();
            return Results.Ok(rows);
        }).RequireAuthorization("TenantRead");


        group.MapGet("/{correctionId:long}", async Task<IResult> (int invoiceId, long correctionId, [FromServices] AppDbContext db, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId) return Results.Forbid();
            var correction = await db.InvoiceCorrections.AsNoTracking().ForTenant(tenantId)
                .Where(x => x.InvoiceId == invoiceId && x.Id == correctionId)
                .Select(x => new { x.Id, x.InvoiceId, x.Number, x.Reason, x.CorrectionDate, x.Status,
                    x.OriginalSubtotal, x.OriginalTaxTotal, x.OriginalTotal, x.CorrectedSubtotal, x.CorrectedTaxTotal, x.CorrectedTotal,
                    x.OriginalSnapshotJson, x.ProposedSnapshotJson, x.JournalEntryId, x.CreatedAtUtc, x.CreatedByUserId, x.PostedAtUtc })
                .FirstOrDefaultAsync();
            return correction is null ? Results.NotFound(new { message = "سند اصلاحی پیدا نشد." }) : Results.Ok(correction);
        }).RequireAuthorization("TenantRead");


        group.MapPost("/", async Task<IResult> (int invoiceId, InvoiceCorrectionCreateRequest request, [FromServices] AppDbContext db, ITenantContext tenantContext, ClaimsPrincipal user) =>
        {
            if (tenantContext.TenantId is not Guid tenantId) return Results.Forbid();
            var reason = request.Reason?.Trim();
            if (string.IsNullOrWhiteSpace(reason) || reason.Length > 400)
                return Results.BadRequest(new { message = "علت اصلاح الزامی است و حداکثر ۴۰۰ نویسه می‌تواند باشد." });
            if (request.CorrectionDate == default || request.Lines is null || request.Lines.Count == 0)
                return Results.BadRequest(new { message = "تاریخ اصلاح و حداقل یک ردیف معتبر الزامی است." });
            if (request.Lines.Any(x => string.IsNullOrWhiteSpace(x.Description) || x.Description.Trim().Length > 200 || x.Quantity <= 0 || x.UnitPrice < 0 || x.Discount < 0 || x.Discount > decimal.Round(x.Quantity * x.UnitPrice, 2) || x.TaxRate < 0 || x.TaxRate > 100 || (x.StockItemId.HasValue && x.StockItemId.Value <= 0)))
                return Results.BadRequest(new { message = "اطلاعات ردیف‌های اصلاحی معتبر نیست." });

            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var invoice = await db.Invoices.ForTenant(tenantId).Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == invoiceId);
            if (invoice is null) return Results.NotFound(new { message = "فاکتور پیدا نشد." });
            if (invoice.Status != InvoiceStatuses.Posted)
                return Results.Conflict(new { message = "سند اصلاحی فقط برای فاکتور ثبت نهایی‌شده قابل ایجاد است." });
            if (invoice.JournalEntryId is null || invoice.CounterpartyAccountId is null || invoice.OperatingAccountId is null)
                return Results.Conflict(new { message = "اطلاعات سند حسابداری اصلی کامل نیست؛ ابتدا فاکتور را بررسی کنید." });

            var itemIds = request.Lines.Where(x => x.StockItemId.HasValue).Select(x => x.StockItemId!.Value).Distinct().ToList();
            if (itemIds.Count > 0)
            {
                var activeIds = await db.StockItems.ForTenant(tenantId).Where(x => itemIds.Contains(x.Id) && x.IsActive).Select(x => x.Id).ToListAsync();
                if (activeIds.Count != itemIds.Count) return Results.BadRequest(new { message = "یکی از کالاها فعال نیست یا به این شرکت تعلق ندارد." });
            }

            var previousPosted = await db.InvoiceCorrections.AsNoTracking().ForTenant(tenantId)
                .Where(x => x.InvoiceId == invoice.Id && x.Status == InvoiceCorrectionStatuses.Posted)
                .OrderByDescending(x => x.PostedAtUtc).ThenByDescending(x => x.Id)
                .Select(x => new { x.ProposedSnapshotJson, x.CorrectedSubtotal, x.CorrectedTaxTotal, x.CorrectedTotal })
                .FirstOrDefaultAsync();
            List<CorrectionSnapshotLine> originalSnapshot = previousPosted is null
                ? invoice.Lines.OrderBy(x => x.Id).Select(x => new CorrectionSnapshotLine(x.Id, x.StockItemId, x.Description, x.Quantity, x.UnitPrice, x.Discount, x.TaxRate, x.LineSubtotal, x.LineTax, x.LineTotal)).ToList()
                : JsonSerializer.Deserialize<List<CorrectionSnapshotLine>>(previousPosted.ProposedSnapshotJson) ?? [];
            var baselineSubtotal = previousPosted?.CorrectedSubtotal ?? invoice.Subtotal;
            var baselineTax = previousPosted?.CorrectedTaxTotal ?? invoice.TaxTotal;
            var baselineTotal = previousPosted?.CorrectedTotal ?? invoice.Total;
            var proposedSnapshot = request.Lines.Select(x =>
            {
                var subtotal = decimal.Round(x.Quantity * x.UnitPrice - x.Discount, 2, MidpointRounding.AwayFromZero);
                var tax = decimal.Round(subtotal * x.TaxRate / 100m, 2, MidpointRounding.AwayFromZero);
                return new { x.StockItemId, Description = x.Description.Trim(), x.Quantity, x.UnitPrice, x.Discount, x.TaxRate, LineSubtotal = subtotal, LineTax = tax, LineTotal = subtotal + tax };
            }).ToList();
            var correctedSubtotal = proposedSnapshot.Sum(x => x.LineSubtotal);
            var correctedTax = proposedSnapshot.Sum(x => x.LineTax);
            if (proposedSnapshot.All(x => x.TaxRate == 0m) && invoice.IsOfficial && baselineSubtotal > 0m)
                correctedTax = decimal.Round(correctedSubtotal * (baselineTax / baselineSubtotal), 2, MidpointRounding.AwayFromZero);
            var correctedTotal = correctedSubtotal + correctedTax;

            var suppliedNumber = request.Number?.Trim();
            if (string.IsNullOrWhiteSpace(suppliedNumber))
            {
                var count = await db.InvoiceCorrections.ForTenant(tenantId).CountAsync(x => x.InvoiceId == invoiceId);
                suppliedNumber = $"IC-{invoice.Number}-{count + 1:000}";
            }
            if (suppliedNumber.Length > 50 || await db.InvoiceCorrections.ForTenant(tenantId).AnyAsync(x => x.Number == suppliedNumber))
                return Results.Conflict(new { message = "شماره سند اصلاحی نامعتبر یا تکراری است." });

            var correction = new InvoiceCorrection
            {
                TenantId = tenantId, InvoiceId = invoice.Id, Number = suppliedNumber, Reason = reason,
                CorrectionDate = DateTime.SpecifyKind(request.CorrectionDate.Date, DateTimeKind.Utc),
                Status = InvoiceCorrectionStatuses.Draft, OriginalSubtotal = baselineSubtotal, OriginalTaxTotal = baselineTax, OriginalTotal = baselineTotal,
                CorrectedSubtotal = correctedSubtotal, CorrectedTaxTotal = correctedTax, CorrectedTotal = correctedTotal,
                OriginalSnapshotJson = JsonSerializer.Serialize(originalSnapshot), ProposedSnapshotJson = JsonSerializer.Serialize(proposedSnapshot),
                CreatedByUserId = user.FindFirstValue(ClaimTypes.NameIdentifier), CreatedAtUtc = DateTime.UtcNow
            };
            db.InvoiceCorrections.Add(correction);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Results.Created($"/api/accounting/invoices/{invoice.Id}/corrections/{correction.Id}", new { correction.Id, correction.Number, correction.Status, correction.OriginalTotal, correction.CorrectedTotal, Delta = correction.CorrectedTotal - correction.OriginalTotal, message = "پیش‌نویس سند اصلاحی و تصویر سوابق ذخیره شد؛ هنوز هیچ سند حسابداری یا گردش انباری ثبت نشده است." });
        }).RequireAuthorization("TenantWrite");


        group.MapPost("/{correctionId:long}/post", async Task<IResult> (int invoiceId, long correctionId, [FromServices] AppDbContext db, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId) return Results.Forbid();
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var correction = await db.InvoiceCorrections.ForTenant(tenantId)
                .Include(x => x.Invoice).ThenInclude(x => x.Lines)
                .FirstOrDefaultAsync(x => x.Id == correctionId && x.InvoiceId == invoiceId);
            if (correction is null) return Results.NotFound(new { message = "سند اصلاحی پیدا نشد." });
            if (correction.Status != InvoiceCorrectionStatuses.Draft)
                return Results.Conflict(new { message = "فقط پیش‌نویس سند اصلاحی قابل ثبت نهایی است." });
            var invoice = correction.Invoice;
            if (invoice.Status != InvoiceStatuses.Posted || invoice.JournalEntryId is null ||
                invoice.CounterpartyAccountId is null || invoice.OperatingAccountId is null)
                return Results.Conflict(new { message = "فاکتور اصلی یا حساب‌های آن برای اصلاح معتبر نیستند." });

            // Reject drafts whose baseline is no longer the latest posted state for this invoice.
            // This prevents two drafts based on the same invoice version from both being posted.
            var latestPosted = await db.InvoiceCorrections.AsNoTracking().ForTenant(tenantId)
                .Where(x => x.InvoiceId == invoice.Id && x.Status == InvoiceCorrectionStatuses.Posted)
                .OrderByDescending(x => x.PostedAtUtc).ThenByDescending(x => x.Id)
                .Select(x => new { x.ProposedSnapshotJson, x.CorrectedSubtotal, x.CorrectedTaxTotal, x.CorrectedTotal })
                .FirstOrDefaultAsync();
            var currentBaselineLines = latestPosted is null
                ? invoice.Lines.OrderBy(x => x.Id).Select(x => new CorrectionSnapshotLine(
                    x.Id, x.StockItemId, x.Description, x.Quantity, x.UnitPrice, x.Discount,
                    x.TaxRate, x.LineSubtotal, x.LineTax, x.LineTotal)).ToList()
                : JsonSerializer.Deserialize<List<CorrectionSnapshotLine>>(latestPosted.ProposedSnapshotJson) ?? [];
            if (!InvoiceCorrectionBaselineComparer.Matches(
                    correction,
                    currentBaselineLines,
                    latestPosted?.CorrectedSubtotal ?? invoice.Subtotal,
                    latestPosted?.CorrectedTaxTotal ?? invoice.TaxTotal,
                    latestPosted?.CorrectedTotal ?? invoice.Total))
                return Results.Conflict(new { message = "این پیش‌نویس بر اساس نسخه قدیمی فاکتور است؛ پیش‌نویس جدیدی از آخرین وضعیت فاکتور ایجاد کنید." });

            var oldLines = JsonSerializer.Deserialize<List<CorrectionSnapshotLine>>(correction.OriginalSnapshotJson) ?? [];
            var newLines = JsonSerializer.Deserialize<List<CorrectionSnapshotLine>>(correction.ProposedSnapshotJson) ?? [];
            var oldQty = oldLines.Where(x => x.StockItemId.HasValue).GroupBy(x => x.StockItemId!.Value).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
            var newQty = newLines.Where(x => x.StockItemId.HasValue).GroupBy(x => x.StockItemId!.Value).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
            var itemIds = oldQty.Keys.Union(newQty.Keys).ToList();
            var items = await db.StockItems.ForTenant(tenantId).Where(x => itemIds.Contains(x.Id)).ToListAsync();
            if (items.Count != itemIds.Count) return Results.Conflict(new { message = "یکی از کالاهای فاکتور اصلی یا اصلاحی پیدا نشد." });
            foreach (var item in items.Where(x => x.Kind == StockItemKinds.Product))
            {
                var oldQuantity = oldQty.GetValueOrDefault(item.Id);
                var newQuantity = newQty.GetValueOrDefault(item.Id);
                var movementDelta = invoice.Kind == InvoiceKinds.Purchase ? newQuantity - oldQuantity : oldQuantity - newQuantity;
                var currentStock = await db.StockMovements.ForTenant(tenantId).Where(x => x.StockItemId == item.Id)
                    .SumAsync(x => (decimal?)x.QuantityChange) ?? 0m;
                if (currentStock + movementDelta < 0m)
                    return Results.Conflict(new { message = $"اصلاح «{item.Name}» موجودی را منفی می‌کند. موجودی فعلی: {currentStock}، تغییر اصلاحی: {movementDelta}." });
            }

            var subtotalDelta = decimal.Round(correction.CorrectedSubtotal - correction.OriginalSubtotal, 2);
            var taxDelta = decimal.Round(correction.CorrectedTaxTotal - correction.OriginalTaxTotal, 2);
            var totalDelta = decimal.Round(correction.CorrectedTotal - correction.OriginalTotal, 2);
            var quantityChanged = oldQty.Keys.Union(newQty.Keys).Any(id => oldQty.GetValueOrDefault(id) != newQty.GetValueOrDefault(id));
            if (subtotalDelta == 0m && taxDelta == 0m && totalDelta == 0m && !quantityChanged)
                return Results.Conflict(new { message = "این اصلاح هیچ تفاوت مالی یا انباری ندارد." });

            var accounts = await db.Accounts.ForTenant(tenantId).Where(x => x.IsActive).ToListAsync();
            var operating = accounts.FirstOrDefault(x => x.Id == invoice.OperatingAccountId.Value);
            var counterparty = accounts.FirstOrDefault(x => x.Id == invoice.CounterpartyAccountId.Value);
            var tax = invoice.TaxAccountId.HasValue ? accounts.FirstOrDefault(x => x.Id == invoice.TaxAccountId.Value) : null;
            if (operating is null || counterparty is null || (taxDelta != 0m && tax is null))
                return Results.Conflict(new { message = "حساب درآمد/هزینه، طرف حساب یا مالیات فاکتور اصلی برای ثبت اصلاح پیدا نشد." });

            var payments = await db.PaymentTransactions.ForTenant(tenantId)
                .Where(x => x.InvoiceId == invoice.Id && x.JournalEntry != null && x.JournalEntry.IsPosted &&
                    x.Kind == (invoice.Kind == InvoiceKinds.Sales ? PaymentKinds.Receipt : PaymentKinds.Payment))
                .SumAsync(x => (decimal?)x.Amount) ?? 0m;
            var outstanding = Math.Max(0m, correction.OriginalTotal - payments);
            var excessCredit = Math.Max(0m, -totalDelta - outstanding);
            Account? creditOrAdvance = null;
            if (excessCredit > 0m && invoice.Kind == InvoiceKinds.Sales)
            {
                creditOrAdvance = accounts
                    .Where(x => x.Type == "Liability")
                    .OrderByDescending(x => x.Title.Contains("اعتبار مشتری") || x.Title.Contains("بستانکاری مشتری"))
                    .ThenBy(x => x.Id)
                    .FirstOrDefault(x => x.Title.Contains("اعتبار مشتری") || x.Title.Contains("بستانکاری مشتری"));
                if (creditOrAdvance is null)
                    return Results.BadRequest(new { message = "حساب «اعتبار مشتری» از نوع بدهی در سرفصل‌های این شرکت پیدا نشد. یک حساب با همین عنوان و نوع بدهی ایجاد کن؛ پس از آن سیستم خودکار از آن استفاده می‌کند." });
            }
            else if (excessCredit > 0m && invoice.Kind == InvoiceKinds.Purchase)
            {
                creditOrAdvance = accounts
                    .Where(x => x.Type == "Asset")
                    .OrderByDescending(x => x.Title.Contains("پیش‌پرداخت تأمین‌کننده") || x.Title.Contains("پیش پرداخت تامین کننده") || x.Title.Contains("طلب از تأمین‌کننده") || x.Title.Contains("طلب از تامین کننده"))
                    .ThenBy(x => x.Id)
                    .FirstOrDefault(x => x.Title.Contains("پیش‌پرداخت تأمین‌کننده") || x.Title.Contains("پیش پرداخت تامین کننده") || x.Title.Contains("طلب از تأمین‌کننده") || x.Title.Contains("طلب از تامین کننده"));
                if (creditOrAdvance is null)
                    return Results.BadRequest(new { message = "حساب «پیش‌پرداخت/طلب از تأمین‌کننده» از نوع دارایی در سرفصل‌های این شرکت پیدا نشد. یک حساب با همین عنوان و نوع دارایی ایجاد کن؛ پس از آن سیستم خودکار از آن استفاده می‌کند." });
            }
            if (excessCredit > 0m && invoice.Kind == InvoiceKinds.Sales && creditOrAdvance!.Type != "Liability")
                return Results.BadRequest(new { message = "حساب اعتبار مشتری باید از نوع بدهی باشد." });
            if (excessCredit > 0m && invoice.Kind == InvoiceKinds.Purchase && creditOrAdvance!.Type != "Asset")
                return Results.BadRequest(new { message = "حساب پیش‌پرداخت تأمین‌کننده باید از نوع دارایی باشد." });

            var documentNumber = "IC-" + correction.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (await db.JournalEntries.ForTenant(tenantId).AnyAsync(x => x.DocumentNumber == documentNumber))
                return Results.Conflict(new { message = "سند حسابداری این اصلاح قبلاً ایجاد شده است؛ وضعیت سند را بررسی کنید." });

            var journalDescription = "اصلاح فاکتور " + invoice.Number + "؛ سند " + correction.Number + "؛ " + correction.Reason;
            if (journalDescription.Length > 500) journalDescription = journalDescription[..500];
            var journal = new JournalEntry
            {
                TenantId = tenantId, DocumentNumber = documentNumber,
                DocumentDate = DateTime.SpecifyKind(correction.CorrectionDate.Date, DateTimeKind.Utc),
                Description = journalDescription,
                IsPosted = true
            };
            void AddLine(int accountId, decimal debit, decimal credit, string description, int? partyId = null)
            {
                if (debit == 0m && credit == 0m) return;
                journal.Lines.Add(new JournalEntryLine
                {
                    TenantId = tenantId, AccountId = accountId, PartyId = partyId,
                    Debit = debit, Credit = credit, Description = description.Length > 300 ? description[..300] : description
                });
            }

            var label = invoice.Kind == InvoiceKinds.Sales ? "اصلاح فروش" : "اصلاح خرید";
            if (invoice.Kind == InvoiceKinds.Sales)
            {
                AddLine(operating.Id, Math.Max(0m, -subtotalDelta), Math.Max(0m, subtotalDelta), label + " - خالص");
                if (tax is not null) AddLine(tax.Id, Math.Max(0m, -taxDelta), Math.Max(0m, taxDelta), label + " - مالیات");
                if (totalDelta > 0m) AddLine(counterparty.Id, totalDelta, 0m, "افزایش مطالبات مشتری", invoice.PartyId);
                else if (totalDelta < 0m)
                {
                    var creditTotal = -totalDelta;
                    var customerCredit = Math.Max(0m, creditTotal - outstanding);
                    AddLine(counterparty.Id, 0m, creditTotal - customerCredit, "کاهش مطالبات مشتری", invoice.PartyId);
                    if (customerCredit > 0m) AddLine(creditOrAdvance!.Id, 0m, customerCredit, "اعتبار بستانکاری مشتری؛ بازپرداخت نقدی جداگانه است");
                }
            }
            else
            {
                AddLine(operating.Id, Math.Max(0m, subtotalDelta), Math.Max(0m, -subtotalDelta), label + " - خالص");
                if (tax is not null) AddLine(tax.Id, Math.Max(0m, taxDelta), Math.Max(0m, -taxDelta), label + " - مالیات");
                if (totalDelta > 0m) AddLine(counterparty.Id, 0m, totalDelta, "افزایش بدهی به تأمین‌کننده", invoice.PartyId);
                else if (totalDelta < 0m)
                {
                    var creditTotal = -totalDelta;
                    var supplierAdvance = Math.Max(0m, creditTotal - outstanding);
                    AddLine(counterparty.Id, creditTotal - supplierAdvance, 0m, "کاهش بدهی به تأمین‌کننده", invoice.PartyId);
                    if (supplierAdvance > 0m) AddLine(creditOrAdvance!.Id, supplierAdvance, 0m, "طلب/پیش‌پرداخت تأمین‌کننده؛ بازپرداخت نقدی جداگانه است");
                }
            }
            if (journal.Lines.Count > 0 && journal.Lines.Sum(x => x.Debit) != journal.Lines.Sum(x => x.Credit))
                return Results.Conflict(new { message = "سند اصلاحی تراز نمی‌شود؛ هیچ تغییری ثبت نشد. ترکیب تغییر مبلغ و مالیات را بررسی کنید." });

            foreach (var item in items.Where(x => x.Kind == StockItemKinds.Product))
            {
                var delta = newQty.GetValueOrDefault(item.Id) - oldQty.GetValueOrDefault(item.Id);
                var quantityChange = invoice.Kind == InvoiceKinds.Purchase ? delta : -delta;
                if (quantityChange == 0m) continue;
                db.StockMovements.Add(new StockMovement
                {
                    TenantId = tenantId, StockItemId = item.Id, Kind = StockMovementKinds.InvoiceCorrection,
                    QuantityChange = quantityChange, InvoiceId = invoice.Id, Reference = correction.Number,
                    Notes = "تعدیل موجودی ناشی از سند اصلاحی " + correction.Number, CreatedAtUtc = DateTime.UtcNow
                });
            }
            if (journal.Lines.Count > 0)
            {
                db.JournalEntries.Add(journal);
                correction.JournalEntry = journal;
            }
            correction.Status = InvoiceCorrectionStatuses.Posted;
            correction.PostedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Results.Ok(new
            {
                message = journal.Lines.Count > 0
                    ? "سند اصلاحی ثبت نهایی شد؛ سند حسابداری و تعدیل‌های انبار ثبت شدند. فاکتور اصلی و گردش‌های قبلی دست‌نخورده باقی ماندند."
                    : "سند اصلاحیِ انباری ثبت نهایی شد؛ به دلیل نبود اختلاف مالی، سند حسابداری جداگانه لازم نبود. فاکتور اصلی و گردش‌های قبلی دست‌نخورده باقی ماندند.",
                correction.Id, correction.Number,
                JournalDocumentNumber = journal.Lines.Count > 0 ? journal.DocumentNumber : null,
                correction.Status, subtotalDelta, taxDelta, totalDelta
            });
        }).RequireAuthorization("TenantWrite");

        return endpoints;
    }
}
