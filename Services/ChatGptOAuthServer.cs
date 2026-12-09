using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Encodings.Web;
using GhoghnoosAcc.Data;
using GhoghnoosAcc.Models;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using OpenIddict.Validation.AspNetCore;

namespace GhoghnoosAcc.Services;

/// <summary>
/// OAuth 2.0 authorization-code bridge for GPT Actions. Disabled unless explicitly
/// configured; no shared API key or development signing keys are used in production.
/// </summary>
public static class ChatGptOAuthServer
{
    public const string ReadScope = "assistant.read";
    public const string DraftWriteScope = "assistant.invoice_drafts.write";
    public const string ApiAudience = "ghoghnoos-accounting-api";

    public static bool IsEnabled(IConfiguration configuration) =>
        configuration.GetValue<bool>("ChatGptOAuth:Enabled");

    public static void AddChatGptOAuth(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        if (!IsEnabled(configuration))
            return;

        var issuerText = configuration["ChatGptOAuth:Issuer"];
        if (!Uri.TryCreate(issuerText, UriKind.Absolute, out var issuer) ||
            issuer.Scheme != Uri.UriSchemeHttps && !environment.IsDevelopment())
            throw new InvalidOperationException("ChatGptOAuth:Issuer must be an absolute HTTPS URL when OAuth is enabled.");

        services.AddOpenIddict()
            .AddCore(options => options.UseEntityFrameworkCore().UseDbContext<AppDbContext>())
            .AddServer(options =>
            {
                options.SetIssuer(issuer);
                options.SetAuthorizationEndpointUris("/connect/authorize");
                options.SetTokenEndpointUris("/connect/token");
                options.AllowAuthorizationCodeFlow();
                options.RequireProofKeyForCodeExchange();
                options.RegisterScopes(ReadScope, DraftWriteScope, "offline_access");
                options.SetAuthorizationCodeLifetime(TimeSpan.FromMinutes(5));
                options.SetAccessTokenLifetime(TimeSpan.FromMinutes(10));
                options.AllowRefreshTokenFlow();
                options.SetRefreshTokenLifetime(TimeSpan.FromDays(14));
                options.UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableTokenEndpointPassthrough();

                if (environment.IsDevelopment())
                {
                    options.AddDevelopmentSigningCertificate();
                    options.AddDevelopmentEncryptionCertificate();
                }
                else
                {
                    var signingPath = configuration["ChatGptOAuth:SigningCertificate:Path"];
                    var signingPassword = configuration["ChatGptOAuth:SigningCertificate:Password"];
                    var encryptionPath = configuration["ChatGptOAuth:EncryptionCertificate:Path"];
                    var encryptionPassword = configuration["ChatGptOAuth:EncryptionCertificate:Password"];
                    if (string.IsNullOrWhiteSpace(signingPath) || string.IsNullOrWhiteSpace(encryptionPath))
                        throw new InvalidOperationException("Production OAuth requires separate signing and encryption certificate paths.");
                    options.AddSigningCertificate(X509CertificateLoader.LoadPkcs12FromFile(signingPath, signingPassword));
                    options.AddEncryptionCertificate(X509CertificateLoader.LoadPkcs12FromFile(encryptionPath, encryptionPassword));
                }
            })
            .AddValidation(options =>
            {
                options.UseLocalServer();
                options.AddAudiences(ApiAudience);
                options.UseAspNetCore();
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy("AssistantApiRead", policy => policy
                .AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .RequireAssertion(context => (HasScope(context.User, ReadScope) || HasScope(context.User, DraftWriteScope)) &&
                    TenantRoleAuthorization.HasAnyRole(context.User, TenantRoleAuthorization.ReadRoles))
                .AddRequirements(new TenantActiveRequirement()));

            options.AddPolicy("AssistantApiWrite", policy => policy
                .AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .RequireAssertion(context => HasScope(context.User, DraftWriteScope) &&
                    TenantRoleAuthorization.HasAnyRole(context.User, TenantRoleAuthorization.WriteRoles))
                .AddRequirements(new TenantActiveRequirement()));
        });
    }

