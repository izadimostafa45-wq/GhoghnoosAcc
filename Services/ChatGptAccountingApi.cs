using GhoghnoosAcc.Data;
using GhoghnoosAcc.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GhoghnoosAcc.Services;

/// <summary>
/// Narrow API surface intended for future ChatGPT tool integration.
/// Routes require OAuth bearer tokens with the appropriate assistant scope and revalidate tenant membership on each request.
/// </summary>
public static class ChatGptAccountingApi
{
    public static void MapChatGptAccountingApi(this WebApplication app, string? connectionString)
    {
        var api = app.MapGroup("/api/assistant/v1")
            .RequireAuthorization("AssistantApiRead")
            .RequireRateLimiting("AssistantApi");

        api.MapGet("/context", async Task<IResult> (
            IServiceProvider services, ITenantContext tenantContext, ClaimsPrincipal principal) =>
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

            var capabilities = new List<string>
            {
                "parties.search", "products.search", "invoice.settings.read", "invoice.draft.read"
            };
            var scopes = principal.FindAll("scope")
                .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .ToHashSet(StringComparer.Ordinal);
            var role = principal.FindFirstValue(TenantRoleAuthorization.RoleClaimType);
            if (scopes.Contains(ChatGptOAuthServer.DraftWriteScope) &&
                TenantRoleAuthorization.WriteRoles.Contains(role, StringComparer.Ordinal))
            {
                capabilities.Add("invoice.draft.create");
                capabilities.Add("invoice.draft.confirm");
            }

            return Results.Ok(new { companyName = tenant.Name, capabilities });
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

        api.MapGet("/products", async Task<IResult> (
            string? query, IServiceProvider services, ITenantContext tenantContext, ClaimsPrincipal principal) =>
        {
            if (tenantContext.TenantId is not Guid tenantId)
                return Results.Forbid();
            if (string.IsNullOrWhiteSpace(connectionString))
                return Results.Problem("PostgreSQL is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

            var term = query?.Trim();
            if (string.IsNullOrWhiteSpace(term) || term.Length < 2 || term.Length > 100)
                return Results.BadRequest(new { code = "invalid_query", message = "عبارت جست‌وجو باید بین ۲ تا ۱۰۰ نویسه باشد." });

            var db = services.GetRequiredService<AppDbContext>();
            var items = db.StockItems.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.IsActive &&
                    (EF.Functions.ILike(x.Name, $"%{term}%") ||
                     EF.Functions.ILike(x.Code, $"%{term}%") ||
                     (x.Barcode != null && EF.Functions.ILike(x.Barcode, $"%{term}%"))))
                .OrderBy(x => x.Name)
                .Take(30);

            var role = principal.FindFirstValue(TenantRoleAuthorization.RoleClaimType);
            if (TenantRoleAuthorization.WriteRoles.Contains(role, StringComparer.Ordinal))
            {
                var privilegedMatches = await items.Select(x => new
                {
                    x.Id, x.Code, name = x.Name, x.Kind, x.Unit,
                    x.SalePrice, x.PurchasePrice, x.IsActive
                }).ToListAsync();
                return Results.Ok(privilegedMatches);
            }

            var matches = await items.Select(x => new
            {
                x.Id, x.Code, name = x.Name, x.Kind, x.Unit,
                x.SalePrice, x.IsActive
            }).ToListAsync();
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

        api.MapPost("/invoice-drafts", async Task<IResult> (
            InvoiceCreateRequest request, HttpRequest httpRequest, ClaimsPrincipal principal,
            IServiceProvider services, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId)
                return Results.Forbid();
            if (string.IsNullOrWhiteSpace(connectionString))
                return Results.Problem("PostgreSQL is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");
            if (string.IsNullOrWhiteSpace(userId))
                return Results.Unauthorized();

            var idempotencyKey = httpRequest.Headers["Idempotency-Key"].ToString().Trim();
            if (idempotencyKey.Length is < 16 or > 100)
                return Results.BadRequest(new { code = "invalid_idempotency_key", message = "هدر Idempotency-Key الزامی است و باید بین ۱۶ تا ۱۰۰ نویسه باشد." });

            var number = request.Number?.Trim();
            if ((number?.Length ?? 0) > 40 || request.InvoiceDate == default ||
                (request.Kind != InvoiceKinds.Sales && request.Kind != InvoiceKinds.Purchase) ||
                request.PartyId <= 0 || (request.Notes?.Length ?? 0) > 500 ||
                request.Lines is null || request.Lines.Count == 0 || request.Lines.Count > 200)
                return Results.BadRequest(new { code = "invalid_invoice", message = "نوع، تاریخ، طرف حساب و ۱ تا ۲۰۰ ردیف معتبر الزامی است." });

            const decimal maxMoney = 9999999999999999.99m;
            const decimal maxQuantity = 999999999999999.999m;

            if (request.Lines.Any(x => string.IsNullOrWhiteSpace(x.Description) || x.Description.Trim().Length > 200 ||
                x.Quantity <= 0 || x.Quantity > maxQuantity || x.UnitPrice < 0 || x.UnitPrice > maxMoney ||
                x.Discount < 0 || x.Discount > maxMoney || x.TaxRate < 0 || x.TaxRate > 100))
                return Results.BadRequest(new { code = "invalid_invoice_line", message = "اطلاعات ردیف فاکتور معتبر نیست یا از محدوده مجاز عددی خارج است." });

            // Prevent numeric overflow and PostgreSQL numeric(18,2) failures before persistence.
            if (request.Lines.Any(x => x.UnitPrice > 0 && x.Quantity > maxMoney / x.UnitPrice))
                return Results.BadRequest(new { code = "line_amount_too_large", message = "مبلغ یکی از ردیف‌ها از محدوده مجاز بیشتر است." });

            if (request.Lines.Any(x => x.Discount > decimal.Round(x.Quantity * x.UnitPrice, 2)))
                return Results.BadRequest(new { code = "invalid_discount", message = "تخفیف هر ردیف نمی‌تواند از مبلغ ناخالص همان ردیف بیشتر باشد." });

            var payload = JsonSerializer.Serialize(request);
            var payloadHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
            var db = services.GetRequiredService<AppDbContext>();

            var previous = await db.AssistantWriteOperations.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.UserId == userId &&
                    x.IdempotencyKey == idempotencyKey && x.OperationType == "InvoiceDraft")
                .Select(x => new { x.Id, x.PayloadSha256, x.InvoiceId, x.Status })
                .FirstOrDefaultAsync();

            if (previous is not null)
            {
                if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(previous.PayloadSha256),
                    Encoding.ASCII.GetBytes(payloadHash)))
                    return Results.Conflict(new { code = "idempotency_key_reused", message = "این کلید قبلاً با اطلاعات متفاوت استفاده شده است." });

                if (previous.InvoiceId is int existingInvoiceId && previous.Status == "Completed")
                {
                    var existingInvoice = await db.Invoices.AsNoTracking()
                        .Where(x => x.TenantId == tenantId && x.Id == existingInvoiceId && x.Status == InvoiceStatuses.Draft)
                        .Select(x => new { x.Id, x.Number, x.Kind, x.Status, x.IsOfficial, x.InvoiceDate, x.PartyId, x.Subtotal, x.TaxTotal, x.Total })
                        .FirstOrDefaultAsync();
                    if (existingInvoice is not null)
                        return Results.Ok(new { replayed = true, operationId = previous.Id, invoice = existingInvoice });
                }

                return Results.Conflict(new { code = "operation_incomplete", message = "درخواست قبلی هنوز نتیجه قابل‌بازیابی ندارد؛ برای جلوگیری از ثبت تکراری با پشتیبانی تماس بگیرید." });
            }

            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var operation = new AssistantWriteOperation
            {
                TenantId = tenantId,
                UserId = userId,
                IdempotencyKey = idempotencyKey,
                PayloadSha256 = payloadHash,
                OperationType = "InvoiceDraft",
                Status = "Started",
                CreatedAtUtc = DateTime.UtcNow
            };
            db.AssistantWriteOperations.Add(operation);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();
                return Results.Conflict(new { code = "idempotency_race", message = "درخواست هم‌زمانی با همین کلید دریافت شد؛ همان کلید را دوباره ارسال کنید." });
            }

            var invoiceParty = await db.Parties.AsNoTracking()
                .Where(x => x.TenantId == tenantId && x.Id == request.PartyId && x.IsActive)
                .Select(x => new { x.Id, x.WantsOfficialInvoice })
                .FirstOrDefaultAsync();
            if (invoiceParty is null)
                return Results.BadRequest(new { code = "party_not_found", message = "طرف حساب فعال پیدا نشد یا متعلق به شرکت فعال نیست." });

            if (request.Lines.Any(x => x.StockItemId.HasValue && x.StockItemId.Value <= 0))
                return Results.BadRequest(new { code = "invalid_item", message = "کالای انتخاب‌شده معتبر نیست." });

            var itemIds = request.Lines.Where(x => x.StockItemId.HasValue).Select(x => x.StockItemId!.Value).Distinct().ToList();
            if (itemIds.Count > 0)
            {
                var catalogItems = await db.StockItems.AsNoTracking()
                    .Where(x => x.TenantId == tenantId && x.IsActive && itemIds.Contains(x.Id))
                    .Select(x => new
                    {
                        x.Id,
                        x.Name,
                        ExpectedPrice = request.Kind == InvoiceKinds.Sales ? x.SalePrice : x.PurchasePrice
                    })
                    .ToDictionaryAsync(x => x.Id);

                if (catalogItems.Count != itemIds.Count)
                    return Results.BadRequest(new { code = "item_not_found", message = "یکی از کالاها یا خدمات غیرفعال است یا به این شرکت تعلق ندارد." });

                var priceMismatches = request.Lines
                    .Where(line => line.StockItemId.HasValue &&
                        catalogItems.TryGetValue(line.StockItemId.Value, out var item) &&
                        line.UnitPrice != item.ExpectedPrice)
                    .Select(line => new
                    {
                        stockItemId = line.StockItemId!.Value,
                        expectedPrice = catalogItems[line.StockItemId.Value].ExpectedPrice
                    })
                    .Distinct()
                    .ToList();

                if (priceMismatches.Count > 0)
                    return Results.Conflict(new
                    {
                        code = "catalog_price_mismatch",
                        message = "قیمت یکی از اقلام با قیمت ثبت‌شده در فهرست همین شرکت برابر نیست؛ قیمت معتبر را از فهرست بخوانید و پیش‌نویس را دوباره بسازید.",
                        items = priceMismatches
                    });
            }

            var tenantSettings = await db.Tenants.AsNoTracking()
                .Where(x => x.Id == tenantId && x.Status == TenantStatuses.Active)
                .Select(x => new { x.TaxRate, x.SalesInvoiceStartNumber, x.PurchaseInvoiceStartNumber })
                .FirstOrDefaultAsync();
            if (tenantSettings is null)
                return Results.NotFound(new { code = "active_company_not_found", message = "شرکت فعال پیدا نشد." });

            if (string.IsNullOrWhiteSpace(number))
            {
                var prefix = request.Kind == InvoiceKinds.Sales ? "S-" : "P-";
                var start = request.Kind == InvoiceKinds.Sales
                    ? tenantSettings.SalesInvoiceStartNumber
                    : tenantSettings.PurchaseInvoiceStartNumber;
                var existingNumbers = await db.Invoices.AsNoTracking()
                    .Where(x => x.TenantId == tenantId && x.Number.StartsWith(prefix))
                    .Select(x => x.Number).ToListAsync();
                var maximum = 0;
                foreach (var existingNumber in existingNumbers)
                    if (existingNumber.Length > prefix.Length &&
                        int.TryParse(existingNumber.AsSpan(prefix.Length), out var parsed))
                        maximum = Math.Max(maximum, parsed);
                number = prefix + Math.Max(start, maximum + 1).ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
            }

            if (await db.Invoices.AnyAsync(x => x.TenantId == tenantId && x.Number == number))
                return Results.Conflict(new { code = "invoice_number_conflict", message = "شماره فاکتور قبلاً استفاده شده است." });

            var lines = request.Lines.Select(line =>
            {
                var gross = decimal.Round(line.Quantity * line.UnitPrice, 2);
                var subtotal = gross - line.Discount;
                return new InvoiceLine
                {
                    TenantId = tenantId, StockItemId = line.StockItemId,
                    Description = line.Description!.Trim(), Quantity = line.Quantity,
                    UnitPrice = line.UnitPrice, Discount = line.Discount, TaxRate = 0m,
                    LineSubtotal = subtotal, LineTax = 0m, LineTotal = subtotal
                };
            }).ToList();

            var invoiceSubtotal = lines.Sum(x => x.LineSubtotal);
            if (invoiceSubtotal < 0 || invoiceSubtotal > maxMoney)
                return Results.BadRequest(new { code = "invoice_amount_too_large", message = "جمع فاکتور از محدوده مجاز مبلغ بیشتر است." });

            var invoiceTax = invoiceParty.WantsOfficialInvoice
                ? decimal.Round(invoiceSubtotal * tenantSettings.TaxRate / 100m, 2) : 0m;
            if (invoiceTax < 0 || invoiceTax > maxMoney || invoiceSubtotal + invoiceTax > maxMoney)
                return Results.BadRequest(new { code = "invoice_total_too_large", message = "مبلغ نهایی فاکتور از محدوده مجاز بیشتر است." });
            var invoice = new Invoice
            {
                TenantId = tenantId, Number = number!, Kind = request.Kind!,
                Status = InvoiceStatuses.Draft,
                InvoiceDate = DateTime.SpecifyKind(request.InvoiceDate.Date, DateTimeKind.Utc),
                PartyId = request.PartyId, IsOfficial = invoiceParty.WantsOfficialInvoice,
                Notes = request.Notes?.Trim(), Lines = lines,
                Subtotal = invoiceSubtotal, TaxTotal = invoiceTax, Total = invoiceSubtotal + invoiceTax
            };

            db.Invoices.Add(invoice);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();
                return Results.Conflict(new { code = "invoice_write_conflict", message = "ثبت پیش‌نویس به‌دلیل تداخل شماره یا تغییر هم‌زمان داده‌ها انجام نشد؛ با همان کلید درخواست نتیجه را بازیابی کنید." });
            }
            operation.InvoiceId = invoice.Id;
            operation.Status = "Completed";
            db.AssistantAuditEvents.Add(new AssistantAuditEvent
            {
                TenantId = tenantId, UserId = userId, Operation = "invoice.draft.create",
                ObjectType = "Invoice", ObjectId = invoice.Id, IdempotencyKey = idempotencyKey,
                Outcome = "Succeeded", CorrelationId = httpRequest.HttpContext.TraceIdentifier,
                OccurredAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();

            return Results.Created($"/api/assistant/v1/invoice-drafts/{invoice.Id}", new
            {
                replayed = false,
                operationId = operation.Id,
                invoice = new
                {
                    invoice.Id, invoice.Number, invoice.Kind, invoice.Status, invoice.IsOfficial,
                    invoice.InvoiceDate, invoice.PartyId, invoice.Subtotal, invoice.TaxTotal, invoice.Total
                },
                confirmationRequired = true,
                message = "پیش‌نویس ساخته شد؛ این عملیات فاکتور را ثبت نهایی نمی‌کند."
            });
        }).RequireAuthorization("AssistantApiWrite");

