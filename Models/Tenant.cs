using System.ComponentModel.DataAnnotations;

namespace GhoghnoosAcc.Models;

/// <summary>
/// A business workspace. Business-owned data must be scoped to this tenant.
/// Its table is introduced by the AddTenantAdministration EF migration.
/// </summary>
public sealed class Tenant
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, StringLength(160)]
    public string Name { get; set; } = string.Empty;

    public bool IsOfficialInvoices { get; set; }

    [StringLength(30)] public string? EconomicCode { get; set; }
    [StringLength(20)] public string? NationalId { get; set; }
    [StringLength(300)] public string? Address { get; set; }
    // Stored as a validated image data URL so each tenant has an isolated logo.
    public string? LogoDataUrl { get; set; }

    [Required, StringLength(40)]
    public string Status { get; set; } = TenantStatuses.Active;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    // Independent starting numbers for each document stream, configured per company.
    public int SalesInvoiceStartNumber { get; set; } = 1001;
    public int PurchaseInvoiceStartNumber { get; set; } = 1001;
    public int ReceiptStartNumber { get; set; } = 1001;
    public int PaymentStartNumber { get; set; } = 1001;

    // Configurable official-invoice tax percentage for this company.
    [System.ComponentModel.DataAnnotations.Range(typeof(decimal), "0", "100")]
    [System.ComponentModel.DataAnnotations.Schema.Column(TypeName = "numeric(5,2)")]
    public decimal TaxRate { get; set; } = 10m;

    public ICollection<TenantMembership> Memberships { get; set; } = new List<TenantMembership>();
}

public static class TenantStatuses
{
    public const string Active = "Active";
    public const string Suspended = "Suspended";
}
