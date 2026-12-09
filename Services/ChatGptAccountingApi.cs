using GhoghnoosAcc.Data;
using GhoghnoosAcc.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GhoghnoosAcc.Services;

/// <summary>
/// Narrow API surface intended for future ChatGPT tool integration.
/// Routes reuse the authenticated tenant context and existing authorization policies.
/// They are not externally usable by GPT Actions until identity-bound OAuth is implemented.
/// </summary>
public static class ChatGptAccountingApi
{
    public static void MapChatGptAccountingApi(this WebApplication app, string? connectionString)
    {
        var api = app.MapGroup("/api/assistant/v1")
            .RequireAuthorization("TenantRequired")
            .RequireAuthorization("TenantRead")
            .RequireRateLimiting("AssistantApi");

        api.MapGet("/context", async Task<IResult> (IServiceProvider services, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId)
                return Results.Forbid();
            if (string.IsNullOrWhiteSpace(connectionString))
                return Results.Problem("PostgreSQL is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

            var db = services.GetRequiredService<AppDbContext>();
            var tenant = await db.Tenants.AsNoTracking()
                .Where(x => x.Id == tenantId && x.Status == TenantStatuses.Active)
                .Select(x => new { x.Name })
                .FirstOrDefaultAsync();

            if (tenant is null)
                return Results.NotFound(new { code = "active_company_not_found", message = "شرکت فعال پیدا نشد." });

            return Results.Ok(new
            {
                companyName = tenant.Name,
                capabilities = new[]
                {
                    "parties.search", "products.search", "invoice.settings.read", "invoice.draft.read"
                }
            });
        });

        api.MapGet("/parties", async Task<IResult> (string? query, IServiceProvider services, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId)
                return Results.Forbid();
            if (string.IsNullOrWhiteSpace(connectionString))
                return Results.Problem("PostgreSQL is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

            var term = query?.Trim();
            if (string.IsNullOrWhiteSpace(term) || term.Length < 2 || term.Length > 100)
                return Results.BadRequest(new { code = "invalid_query", message = "عبارت جست‌وجو باید بین ۲ تا ۱۰۰ نویسه باشد." });

            var db = services.GetRequiredService<AppDbContext>();
            var matches = await db.Parties.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.IsActive && EF.Functions.ILike(x.Name, $"%{term}%"))
                .OrderBy(x => x.Name)
                .Take(20)
                .Select(x => new { x.Id, x.Name, x.PartyGroup, x.Phone, x.IsActive })
                .ToListAsync();

            return Results.Ok(matches);
        });

        api.MapGet("/products", async Task<IResult> (string? query, IServiceProvider services, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId)
                return Results.Forbid();
            if (string.IsNullOrWhiteSpace(connectionString))
                return Results.Problem("PostgreSQL is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

            var term = query?.Trim();
            if (string.IsNullOrWhiteSpace(term) || term.Length < 2 || term.Length > 100)
                return Results.BadRequest(new { code = "invalid_query", message = "عبارت جست‌وجو باید بین ۲ تا ۱۰۰ نویسه باشد." });

            var db = services.GetRequiredService<AppDbContext>();
            var matches = await db.StockItems.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.IsActive &&
                    (EF.Functions.ILike(x.Name, $"%{term}%") ||
                     EF.Functions.ILike(x.Code, $"%{term}%") ||
                     (x.Barcode != null && EF.Functions.ILike(x.Barcode, $"%{term}%"))))
                .OrderBy(x => x.Name)
                .Take(30)
                .Select(x => new
                {
                    x.Id, x.Code, name = x.Name, x.Kind, x.Unit,
                    x.SalePrice, x.PurchasePrice, x.IsActive
                })
                .ToListAsync();

            return Results.Ok(matches);
        });

        api.MapGet("/invoice-settings", async Task<IResult> (IServiceProvider services, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId)
                return Results.Forbid();
            if (string.IsNullOrWhiteSpace(connectionString))
                return Results.Problem("PostgreSQL is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

            var db = services.GetRequiredService<AppDbContext>();
            var settings = await db.Tenants.AsNoTracking()
                .Where(x => x.Id == tenantId && x.Status == TenantStatuses.Active)
                .Select(x => new
                {
                    defaultTaxRate = x.TaxRate,
                    x.IsOfficialInvoices,
                    invoiceDate = DateTime.UtcNow.Date
                })
                .FirstOrDefaultAsync();

            return settings is null
                ? Results.NotFound(new { code = "active_company_not_found", message = "شرکت فعال پیدا نشد." })
                : Results.Ok(settings);
        });

        // Read-back is restricted to drafts owned by the authenticated tenant.
        // Posting and confirmation are intentionally not exposed through this endpoint.
        api.MapGet("/invoice-drafts/{draftId:int}", async Task<IResult> (
            int draftId, IServiceProvider services, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId)
                return Results.Forbid();
            if (string.IsNullOrWhiteSpace(connectionString))
                return Results.Problem("PostgreSQL is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

            var db = services.GetRequiredService<AppDbContext>();
            var draft = await db.Invoices.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.Id == draftId && x.Status == InvoiceStatuses.Draft)
                .Select(x => new
                {
                    x.Id, x.Number, x.Kind, x.Status, x.IsOfficial, x.InvoiceDate,
                    x.PartyId, partyName = x.Party.Name, x.Notes,
                    x.Subtotal, x.TaxTotal, x.Total,
                    lines = x.Lines.OrderBy(line => line.Id).Select(line => new
                    {
                        line.StockItemId, line.Description, line.Quantity,
                        line.UnitPrice, line.Discount, line.TaxRate,
                        line.LineSubtotal, line.LineTax, line.LineTotal
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            return draft is null
                ? Results.NotFound(new { code = "draft_not_found", message = "پیش‌نویس فاکتور پیدا نشد." })
                : Results.Ok(draft);
        });
    }
}