        api.MapPost("/invoice-drafts/{draftId:int}/confirmation-challenge", async Task<IResult> (
            int draftId, HttpRequest httpRequest, ClaimsPrincipal principal, IServiceProvider services, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId)
                return Results.Forbid();
            if (string.IsNullOrWhiteSpace(connectionString))
                return Results.Problem("PostgreSQL is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");
            if (string.IsNullOrWhiteSpace(userId))
                return Results.Unauthorized();

            var db = services.GetRequiredService<AppDbContext>();
            var operation = await db.AssistantWriteOperations
                .Where(x => x.TenantId == tenantId && x.UserId == userId &&
                    x.InvoiceId == draftId && x.OperationType == "InvoiceDraft" && x.Status == "Completed")
                .OrderByDescending(x => x.CreatedAtUtc)
                .FirstOrDefaultAsync();
            if (operation is null)
                return Results.NotFound(new { code = "draft_operation_not_found", message = "پیش‌نویس متعلق به درخواست دستیار پیدا نشد." });

            var isDraft = await db.Invoices.AsNoTracking()
                .AnyAsync(x => x.TenantId == tenantId && x.Id == draftId && x.Status == InvoiceStatuses.Draft);
            if (!isDraft)
                return Results.Conflict(new { code = "draft_not_confirmable", message = "این فاکتور دیگر پیش‌نویس نیست." });
            if (operation.ConfirmedAtUtc.HasValue)
                return Results.Conflict(new { code = "already_confirmed", message = "این پیش‌نویس قبلاً تأیید شده است." });

            // Require a recent GET read-back by this same user before issuing a confirmation challenge.
            if (operation.ReadBackAtUtc is not DateTime readBackAtUtc ||
                readBackAtUtc < operation.CreatedAtUtc ||
                readBackAtUtc < DateTime.UtcNow.AddMinutes(-10))
                return Results.Conflict(new { code = "draft_readback_required", message = "ابتدا جزئیات کامل پیش‌نویس را دوباره بخوانید؛ سپس درخواست تأیید بدهید." });

            var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            operation.ConfirmationTokenSha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
            operation.ConfirmationExpiresAtUtc = DateTime.UtcNow.AddMinutes(10);
            operation.ReadBackAtUtc = null; // Every new challenge requires a fresh read-back.
            db.AssistantAuditEvents.Add(new AssistantAuditEvent
            {
                TenantId = tenantId, UserId = userId, Operation = "invoice.draft.confirmation-challenge",
                ObjectType = "Invoice", ObjectId = draftId, Outcome = "Succeeded",
                CorrelationId = httpRequest.HttpContext.TraceIdentifier, OccurredAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            return Results.Ok(new
            {
                confirmationToken = token,
                expiresAtUtc = operation.ConfirmationExpiresAtUtc,
                message = "این توکن ۱۰ دقیقه اعتبار دارد و فقط برای تأیید همین پیش‌نویس در همین شرکت و حساب کاربری معتبر است."
            });
        }).RequireAuthorization("AssistantApiWrite");

        api.MapPost("/invoice-drafts/{draftId:int}/confirm", async Task<IResult> (
            int draftId, AssistantDraftConfirmationRequest request, HttpRequest httpRequest,
            ClaimsPrincipal principal, IServiceProvider services, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId)
                return Results.Forbid();
            if (string.IsNullOrWhiteSpace(connectionString))
                return Results.Problem("PostgreSQL is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");
            if (string.IsNullOrWhiteSpace(userId))
                return Results.Unauthorized();

            var confirmationKey = httpRequest.Headers["Idempotency-Key"].ToString().Trim();
            if (confirmationKey.Length is < 16 or > 100)
                return Results.BadRequest(new { code = "invalid_idempotency_key", message = "هدر Idempotency-Key الزامی است و باید بین ۱۶ تا ۱۰۰ نویسه باشد." });
            if (string.IsNullOrWhiteSpace(request.ConfirmationToken) || request.ConfirmationToken.Length > 200)
                return Results.BadRequest(new { code = "invalid_confirmation_token", message = "توکن تأیید معتبر نیست." });

            var db = services.GetRequiredService<AppDbContext>();
            await using var confirmationTransaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var operation = await db.AssistantWriteOperations
                .Where(x => x.TenantId == tenantId && x.UserId == userId &&
                    x.InvoiceId == draftId && x.OperationType == "InvoiceDraft" && x.Status == "Completed")
                .OrderByDescending(x => x.CreatedAtUtc)
                .FirstOrDefaultAsync();
            if (operation is null)
                return Results.NotFound(new { code = "draft_operation_not_found", message = "پیش‌نویس متعلق به درخواست دستیار پیدا نشد." });

            if (operation.ConfirmedAtUtc.HasValue)
            {
                if (operation.ConfirmationIdempotencyKey == confirmationKey)
                    return Results.Ok(new { confirmed = true, posted = false, draftId, confirmedAtUtc = operation.ConfirmedAtUtc, replayed = true });
                return Results.Conflict(new { code = "already_confirmed", message = "این پیش‌نویس با درخواست دیگری قبلاً تأیید شده است." });
            }

            var expiry = operation.ConfirmationExpiresAtUtc;
            var expectedHash = operation.ConfirmationTokenSha256;
            if (expiry is null || expiry <= DateTime.UtcNow || string.IsNullOrWhiteSpace(expectedHash))
                return Results.Conflict(new { code = "confirmation_expired", message = "توکن تأیید منقضی شده است؛ پیش‌نویس را دوباره بخوانید و توکن جدید بگیرید." });

            var suppliedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(request.ConfirmationToken)));
            if (!CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(expectedHash), Encoding.ASCII.GetBytes(suppliedHash)))
                return Results.BadRequest(new { code = "invalid_confirmation_token", message = "توکن تأیید معتبر نیست." });

            var isDraft = await db.Invoices.AsNoTracking()
                .AnyAsync(x => x.TenantId == tenantId && x.Id == draftId && x.Status == InvoiceStatuses.Draft);
            if (!isDraft)
                return Results.Conflict(new { code = "draft_not_confirmable", message = "این فاکتور دیگر پیش‌نویس نیست." });

            if (await db.AssistantWriteOperations.AnyAsync(x => x.TenantId == tenantId &&
                x.UserId == userId && x.Id != operation.Id &&
                x.ConfirmationIdempotencyKey == confirmationKey))
                return Results.Conflict(new { code = "confirmation_key_reused", message = "این کلید تأیید قبلاً برای عملیات دیگری استفاده شده است." });

            operation.ConfirmedAtUtc = DateTime.UtcNow;
            operation.ConfirmationIdempotencyKey = confirmationKey;
            operation.ConfirmationTokenSha256 = null;
            operation.ConfirmationExpiresAtUtc = null;
            db.AssistantAuditEvents.Add(new AssistantAuditEvent
            {
                TenantId = tenantId, UserId = userId, Operation = "invoice.draft.confirm",
                ObjectType = "Invoice", ObjectId = draftId, IdempotencyKey = confirmationKey,
                Outcome = "Succeeded", CorrelationId = httpRequest.HttpContext.TraceIdentifier,
                OccurredAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
            await confirmationTransaction.CommitAsync();

            return Results.Ok(new
            {
                confirmed = true,
                posted = false,
                draftId,
                confirmedAtUtc = operation.ConfirmedAtUtc,
                message = "تأیید کاربر ثبت شد؛ فاکتور همچنان پیش‌نویس است و ثبت نهایی نشده است."
            });
        }).RequireAuthorization("AssistantApiWrite");

        api.MapGet("/operations/{operationId:long}", async Task<IResult> (
            long operationId, ClaimsPrincipal principal, IServiceProvider services, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId)
                return Results.Forbid();
            if (string.IsNullOrWhiteSpace(connectionString))
                return Results.Problem("PostgreSQL is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");
            if (string.IsNullOrWhiteSpace(userId))
                return Results.Unauthorized();

            var db = services.GetRequiredService<AppDbContext>();
            var operation = await db.AssistantWriteOperations.AsNoTracking()
                .Where(x => x.Id == operationId && x.TenantId == tenantId && x.UserId == userId)
                .Select(x => new
                {
                    operationId = x.Id,
                    x.OperationType,
                    x.Status,
                    x.CreatedAtUtc,
                    x.InvoiceId,
                    x.ConfirmedAtUtc,
                    invoiceNumber = x.Invoice != null ? x.Invoice.Number : null,
                    invoiceStatus = x.Invoice != null ? x.Invoice.Status : null,
                    invoiceTotal = x.Invoice != null ? (decimal?)x.Invoice.Total : null
                })
                .FirstOrDefaultAsync();

            return operation is null
                ? Results.NotFound(new { code = "operation_not_found", message = "عملیات پیدا نشد." })
                : Results.Ok(operation);
        });

        // Read-back is restricted to drafts owned by the authenticated tenant.
        // Posting and confirmation are intentionally not exposed through this endpoint.
        api.MapGet("/invoice-drafts/{draftId:int}", async Task<IResult> (
            int draftId, ClaimsPrincipal principal, IServiceProvider services, ITenantContext tenantContext) =>
        {
            if (tenantContext.TenantId is not Guid tenantId)
                return Results.Forbid();
            if (string.IsNullOrWhiteSpace(connectionString))
                return Results.Problem("PostgreSQL is not configured.", statusCode: StatusCodes.Status503ServiceUnavailable);

            var db = services.GetRequiredService<AppDbContext>();
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");
            if (string.IsNullOrWhiteSpace(userId))
                return Results.Unauthorized();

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

            if (draft is null)
                return Results.NotFound(new { code = "draft_not_found", message = "پیش‌نویس فاکتور پیدا نشد." });

            // Only the user who created this assistant draft can mark it read back for confirmation.
            var operation = await db.AssistantWriteOperations
                .Where(x => x.TenantId == tenantId && x.UserId == userId &&
                    x.InvoiceId == draftId && x.OperationType == "InvoiceDraft" && x.Status == "Completed")
                .OrderByDescending(x => x.CreatedAtUtc)
                .FirstOrDefaultAsync();
            if (operation is null)
                return Results.NotFound(new { code = "draft_operation_not_found", message = "این پیش‌نویس متعلق به عملیات دستیار همین کاربر نیست." });

            operation.ReadBackAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Results.Ok(draft);
        }).RequireAuthorization("AssistantApiWrite");
    }
}