    public static async Task EnsureClientAsync(IServiceProvider services, IConfiguration configuration)
    {
        if (!IsEnabled(configuration))
            return;

        var clientId = configuration["ChatGptOAuth:ClientId"]?.Trim();
        var clientSecret = configuration["ChatGptOAuth:ClientSecret"];
        var redirects = (configuration["ChatGptOAuth:RedirectUris"] ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (string.IsNullOrWhiteSpace(clientId) || clientId.Length > 100 ||
            string.IsNullOrWhiteSpace(clientSecret) || clientSecret.Length < 32 || redirects.Length == 0)
            throw new InvalidOperationException("OAuth requires ClientId, a 32+ character ClientSecret, and exact RedirectUris configuration.");

        foreach (var value in redirects)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps ||
                !string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.UserInfo))
                throw new InvalidOperationException("Every ChatGPT OAuth redirect URI must be an exact absolute HTTPS URI without a fragment or user information.");
        }

        await using var scope = services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var existingApplication = await manager.FindByClientIdAsync(clientId);
        if (existingApplication is not null)
        {
            // Do not silently rotate a secret or allow stale/unreviewed callback URLs.
            var existingRedirects = (await manager.GetRedirectUrisAsync(existingApplication))
                .OrderBy(uri => uri, StringComparer.Ordinal)
                .ToArray();
            var expectedRedirects = redirects.Select(value => new Uri(value).AbsoluteUri)
                .OrderBy(uri => uri, StringComparer.Ordinal)
                .ToArray();
            if (!existingRedirects.SequenceEqual(expectedRedirects, StringComparer.Ordinal))
                throw new InvalidOperationException("The registered ChatGPT OAuth redirect URIs differ from configuration; update the client registration through a reviewed administrative procedure.");
            return;
        }

        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            ClientSecret = clientSecret,
            ClientType = OpenIddictConstants.ClientTypes.Confidential,
            ConsentType = OpenIddictConstants.ConsentTypes.Explicit,
            DisplayName = "ChatGPT — GhoghnoosAcc"
        };
        foreach (var redirect in redirects)
            descriptor.RedirectUris.Add(new Uri(redirect));

        descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.Authorization);
        descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.Token);
        descriptor.Permissions.Add(OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode);
        descriptor.Permissions.Add(OpenIddictConstants.Permissions.GrantTypes.RefreshToken);
        descriptor.Permissions.Add(OpenIddictConstants.Permissions.ResponseTypes.Code);
        descriptor.Permissions.Add(OpenIddictConstants.Permissions.Prefixes.Scope + ReadScope);
        descriptor.Permissions.Add(OpenIddictConstants.Permissions.Prefixes.Scope + DraftWriteScope);
        descriptor.Permissions.Add(OpenIddictConstants.Permissions.Prefixes.Scope + "offline_access");
        await manager.CreateAsync(descriptor);
    }

    public static void MapChatGptOAuth(this WebApplication app)
    {
        if (!IsEnabled(app.Configuration))
            return;

        app.MapMethods("/connect/authorize", ["GET", "POST"], HandleAuthorizationRequest)
            .AllowAnonymous();
        app.MapPost("/connect/token", HandleTokenRequest)
            .AllowAnonymous();
    }

    private static async Task HandleAuthorizationRequest(HttpContext context)
    {
        var request = context.GetOpenIddictServerRequest();
        if (request is null)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        if (context.User.Identity?.IsAuthenticated != true)
        {
            await context.ChallengeAsync(IdentityConstants.ApplicationScheme);
            return;
        }

        var db = context.RequestServices.GetRequiredService<AppDbContext>();
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var memberships = await db.TenantMemberships.AsNoTracking()
            .Where(x => x.UserId == userId && x.IsActive &&
                x.Tenant != null && x.Tenant.Status == TenantStatuses.Active &&
                TenantRoleAuthorization.ReadRoles.Contains(x.Role))
            .OrderBy(x => x.Tenant!.Name)
            .Select(x => new { x.TenantId, TenantName = x.Tenant!.Name, x.Role })
            .ToListAsync();

        if (memberships.Count == 0)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync("No active company membership is available for this account.");
            return;
        }

        if (HttpMethods.IsPost(context.Request.Method))
        {
            var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
            try
            {
                await antiforgery.ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsync("Invalid consent request.");
                return;
            }

            var form = await context.Request.ReadFormAsync();
            if (!string.Equals(form["decision"], "approve", StringComparison.Ordinal))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsync("Authorization was not approved.");
                return;
            }

            if (!Guid.TryParse(form["tenantId"], out var selectedTenantId))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsync("Select a valid company.");
                return;
            }

            var membership = memberships.FirstOrDefault(x => x.TenantId == selectedTenantId);
            if (membership is null)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsync("The selected company is not available to this account.");
                return;
            }

            var requestedScopes = request.GetScopes().ToHashSet(StringComparer.Ordinal);
            if (requestedScopes.Count == 0 || requestedScopes.Any(x => x != ReadScope && x != DraftWriteScope && x != "offline_access"))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsync("The requested accounting scopes are not supported.");
                return;
            }

            if (requestedScopes.Contains(DraftWriteScope) &&
                !TenantRoleAuthorization.WriteRoles.Contains(membership.Role, StringComparer.Ordinal))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsync("This company role does not permit invoice draft creation.");
                return;
            }

            var userManager = context.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await userManager.FindByIdAsync(userId);
            if (user is null)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            var signInManager = context.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>();
            var principal = await signInManager.CreateUserPrincipalAsync(user);
            foreach (var claim in principal.Claims.Where(x =>
                x.Type == TenantContext.TenantIdClaimType || x.Type == TenantRoleAuthorization.RoleClaimType).ToList())
                ((ClaimsIdentity)principal.Identity!).RemoveClaim(claim);

            var identity = (ClaimsIdentity)principal.Identity!;
            identity.AddClaim(new Claim(TenantContext.TenantIdClaimType, membership.TenantId.ToString("D")));
            identity.AddClaim(new Claim(TenantRoleAuthorization.RoleClaimType, membership.Role));
            principal.SetScopes(requestedScopes);
            principal.SetResources(ApiAudience);
            principal.SetDestinations(claim => claim.Type switch
            {
                ClaimTypes.NameIdentifier => [OpenIddictConstants.Destinations.AccessToken],
                OpenIddictConstants.Claims.Subject => [OpenIddictConstants.Destinations.AccessToken],
                TenantContext.TenantIdClaimType => [OpenIddictConstants.Destinations.AccessToken],
                TenantRoleAuthorization.RoleClaimType => [OpenIddictConstants.Destinations.AccessToken],
                OpenIddictConstants.Claims.Name => [OpenIddictConstants.Destinations.AccessToken],
                _ => []
            });

            // Persist the user's explicit consent so OpenIddict can bind the issued
            // authorization code and access token to a revocable authorization record.
            var applicationManager = context.RequestServices.GetRequiredService<IOpenIddictApplicationManager>();
            var application = await applicationManager.FindByClientIdAsync(request.ClientId!);
            if (application is null)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsync("The OAuth client registration is unavailable.");
                return;
            }

            var applicationId = await applicationManager.GetIdAsync(application);
            var authorizationManager = context.RequestServices.GetRequiredService<IOpenIddictAuthorizationManager>();
            var scopes = principal.GetScopes();
            object? authorization = null;
            await foreach (var candidate in authorizationManager.FindAsync((
                Subject: userId,
                ApplicationId: applicationId,
                Status: OpenIddictConstants.Statuses.Valid,
                Type: OpenIddictConstants.AuthorizationTypes.Permanent,
                RequiredScopes: scopes)))
            {
                authorization = candidate;
                break;
            }

            if (authorization is null)
            {
                var descriptor = new OpenIddictAuthorizationDescriptor
                {
                    ApplicationId = applicationId,
                    Subject = userId,
                    Status = OpenIddictConstants.Statuses.Valid,
                    Type = OpenIddictConstants.AuthorizationTypes.Permanent
                };
                foreach (var scope in scopes)
                    descriptor.Scopes.Add(scope);
                authorization = await authorizationManager.CreateAsync(descriptor);
            }

            principal.SetAuthorizationId(await authorizationManager.GetIdAsync(authorization));
            await context.SignInAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, principal);
            return;
        }

        var antiforgeryTokens = context.RequestServices.GetRequiredService<IAntiforgery>()
            .GetAndStoreTokens(context);
        var html = new StringBuilder();
        html.Append("<!doctype html><html lang=\"fa\" dir=\"rtl\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>اجازه دسترسی به حسابداری</title>");
        html.Append("<body style=\"font-family:Tahoma,Arial,sans-serif;max-width:620px;margin:48px auto;padding:24px;color:#172033\"><h1 style=\"font-size:24px\">اجازه دسترسی ChatGPT</h1>");
        html.Append("<p>در صورت تأیید، ChatGPT به اطلاعات حسابداری شرکت انتخابی و فقط به سطح دسترسی‌های زیر دسترسی خواهد داشت:</p><ul><li>جست‌وجوی طرف حساب‌ها و کالاها</li><li>مشاهده تنظیمات و پیش‌نویس فاکتور</li>");
        if (request.GetScopes().Contains(DraftWriteScope, StringComparer.Ordinal))
            html.Append("<li>ایجاد پیش‌نویس فاکتور؛ ثبت نهایی فاکتور از این مجوز ممکن نیست</li>");
        html.Append("</ul><form method=\"post\" action=\"/connect/authorize\"><input type=\"hidden\" name=\"__RequestVerificationToken\" value=\"")
            .Append(HtmlEncoder.Default.Encode(antiforgeryTokens.RequestToken ?? string.Empty)).Append("\">");
        AddHidden(html, "client_id", request.ClientId);
        AddHidden(html, "redirect_uri", request.RedirectUri);
        AddHidden(html, "response_type", request.ResponseType);
        AddHidden(html, "scope", request.Scope);
        AddHidden(html, "state", request.State);
        AddHidden(html, "code_challenge", request.CodeChallenge);
        AddHidden(html, "code_challenge_method", request.CodeChallengeMethod);
        AddHidden(html, "nonce", request.Nonce);
        AddHidden(html, "prompt", request.GetParameter("prompt")?.ToString());
        AddHidden(html, "response_mode", request.GetParameter("response_mode")?.ToString());
        html.Append("<label for=\"tenantId\">شرکت مجاز</label><select required id=\"tenantId\" name=\"tenantId\" style=\"display:block;width:100%;padding:12px;margin:12px 0 24px\">");
        foreach (var membership in memberships)
        {
            html.Append("<option value=\"").Append(membership.TenantId.ToString("D")).Append("\">")
                .Append(HtmlEncoder.Default.Encode(membership.TenantName)).Append("</option>");
        }
        html.Append("</select><button type=\"submit\" name=\"decision\" value=\"approve\" style=\"padding:12px 20px\">تأیید دسترسی</button> ");
        html.Append("<button type=\"submit\" name=\"decision\" value=\"deny\" formnovalidate>رد کردن</button></form></body></html>");
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.WriteAsync(html.ToString());
    }

    private static async Task HandleTokenRequest(HttpContext context)
    {
        var request = context.GetOpenIddictServerRequest();
        if (request is null ||
            (!request.IsAuthorizationCodeGrantType() && !request.IsRefreshTokenGrantType()))
        {
            await context.ForbidAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                new AuthenticationProperties(new Dictionary<string, string?>
                {
                    [OpenIddictServerAspNetCoreConstants.Properties.Error] = OpenIddictConstants.Errors.UnsupportedGrantType
                }));
            return;
        }

        var result = await context.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        if (!result.Succeeded || result.Principal is null)
        {
            await context.ForbidAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
                new AuthenticationProperties(new Dictionary<string, string?>
                {
                    [OpenIddictServerAspNetCoreConstants.Properties.Error] = OpenIddictConstants.Errors.InvalidGrant
                }));
            return;
        }

        if (request.IsRefreshTokenGrantType())
        {
            // Refresh tokens do not preserve access after membership or role revocation.
            var principal = result.Principal;
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");
            var tenantValue = principal.FindFirstValue(TenantContext.TenantIdClaimType);
            var tokenRole = principal.FindFirstValue(TenantRoleAuthorization.RoleClaimType);
            if (string.IsNullOrWhiteSpace(userId) ||
                !Guid.TryParse(tenantValue, out var tenantId) ||
                string.IsNullOrWhiteSpace(tokenRole))
            {
                await ForbidInvalidGrant(context);
                return;
            }

            var db = context.RequestServices.GetRequiredService<AppDbContext>();
            var currentRole = await db.TenantMemberships.AsNoTracking()
                .Where(x => x.UserId == userId && x.TenantId == tenantId &&
                    x.IsActive && x.Tenant!.Status == TenantStatuses.Active)
                .Select(x => x.Role)
                .FirstOrDefaultAsync();

            if (!string.Equals(currentRole, tokenRole, StringComparison.Ordinal) ||
                (HasScope(principal, DraftWriteScope) &&
                 !TenantRoleAuthorization.WriteRoles.Contains(currentRole, StringComparer.Ordinal)))
            {
                await ForbidInvalidGrant(context);
                return;
            }
        }

        await context.SignInAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, result.Principal);
    }

    private static Task ForbidInvalidGrant(HttpContext context) =>
        context.ForbidAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme,
            new AuthenticationProperties(new Dictionary<string, string?>
            {
                [OpenIddictServerAspNetCoreConstants.Properties.Error] = OpenIddictConstants.Errors.InvalidGrant
            }));

    private static bool HasScope(ClaimsPrincipal principal, string scope) =>
        principal.FindAll(OpenIddictConstants.Claims.Scope)
            .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Contains(scope, StringComparer.Ordinal);

    private static void AddHidden(StringBuilder html, string name, string? value)
    {
        if (string.IsNullOrEmpty(value))
            return;
        html.Append("<input type=\"hidden\" name=\"")
            .Append(HtmlEncoder.Default.Encode(name))
            .Append("\" value=\"")
            .Append(HtmlEncoder.Default.Encode(value))
            .Append("\">");
    }
}
