using System.Security.Cryptography;
using System.Text;
using GhoghnoosAcc.Data;
using GhoghnoosAcc.Models;
using Microsoft.EntityFrameworkCore;

namespace GhoghnoosAcc.Services;

/// <summary>
/// A tenant-scoped, API-key-protected bridge for ChatGPT Actions.
/// It can look up counterparties/items and create invoice drafts only; it cannot post,
/// cancel, delete, or change existing accounting records.
/// </summary>
public static class AssistantApiExtensions
{
    private const string TenantItemKey = "GhoghnoosAssistantTenantId";

    public static IEndpointRouteBuilder MapAssistantApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/assistant");

        api.AddEndpointFilter(async (context, next) =>
        {
            var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
            if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("DefaultConnection")))
                return Results.Problem("Accounting database is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

            var clients = configuration.GetSection("AssistantApi:Clients").Get<List<AssistantApiClientOptions>>() ?? [];
            if (clients.Count == 0)
                return Results.Problem("ChatGPT accounting integration is not configured on the server.", statusCode: StatusCodes.Status503ServiceUnavailable);

            var suppliedKey = context.HttpContext.Request.Headers["X-Ghoghnoos-Assistant-Key"].ToString();
            if (string.IsNullOrWhiteSpace(suppliedKey) || suppliedKey.Length > 256)
                return Results.Unauthorized();

            var client = clients.FirstOrDefault(candidate =>
                candidate.TenantId != Guid.Empty &&
                !string.IsNullOrWhiteSpace(candidate.Key) &&
                candidate.Key.Length >= 32 &&
                FixedTimeEquals(candidate.Key, suppliedKey));

            if (client is null)
                return Results.Unauthorized();

            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var activeTenant = await db.Tenants.AsNoTracking()
                .AnyAsync(x => x.Id == client.TenantId && x.Status == TenantStatuses.Active);
            if (!activeTenant)
                return Results.Problem("The company connected to this integration is missing or inactive.", statusCode: StatusCodes.Status403Forbidden);

            context.HttpContext.Items[TenantItemKey] = client.TenantId;
            context.HttpContext.Items["GhoghnoosAssistantClientName"] = client.Name;
            return await next(context);
        });

        api.MapGet("/context", async Task<IResult> (HttpContext http, AppDbContext db) =>
        {
            var tenantId = GetTenantId(http);
            var tenant = await db.Tenants.AsNoTracking()
                .Where(x => x.Id == tenantId && x.Status == TenantStatuses.Active)
                .Select(x => new { x.Name, x.TaxRate, x.IsOfficialInvoices })
                .FirstOrDefaultAsync();
            return tenant is null
                ? Results.NotFound(new { message = "شرکت فعال پیدا نشد." })
                : Results.Ok(new
                {
                    company = tenant.Name,
                    taxRatePercent = tenant.TaxRate,
                    officialInvoicesEnabled = tenant.IsOfficialInvoices,
                    invoiceCreation = "DraftOnly",
                    supportedKinds = new[] { "Sales", "Purchase" },
                    message = "این اتصال فقط پیش‌نویس فاکتور می‌سازد و ثبت نهایی انجام نمی‌دهد."
                });
        });

        api.MapGet("/parties", async Task<IResult> (string? query, HttpContext http, AppDbContext db) =>
        {
            var tenantId = GetTenantId(http);
            var search = query?.Trim();
            var parties = db.Parties.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.IsActive);
            if (!string.IsNullOrWhiteSpace(search))
                parties = parties.Where(x => x.Name.Contains(search));
            var rows = await parties.OrderBy(x => x.Name).Take(30)
                .Select(x => new { x.Id, x.Name, x.Phone, x.WantsOfficialInvoice })
                .ToListAsync();
            return Results.Ok(rows);
        });

        api.MapGet("/items", async Task<IResult> (string? query, string? kind, HttpContext http, AppDbContext db) =>
        {
            if (!string.IsNullOrWhiteSpace(kind) && kind != InvoiceKinds.Sales && kind != InvoiceKinds.Purchase)
                return Results.BadRequest(new { message = "نوع فاکتور باید Sales یا Purchase باشد." });

            var tenantId = GetTenantId(http);
            var search = query?.Trim();
            var items = db.StockItems.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.IsActive);
            if (!string.IsNullOrWhiteSpace(search))
                items = items.Where(x => x.Name.Contains(search) || x.Code.Contains(search));
            var rows = await items.OrderBy(x => x.Name).Take(50)
                .Select(x => new
                {
                    x.Id,
                    x.Code,
                    x.Name,
                    x.Kind,
                    x.Unit,
                    Price = kind == InvoiceKinds.Purchase ? x.PurchasePrice : x.SalePrice
                })
                .ToListAsync();
            return Results.Ok(rows);
        });

        api.MapPost("/invoices/drafts", async Task<IResult> (
            InvoiceCreateRequest request, HttpContext http, AppDbContext db) =>
        {
            var tenantId = GetTenantId(http);
            var number = request.Number?.Trim();

            if ((number?.Length ?? 0) > 40 ||
                request.InvoiceDate == default ||
                (request.Kind != InvoiceKinds.Sales && request.Kind != InvoiceKinds.Purchase) ||
                request.PartyId <= 0 ||
                request.Lines is null ||
                request.Lines.Count == 0 ||
                request.Lines.Count > 100 ||
                (request.Notes?.Length ?? 0) > 500)
                return Results.BadRequest(new { message = "نوع، تاریخ، طرف حساب، یادداشت معتبر و حداقل یک ردیف فاکتور الزامی است." });

            if (request.Lines.Any(x =>
                string.IsNullOrWhiteSpace(x.Description) ||
                x.Description.Trim().Length > 200 ||
                x.Quantity <= 0 ||
                x.UnitPrice < 0 ||
                x.Discount < 0 ||
                x.Discount > decimal.Round(x.Quantity * x.UnitPrice, 2) ||
                x.TaxRate < 0 ||
                x.TaxRate > 100))
                return Results.BadRequest(new { message = "اطلاعات یکی از ردیف‌های فاکتور معتبر نیست." });

            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

            var tenant = await db.Tenants.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == tenantId && x.Status == TenantStatuses.Active);
            if (tenant is null)
                return Results.NotFound(new { message = "شرکت فعال پیدا نشد." });

            var party = await db.Parties
                .Where(x => x.TenantId == tenantId && x.Id == request.PartyId && x.IsActive)
                .Select(x => new { x.Id, x.WantsOfficialInvoice })
                .FirstOrDefaultAsync();
            if (party is null)
                return Results.BadRequest(new { message = "طرف حساب فعال پیدا نشد یا به این شرکت تعلق ندارد." });

            var itemIds = request.Lines.Where(x => x.StockItemId.HasValue)
                .Select(x => x.StockItemId!.Value).Distinct().ToList();
            if (itemIds.Any(id => id <= 0))
                return Results.BadRequest(new { message = "شناسه کالا معتبر نیست." });
            if (itemIds.Count > 0)
            {
                var validCount = await db.StockItems.CountAsync(x =>
                    x.TenantId == tenantId && x.IsActive && itemIds.Contains(x.Id));
                if (validCount != itemIds.Count)
                    return Results.BadRequest(new { message = "یکی از کالاها یا خدمات غیرفعال است یا به این شرکت تعلق ندارد." });
            }

            if (string.IsNullOrWhiteSpace(number))
                number = await NextInvoiceNumberAsync(db, tenantId,
                    request.Kind == InvoiceKinds.Sales ? "S-" : "P-",
                    request.Kind == InvoiceKinds.Sales ? tenant.SalesInvoiceStartNumber : tenant.PurchaseInvoiceStartNumber);

            if (await db.Invoices.AnyAsync(x => x.TenantId == tenantId && x.Number == number))
                return Results.Conflict(new { message = "شماره فاکتور قبلاً استفاده شده است؛ شماره جدید بگیرید." });

            var lines = request.Lines.Select(x =>
            {
                var gross = decimal.Round(x.Quantity * x.UnitPrice, 2);
                var subtotal = gross - x.Discount;
                return new InvoiceLine
                {
                    TenantId = tenantId,
                    StockItemId = x.StockItemId,
                    Description = x.Description!.Trim(),
                    Quantity = x.Quantity,
                    UnitPrice = x.UnitPrice,
                    Discount = x.Discount,
                    TaxRate = 0m,
                    LineSubtotal = subtotal,
                    LineTax = 0m,
                    LineTotal = subtotal
                };
            }).ToList();

            var subtotalTotal = lines.Sum(x => x.LineSubtotal);
            var taxTotal = party.WantsOfficialInvoice
                ? decimal.Round(subtotalTotal * tenant.TaxRate / 100m, 2)
                : 0m;

            var invoice = new Invoice
            {
                TenantId = tenantId,
                Number = number,
                Kind = request.Kind!,
                Status = InvoiceStatuses.Draft,
                InvoiceDate = DateTime.SpecifyKind(request.InvoiceDate.Date, DateTimeKind.Utc),
                PartyId = party.Id,
                IsOfficial = party.WantsOfficialInvoice,
                Notes = request.Notes?.Trim(),
                Lines = lines,
                Subtotal = subtotalTotal,
                TaxTotal = taxTotal,
                Total = subtotalTotal + taxTotal
            };

            db.Invoices.Add(invoice);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();

            return Results.Created($"/api/assistant/invoices/drafts/{invoice.Id}", new
            {
                message = "پیش‌نویس فاکتور ساخته شد؛ هنوز ثبت نهایی نشده است.",
                invoice.Id,
                invoice.Number,
                invoice.Kind,
                invoice.Status,
                invoice.IsOfficial,
                invoice.InvoiceDate,
                invoice.PartyId,
                invoice.Subtotal,
                invoice.TaxTotal,
                invoice.Total,
                lines = invoice.Lines.Select(x => new
                {
                    x.StockItemId, x.Description, x.Quantity, x.UnitPrice, x.Discount, x.LineTotal
                })
            });
        }).WithMetadata(new AssistantConsequentialActionMetadata());

        return app;
    }

    private static Guid GetTenantId(HttpContext http) =>
        http.Items[TenantItemKey] is Guid tenantId ? tenantId : throw new InvalidOperationException("Assistant tenant was not resolved.");

    private static bool FixedTimeEquals(string expected, string supplied)
    {
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var suppliedBytes = Encoding.UTF8.GetBytes(supplied);
        return expectedBytes.Length == suppliedBytes.Length &&
            CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes);
    }

    private static async Task<string> NextInvoiceNumberAsync(AppDbContext db, Guid tenantId, string prefix, int startNumber)
    {
        var existing = await db.Invoices.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Number.StartsWith(prefix))
            .Select(x => x.Number)
            .ToListAsync();

        var maximum = 0;
        foreach (var value in existing)
        {
            if (value.Length > prefix.Length &&
                int.TryParse(value.AsSpan(prefix.Length), out var parsed))
                maximum = Math.Max(maximum, parsed);
        }

        return prefix + Math.Max(startNumber, maximum + 1)
            .ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
    }
}

public sealed class AssistantApiClientOptions
{
    public string Name { get; set; } = "ChatGPT";
    public string Key { get; set; } = "";
    public Guid TenantId { get; set; }
}

/// <summary>Marker for API operations that create a draft but never post it.</summary>
public sealed class AssistantConsequentialActionMetadata;
