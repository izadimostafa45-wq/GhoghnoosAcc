using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GhoghnoosAcc.Models;

public static class ChequeDirections
{
    public const string Received = "Received";
    public const string Issued = "Issued";
}

public static class ChequeStatuses
{
    public const string Registered = "Registered";
    public const string Deposited = "Deposited";
    public const string Cleared = "Cleared";
    public const string Endorsed = "Endorsed";
    public const string Bounced = "Bounced";
    public const string Returned = "Returned";
    public const string Delivered = "Delivered";
    public const string Cancelled = "Cancelled";
}

public sealed class ChequeRecord : ITenantOwned
{
    public int Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    [Required, StringLength(40)] public string Number { get; set; } = "";
    [Required, StringLength(20)] public string Direction { get; set; } = ChequeDirections.Received;
    [Required, StringLength(20)] public string Status { get; set; } = ChequeStatuses.Registered;
    [Column(TypeName = "numeric(18,2)")] public decimal Amount { get; set; }
    public DateTime IssueDate { get; set; } = DateTime.UtcNow.Date;
    public DateTime DueDate { get; set; } = DateTime.UtcNow.Date;
    public int PartyId { get; set; }
    public Party Party { get; set; } = null!;
    public int? BankAccountId { get; set; }
    public Account? BankAccount { get; set; }
    [StringLength(120)] public string? BankName { get; set; }
    [StringLength(120)] public string? BranchName { get; set; }
    [StringLength(80)] public string? SerialNumber { get; set; }
    [StringLength(40)] public string? SayadId { get; set; }
    [StringLength(160)] public string? AccountHolder { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
    public int? InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public List<ChequeStatusHistory> History { get; set; } = [];
}

public sealed class ChequeStatusHistory : ITenantOwned
{
    public long Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;
    public int ChequeRecordId { get; set; }
    public ChequeRecord ChequeRecord { get; set; } = null!;
    [Required, StringLength(20)] public string FromStatus { get; set; } = "";
    [Required, StringLength(20)] public string ToStatus { get; set; } = "";
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
    [StringLength(400)] public string? Reason { get; set; }
}