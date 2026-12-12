using System.Security.Claims;
using System.Text.Json;
using GhoghnoosAcc.Data;
using GhoghnoosAcc.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace GhoghnoosAcc.Services;

public sealed record InvoiceCorrectionLineRequest(int? StockItemId, string Description, decimal Quantity, decimal UnitPrice, decimal Discount, decimal TaxRate);
public sealed record InvoiceCorrectionCreateRequest(string? Number, DateTime CorrectionDate, string? Reason, List<InvoiceCorrectionLineRequest>? Lines);

/// <summary>Maps draft creation and audit-history endpoints. Posting is deliberately not exposed until accounting and stock deltas are implemented.</summary>
public static class InvoiceCorrectionEndpoints
{
    public static IEndpointRouteBuilder MapInvoiceCorrectionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/accounting/invoices/{invoiceId:int}/corrections");

        group.MapGet("/", async Task<IResult> (int invoiceId, AppDbContext db, ITenantContext tenantContext) =>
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

        group.MapPost("/", async Task<IResult> (int invoiceId, InvoiceCorrectionCreateRequest request, AppDbContext db, ITenantContext tenantContext, ClaimsPrincipal user) =>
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

            var originalSnapshot = invoice.Lines.OrderBy(x => x.Id).Select(x => new { x.Id, x.StockItemId, x.Description, x.Quantity, x.UnitPrice, x.Discount, x.TaxRate, x.LineSubtotal, x.LineTax, x.LineTotal }).ToList();
            var proposedSnapshot = request.Lines.Select(x =>
            {
                var subtotal = decimal.Round(x.Quantity * x.UnitPrice - x.Discount, 2, MidpointRounding.AwayFromZero);
                var tax = decimal.Round(subtotal * x.TaxRate / 100m, 2, MidpointRounding.AwayFromZero);
                return new { x.StockItemId, Description = x.Description.Trim(), x.Quantity, x.UnitPrice, x.Discount, x.TaxRate, LineSubtotal = subtotal, LineTax = tax, LineTotal = subtotal + tax };
            }).ToList();
            var correctedSubtotal = proposedSnapshot.Sum(x => x.LineSubtotal);
            var correctedTax = proposedSnapshot.Sum(x => x.LineTax);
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
                Status = InvoiceCorrectionStatuses.Draft, OriginalSubtotal = invoice.Subtotal, OriginalTaxTotal = invoice.TaxTotal, OriginalTotal = invoice.Total,
                CorrectedSubtotal = correctedSubtotal, CorrectedTaxTotal = correctedTax, CorrectedTotal = correctedTotal,
                OriginalSnapshotJson = JsonSerializer.Serialize(originalSnapshot), ProposedSnapshotJson = JsonSerializer.Serialize(proposedSnapshot),
                CreatedByUserId = user.FindFirstValue(ClaimTypes.NameIdentifier), CreatedAtUtc = DateTime.UtcNow
            };
            db.InvoiceCorrections.Add(correction);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Results.Created($"/api/accounting/invoices/{invoice.Id}/corrections/{correction.Id}", new { correction.Id, correction.Number, correction.Status, correction.OriginalTotal, correction.CorrectedTotal, Delta = correction.CorrectedTotal - correction.OriginalTotal, message = "پیش‌نویس سند اصلاحی و تصویر سوابق ذخیره شد؛ هنوز هیچ سند حسابداری یا گردش انباری ثبت نشده است." });
        }).RequireAuthorization("TenantWrite");

        return endpoints;
    }
}
