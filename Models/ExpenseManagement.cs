using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GhoghnoosAcc.Models;

public static class ExpenseEntryStatuses
{
    public const string Active = "Active";
    public const string Cancelled = "Cancelled";
}

public static class ExpensePaymentMethods
{
    public const string Cash = "Cash";
    public const string Card = "Card";
    public const string BankTransfer = "BankTransfer";
    public const string Other = "Other";
}

public sealed class ExpenseCategory : ITenantOwned
{
    public int Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;

    [Required, StringLength(120)]
    public string Name { get; set; } = string.Empty;

    public int AccountId { get; set; }
    public Account Account { get; set; } = null!;

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class ExpenseEntry : ITenantOwned
{
    public int Id { get; set; }
    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;

    [Required, StringLength(40)]
    public string Number { get; set; } = string.Empty;

    public int CategoryId { get; set; }
    public ExpenseCategory Category { get; set; } = null!;

    // Keep the label as it was at the time of registration for historical reporting.
    [Required, StringLength(120)]
    public string CategoryNameSnapshot { get; set; } = string.Empty;

    [Column(TypeName = "numeric(18,2)")]
    public decimal Amount { get; set; }

    [Column(TypeName = "numeric(18,2)")]
    public decimal PaidAmount { get; set; }

    public DateTime ExpenseDate { get; set; }

    [Required, StringLength(30)]
    public string PaymentMethod { get; set; } = ExpensePaymentMethods.Cash;

    public int? CashAccountId { get; set; }
    public Account? CashAccount { get; set; }

    public int? PayableAccountId { get; set; }
    public Account? PayableAccount { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(80)]
    public string? ReferenceNumber { get; set; }

    // Optional PNG/JPEG/WebP data URL, limited to 2 MB of decoded image data by the API.
    public string? ReceiptDataUrl { get; set; }

    public int JournalEntryId { get; set; }
    public JournalEntry JournalEntry { get; set; } = null!;

    public int? ReversalJournalEntryId { get; set; }
    public JournalEntry? ReversalJournalEntry { get; set; }

    [Required, StringLength(20)]
    public string Status { get; set; } = ExpenseEntryStatuses.Active;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CancelledAtUtc { get; set; }

    [StringLength(500)]
    public string? CancellationReason { get; set; }
}

public sealed record ExpenseCategoryRequest(string? Name, int AccountId);

public sealed record ExpenseEntryCreateRequest(
    int CategoryId,
    decimal Amount,
    decimal PaidAmount,
    DateTime ExpenseDate,
    string? PaymentMethod,
    int? CashAccountId,
    int? PayableAccountId,
    string? Description,
    string? ReferenceNumber,
    string? ReceiptDataUrl);

public sealed record ExpenseEntryCancelRequest(string? Reason);
