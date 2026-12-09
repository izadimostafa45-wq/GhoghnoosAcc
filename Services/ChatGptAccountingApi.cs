using GhoghnoosAcc.Data;
using GhoghnoosAcc.Models;
using GhoghnoosAcc.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GhoghnoosAcc.Services;

/// <summary>
/// Narrow, read-only API surface intended for future ChatGPT tool integration.
/// It deliberately reuses the authenticated tenant context and existing policies.
/// These routes are not externally usable by GPT Actions until an identity-bound
/// OAuth flow is implemented and reviewed.
/// </summary>
public static class ChatGptAccountingApi
{
    public static void MapChatGptAccountingApi(this WebApplication app, string? connectionString)
    {
        var api = app.MapGroup("/api/assistant/v1")
            .RequireAuthorization("TenantRequired")
            .RequireAuthorization("TenantRead");

        api.MapGet("/context", async Task<IResult> (IServiceProvider services, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId)
                return Results.Forbid();
            if (string.IsNullOrWhiteSpace(connectionString))
                return Results.Problem("PostgreSQL is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

            var db = services.GetRequiredService<AppDbContext>();
            var tenant = await db.Tenants.AsNoTracking()
                .Where(x => x.Id == tenantId && x.Status == TenantStatuses.Active)
                .Select(x => new { x.Name, x.Status })
                .FirstOrDefaultAsync();

            if (tenant is null)
                return Results.NotFound(new { code = "active_company_not_found", message = "شرکت فعال پیدا نشد." });

            // Do not return user-supplied tenant identifiers or expose any other tenant.
            return Results.Ok(new
            {
                companyName = tenant.Name,
                capabilities = new[] { "parties.search", "products.search", "invoice.settings.read" }
            });
        }).RequireAuthorization("TenantRead");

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
                .Select(x => new
                {
                    x.Id,
                    x.Name,
                    x.PartyGroup,
                    x.Phone,
                    x.IsActive
                })
                .ToListAsync();

            return Results.Ok(matches);
        }).RequireAuthorization("TenantRead");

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
                    x.Id,
                    x.Code,
                    name = x.Name,
                    x.Kind,
                    x.Unit,
                    x.SalePrice,
                    x.PurchasePrice,
                    x.IsActive
                })
                .ToListAsync();

            return Results.Ok(matches);
        }).RequireAuthorization("TenantRead");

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
        }).RequireAuthorization("TenantRead");
    }
}
