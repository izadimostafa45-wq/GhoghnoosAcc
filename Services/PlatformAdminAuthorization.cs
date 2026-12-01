using Microsoft.Extensions.Hosting;

namespace GhoghnoosAcc.Services;

/// <summary>
/// Marks an authenticated platform-level administrator. This role is separate from
/// tenant membership and must never be treated as a tenant/accounting-data claim.
/// </summary>
public static class PlatformAdminAuthorization
{
    public const string ClaimType = "ghoghnoos:platform_admin";
    public const string DefaultEmail = "ghoghnoos.office@gmail.com";

    public static bool IsConfiguredAdmin(
        string? email,
        bool emailConfirmed,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        if (!emailConfirmed || string.IsNullOrWhiteSpace(email))
            return false;

        var configuredEmail = configuration["PlatformAdmin:Email"]?.Trim();
        if (string.IsNullOrWhiteSpace(configuredEmail))
        {
            // Keep the convenience default for local development only. Production
            // must explicitly configure the privileged account through environment
            // configuration or a secret store.
            if (!environment.IsDevelopment())
                return false;

            configuredEmail = DefaultEmail;
        }

        return string.Equals(email, configuredEmail, StringComparison.OrdinalIgnoreCase);
    }
}
