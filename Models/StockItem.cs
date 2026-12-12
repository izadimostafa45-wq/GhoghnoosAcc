using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GhoghnoosAcc.Models;

public static class StockItemKinds
{
    public const string Product = "Product";
    public const string Service = "Service";
}

public sealed class StockItem : ITenantOwned
{
    public int Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    [Required, StringLength(40)] public string Code { get; set; } = "";
    [Required, StringLength(200)] public string Name { get; set; } = "";
    [Required, StringLength(20)] public string Kind { get; set; } = StockItemKinds.Product;
    [Required, StringLength(40)] public string Unit { get; set; } = "عدد";
    [StringLength(100)] public string? Barcode { get; set; }
    [StringLength(100)] public string? Category { get; set; }
    [StringLength(500)] public string? Description { get; set; }
    [Column(TypeName = "numeric(18,2)")] public decimal PurchasePrice { get; set; }
    [Column(TypeName = "numeric(18,2)")] public decimal SalePrice { get; set; }
    [Column(TypeName = "numeric(18,3)")] public decimal MinimumStock { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public static class StockMovementKinds
{
    public const string Opening = "Opening";
    public const string Purchase = "Purchase";
    public const string Sale = "Sale";
    public const string InvoiceCancellation = "InvoiceCancellation";
    public const string InvoiceCorrection = "InvoiceCorrection";
}

public sealed class StockMovement : ITenantOwned
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public int StockItemId { get; set; }
    public StockItem StockItem { get; set; } = null!;
    [Required, StringLength(30)] public string Kind { get; set; } = "";
    [Column(TypeName = "numeric(18,3)")] public decimal QuantityChange { get; set; }
    public int? InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }
    public int? InvoiceLineId { get; set; }
    [StringLength(80)] public string Reference { get; set; } = "";
    [StringLength(400)] public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
